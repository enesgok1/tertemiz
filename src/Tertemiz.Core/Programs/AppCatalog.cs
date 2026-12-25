using System.Collections.Concurrent;
using Tertemiz.Core.Inventory;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;
using Tertemiz.Core.Scanning;
using Tertemiz.Core.Text;

namespace Tertemiz.Core.Programs;

/// <summary>
/// Kurulu programları, oyunları ve yardımcı parçaları boyutları ve son çalışma zamanlarıyla listeler. Hiçbir şeyi değiştirmez.
/// </summary>
/// <param name="isOverpowered">Tertemiz'e ayrıca yönetici izni verildi mi? Bkz. <see cref="AppRemoval.Start"/>.</param>
public sealed class AppCatalog(KnownPaths paths, PathGuard guard, bool isOverpowered)
{
    /// <summary>Steam'in oyunlarla birlikte indirdiği ortak dosyalar: oyun değildir, Steam kendisi yönetir.</summary>
    private const string SteamSharedFiles = "228980";

    /// <summary>Aynı anda ölçülen klasör. Büyük klasörler kendi içinde de birden çok koldan gezilir.</summary>
    private const int Parallelism = 3;

    /// <summary>Kurulum dosyalarının saklandığı, programın kendisinin durmadığı klasörler.</summary>
    private static readonly string[] InstallerStores = ["Package Cache", "InstallShield Installation Information"];

    /// <summary>Listenin satırı olmadan önceki hali.</summary>
    private sealed class Draft
    {
        public required string Id { get; init; }

        public required string Name { get; init; }

        public string? Publisher { get; init; }

        public required AppRemoval Removal { get; init; }

        public bool IsGame { get; init; }

        /// <summary>Gizli kayıtlar yalnızca kısayolların kime ait olduğunu bulmak için tutulur.</summary>
        public bool IsListed { get; init; } = true;

        public long EstimatedSize { get; init; }

        public DateTime? LastPlayed { get; init; }

        public string? Folder { get; set; }

        public bool HasShortcut { get; set; }

        /// <summary>Simgesinin ve kısayollarının gösterdiği dosyalar.</summary>
        public HashSet<string> MainPrograms { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Bir program klasörünün ölçüsü. İçinde kurulu başka programların klasörleri sayılmaz.</summary>
    private sealed record FolderUse(long Bytes, IReadOnlyList<string> Programs, bool IsIncomplete);

    private sealed class Collector
    {
        public long Bytes;
        public bool IsIncomplete;

        public List<string> Programs { get; } = [];
    }

    public AppList Read(IProgress<double>? progress = null, CancellationToken cancellation = default)
    {
        IReadOnlyList<string> libraries = GameLibraries.FindSteam() is { } steam ? GameLibraries.SteamLibraries(steam).Folders : [];
        return Build(
            InstalledPrograms.List(),
            [.. GameLibraries.SteamGames(libraries), .. GameLibraries.EpicGames(paths.ProgramData)],
            RunHistory.Read(paths, DateTime.UtcNow),
            progress,
            cancellation);
    }

    internal AppList Build(
        IReadOnlyList<InstalledProgram> programs,
        IReadOnlyList<InstalledGame> games,
        RunHistory history,
        IProgress<double>? progress = null,
        CancellationToken cancellation = default)
    {
        List<Draft> drafts = Combine(programs, games);
        AssignShortcuts(drafts);
        drafts.RemoveAll(draft => !draft.IsListed);
        SettleSharedFolders(drafts);

        IReadOnlyDictionary<string, FolderUse> folders =
            Measure([.. drafts.Select(draft => draft.Folder).OfType<string>()], progress, cancellation);
        return new AppList([.. drafts.Select(draft => Describe(draft, folders, history))], history.IsKnown);
    }

    private List<Draft> Combine(IReadOnlyList<InstalledProgram> programs, IReadOnlyList<InstalledGame> games)
    {
        var steamIds = games.Select(game => game.AppId).OfType<string>().ToHashSet(StringComparer.Ordinal);
        Dictionary<string, string> namedFolders = ReadNamedFolders();
        var drafts = new List<Draft>();
        foreach (InstalledProgram program in programs)
        {
            // Steam oyunları Windows'un listesinde de durur; Steam'in kendi kaydı son oynanma tarihini de bilir.
            const string SteamKey = "Steam App ";
            string keyName = Path.GetFileName(program.KeyPath);
            if (keyName.StartsWith(SteamKey, StringComparison.OrdinalIgnoreCase) && steamIds.Contains(keyName[SteamKey.Length..]))
            {
                continue;
            }

            var draft = new Draft
            {
                Id = $"{program.Hive}/{program.View}:{program.KeyPath}",
                Name = program.Name,
                Publisher = program.Publisher,
                Removal = RegisteredRemoval.For(program, paths),
                IsListed = !program.IsHidden && !program.IsPermanent && program.UninstallCommand is not null,
                EstimatedSize = program.EstimatedSize,
                Folder = Own(program.InstallLocation)
                    ?? CommonFolder(program.IconPath, program.UninstallerPath)
                    ?? namedFolders.GetValueOrDefault(TextFold.Compact(program.Name)),
            };
            AddMainProgram(draft, program.IconPath);
            drafts.Add(draft);
        }

        foreach (InstalledGame game in games.Where(game => game.AppId != SteamSharedFiles))
        {
            // Klasörü elle silinmiş oyunun kaydı kalır, ama kaldırılacak bir şey yoktur.
            if (LocalFile.Check(game.Folder) == Presence.Missing)
            {
                continue;
            }

            string? folder = Own(game.Folder);

            // Epic'in yeni başlatıcısı oyunu Windows'un listesine de yazar; oradaki kaldırıcı doğrudan çalışır.
            if (game.Manifest is { } manifest
                && (game.AppId is not null || folder is null || !drafts.Exists(draft => IsSame(draft.Folder, folder))))
            {
                drafts.Add(new Draft
                {
                    Id = "oyun:" + manifest,
                    Name = game.Name,
                    Removal = game.AppId is { } id ? new SteamRemoval(id, manifest) : new EpicRemoval(manifest),
                    IsGame = true,
                    LastPlayed = game.LastPlayed,
                    Folder = folder,
                });
            }
        }

        return drafts;
    }

    /// <summary>
    /// Başlat menüsünde ya da masaüstünde kısayolu olan, kullanıcının açtığı bir programdır; olmayan yardımcı parçadır.
    /// </summary>
    private void AssignShortcuts(List<Draft> drafts)
    {
        foreach (ShortcutFileEntry entry in ShortcutPlaces.Files(paths).Where(entry => entry.HasExtension(".lnk")))
        {
            string name = Path.GetFileNameWithoutExtension(entry.File.Name);
            if (AppNames.IsRemover(name)
                || ShortcutFile.Read(entry.File.Path) is not { } shortcut
                || AppNames.IsRemover(Path.GetFileName(shortcut.Target)))
            {
                continue;
            }

            // Önce ada bakılır: tarayıcıdan kurulan uygulamanın kısayolu, tarayıcının klasörünü gösterir.
            string compact = TextFold.Compact(name);
            Draft? neighbour = OwnerOf(shortcut.Target, drafts);
            Draft? owner = drafts.Find(draft => draft.IsListed && TextFold.Compact(draft.Name) == compact)
                ?? (neighbour is not null && AppNames.Overlap(name, neighbour.Name) ? neighbour : null)
                ?? drafts.Find(draft => draft.IsListed && AppNames.Covers(draft.Name, name))
                ?? (neighbour is { IsListed: true } ? neighbour : null)
                ?? drafts.Find(draft => draft.IsListed && AppNames.Covers(name, draft.Name))
                ?? neighbour;
            if (owner is null)
            {
                continue;
            }

            owner.HasShortcut = true;
            if (neighbour is null)
            {
                owner.Folder ??= Own(Path.GetDirectoryName(shortcut.Target));
            }

            if (neighbour is null || neighbour == owner)
            {
                AddMainProgram(owner, shortcut.Target);
            }
        }
    }

    private static void AddMainProgram(Draft draft, string? file)
    {
        if (file is not null && file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && !AppNames.IsRemover(Path.GetFileName(file)))
        {
            draft.MainPrograms.Add(Path.GetFileNameWithoutExtension(file));
        }
    }

    /// <summary>Dosyanın içinde durduğu program. İç içe klasörlerde en içteki (Steam değil, Steam'in içindeki oyun).</summary>
    private static Draft? OwnerOf(string? file, List<Draft> drafts) => file is null
        ? null
        : drafts
            .Where(draft => draft.Folder is { } folder && PathGuard.IsSameOrInside(file, folder))
            .OrderByDescending(draft => draft.Folder!.Length)
            .ThenByDescending(draft => draft.IsListed)
            .FirstOrDefault();

    /// <summary>
    /// Aynı klasörü gösteren kayıtlar (program ve dil paketi) klasörü iki kez saydırmasın: klasör, kısayolu olanındır.
    /// </summary>
    private static void SettleSharedFolders(List<Draft> drafts)
    {
        foreach (IGrouping<string, Draft> same in drafts
            .Where(draft => draft.Folder is not null)
            .GroupBy(draft => draft.Folder!, StringComparer.OrdinalIgnoreCase))
        {
            foreach (Draft other in same.OrderByDescending(draft => draft.HasShortcut || draft.IsGame).Skip(1))
            {
                other.Folder = null;
            }
        }
    }

    /// <summary>Klasör yerindeyse ve tek bir programa ait olabilecek bir yerse düzgün yazılmış yolu, değilse null.</summary>
    private string? Own(string? folder) =>
        PathGuard.Normalize(folder) is { } path
        && !guard.IsShared(path)
        && !PathGuard.IsSameOrInside(path, paths.Windows)
        && !path.Split('\\').Any(part => InstallerStores.Contains(part, StringComparer.OrdinalIgnoreCase))
        && LocalFile.Check(path) == Presence.Exists
        && Directory.Exists(path)
            ? path
            : null;

    /// <summary>
    /// Simge ve kaldırıcı çoğu zaman programın alt klasörlerindedir ("bin\64bit" ve "uninstall"): ikisini de içeren klasör
    /// aranır. Ayrı yerlerdeyseler simgenin klasörü programındır.
    /// </summary>
    private string? CommonFolder(string? iconPath, string? uninstallerPath)
    {
        string? icon = Own(Path.GetDirectoryName(iconPath));
        string? uninstaller = Own(Path.GetDirectoryName(uninstallerPath));
        if (icon is null || uninstaller is null)
        {
            return icon ?? uninstaller;
        }

        string common = icon;
        while (!PathGuard.IsSameOrInside(uninstaller, common))
        {
            if (Path.GetDirectoryName(common) is not { } parent || guard.IsShared(parent))
            {
                return icon;
            }

            common = parent;
        }

        return common;
    }

    /// <summary>Kurulum klasörünü bildirmeyen programlar için: "Node.js" → C:\Program Files\nodejs.</summary>
    private Dictionary<string, string> ReadNamedFolders()
    {
        var folders = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string root in (string[])[paths.ProgramFiles, paths.ProgramFilesX86, Path.Combine(paths.LocalAppData, "Programs")])
        {
            foreach (WalkEntry entry in DirectoryWalker.List(root).Where(entry => entry.IsDirectory && !entry.IsLink))
            {
                if (Own(entry.Path) is { } folder)
                {
                    folders.TryAdd(TextFold.Compact(entry.Name), folder);
                }
            }
        }

        folders.Remove("");
        return folders;
    }

    private static ConcurrentDictionary<string, FolderUse> Measure(
        IReadOnlyList<string> folders, IProgress<double>? progress, CancellationToken cancellation)
    {
        var separate = folders.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var results = new ConcurrentDictionary<string, FolderUse>(StringComparer.OrdinalIgnoreCase);
        Parallel.ForEach(
            folders,
            new ParallelOptions { MaxDegreeOfParallelism = Parallelism, CancellationToken = cancellation },
            folder =>
            {
                results[folder] = Measure(folder, separate, cancellation);
                progress?.Report((double)results.Count / folders.Count);
            });
        return results;
    }

    private static FolderUse Measure(string root, HashSet<string> separate, CancellationToken cancellation)
    {
        // Birden çok adı olan dosya (hard link) bir kez sayılır.
        var counted = new ConcurrentDictionary<long, byte>();
        IReadOnlyCollection<Collector> collectors = FolderCrawler.CrawlFolders<string, Collector>(
            [root],
            (folder, collector, children) =>
            {
                using var listing = new FolderListing(folder);
                collector.IsIncomplete |= !listing.IsOpen;
                while (listing.MoveNext())
                {
                    FileAttributes attributes = listing.Attributes;
                    if ((attributes & FileAttributes.Directory) != 0)
                    {
                        string child = Path.Join(folder, listing.Name);
                        if ((attributes & FileAttributes.ReparsePoint) == 0 && !separate.Contains(child))
                        {
                            children.Add(child);
                        }

                        continue;
                    }

                    if (!DirectoryWalker.IsCloudOnly(attributes) && (listing.FileId is not { } id || counted.TryAdd(id, 0)))
                    {
                        collector.Bytes += listing.Length;
                    }

                    if (listing.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        collector.Programs.Add(Path.Join(folder, listing.Name));
                    }
                }
            },
            cancellation);

        return new FolderUse(
            collectors.Sum(collector => collector.Bytes),
            [.. collectors.SelectMany(collector => collector.Programs)],
            collectors.Any(collector => collector.IsIncomplete));
    }

    private InstalledApp Describe(Draft draft, IReadOnlyDictionary<string, FolderUse> folders, RunHistory history)
    {
        FolderUse? own = draft.Folder is { } folder ? folders[folder] : null;
        (long? size, bool isEstimated) = SizeOf(draft, own, folders);
        DateTime? lastRun = own is null ? null : history.LastRun(own.Programs);
        return new InstalledApp
        {
            Id = draft.Id,
            Name = draft.Name,
            Publisher = draft.Publisher,
            Kind = draft.IsGame ? AppKind.Game : draft.HasShortcut ? AppKind.Program : AppKind.Component,
            Folder = draft.Folder,
            Size = size,
            IsSizeEstimated = isEstimated,
            LastRun = lastRun > draft.LastPlayed || draft.LastPlayed is null ? lastRun : draft.LastPlayed,
            ProgramNames = draft.IsGame ? GameNames(own?.Programs ?? []) : [.. draft.MainPrograms],
            Removal = draft.Removal,
            Uninstall = draft.Removal.Start(paths, isOverpowered),
        };
    }

    /// <summary>
    /// Oyunların kısayolu çoğu zaman yoktur, ama ayar klasörleri oyunun programının ya da Unity'deki ürününün adını taşır.
    /// </summary>
    private static List<string> GameNames(IReadOnlyList<string> programs)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string program in programs)
        {
            names.Add(Path.GetFileNameWithoutExtension(program));
            if (GameLibraries.UnityNames(Path.ChangeExtension(program, null) + "_Data") is [_, { Length: > 0 } product])
            {
                names.Add(product);
            }
        }

        return [.. names];
    }

    private static (long? Size, bool IsEstimated) SizeOf(
        Draft draft, FolderUse? own, IReadOnlyDictionary<string, FolderUse> folders)
    {
        long whole = own is null
            ? 0
            : folders.Where(other => PathGuard.IsSameOrInside(other.Key, draft.Folder!)).Sum(other => other.Value.Bytes);

        // Klasörde programın küçük bir parçası duruyorsa (ekran kartı sürücüsünün ayar programı) bildirilen boyut daha doğrudur.
        const int SmallPart = 2;
        if (draft.EstimatedSize > whole * SmallPart)
        {
            return (draft.EstimatedSize, true);
        }

        return own is null or { Bytes: 0, IsIncomplete: true } ? (null, false) : (own.Bytes, own.IsIncomplete);
    }

    private static bool IsSame(string? path, string other) => other.Equals(path, StringComparison.OrdinalIgnoreCase);
}
