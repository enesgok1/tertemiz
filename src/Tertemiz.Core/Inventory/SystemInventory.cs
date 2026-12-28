using System.Security;
using Microsoft.Win32;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;
using Tertemiz.Core.Scanning;
using Tertemiz.Core.Startup;

namespace Tertemiz.Core.Inventory;

/// <summary>Windows'tan okunan ham listeler.</summary>
public sealed record InventorySources
{
    public IReadOnlyList<InstalledProgram> Programs { get; init; } = [];

    public IReadOnlyList<InstalledGame> Games { get; init; } = [];

    /// <summary>Steam kitaplık klasörleri, ilki Steam'in kendi klasörü. Steam kurulu değilse boş.</summary>
    public IReadOnlyList<string> SteamLibraries { get; init; } = [];

    /// <summary>Steam'in bildiği bir kitaplığa şu an ulaşılamıyor (disk takılı değil): oradaki oyunlar listede yok.</summary>
    public bool SteamLibraryMissing { get; init; }

    public IReadOnlyList<WindowsService> Services { get; init; } = [];

    public IReadOnlyList<ScheduledTask> Tasks { get; init; } = [];

    public IReadOnlyList<StartupEntry> Startup { get; init; } = [];

    /// <summary>Microsoft Store uygulamalarının paket adları.</summary>
    public IReadOnlyList<string> StoreApps { get; init; } = [];

    public RunningProcesses Processes { get; init; } = new([], []);

    /// <summary>Bu bilgisayarın listelerini okur. Hiçbir şeyi değiştirmez.</summary>
    public static InventorySources Read(KnownPaths paths, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(paths);

        IReadOnlyList<ScheduledTask> tasks = [];
        IReadOnlyList<InstalledProgram> programs = [];
        IReadOnlyList<WindowsService> services = [];
        RunningProcesses processes = new([], []);
        SteamLibraryList libraries = new([], AnyMissing: false);
        IReadOnlyList<InstalledGame> games = [];

        Parallel.Invoke(
            new ParallelOptions { CancellationToken = cancellation },
            () => tasks = ScheduledTasks.List(),
            () => programs = InstalledPrograms.List(),
            () => services = WindowsServices.List(paths.Windows),
            () => processes = RunningProcesses.Capture(),
            () =>
            {
                libraries = GameLibraries.FindSteam() is { } steam ? GameLibraries.SteamLibraries(steam) : libraries;
                games = [.. GameLibraries.SteamGames(libraries.Folders), .. GameLibraries.EpicGames(paths.ProgramData)];
            });

        return new InventorySources
        {
            Programs = programs,
            Games = games,
            SteamLibraries = libraries.Folders,
            SteamLibraryMissing = libraries.AnyMissing,
            Services = services,
            Tasks = tasks,
            Startup = new StartupManager(paths).List(tasks),
            StoreApps = ReadStoreApps(),
            Processes = processes,
        };
    }

    private static List<string> ReadStoreApps()
    {
        const string Packages =
            @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";
        var names = new List<string>();
        try
        {
            using RegistryKey? root = Registry.CurrentUser.OpenSubKey(Packages);
            foreach (string fullName in root?.GetSubKeyNames() ?? [])
            {
                // "SpotifyAB.SpotifyMusic_1.2.3_x64__zpdnekdrzrea0" → "SpotifyAB.SpotifyMusic"
                names.Add(fullName.Split('_')[0]);
            }
        }
        catch (Exception error) when (error is SecurityException or UnauthorizedAccessException or IOException)
        {
            // Mağaza listesi okunamadıysa kalan kaynaklar kullanılır.
        }

        return names;
    }
}

/// <summary>
/// Bilgisayarda şu an ne kurulu ve ne çalışıyor? Eski kalıntı ve bozuk kayıt taramaları buna bakarak karar verir.
/// </summary>
public sealed class SystemInventory
{
    /// <summary>Kullanıcı klasöründe ve disk kökünde Windows'un kendi açtığı klasörler. Hiçbir programın kurulu olduğunu göstermez.</summary>
    private static readonly HashSet<string> WindowsFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "3D Objects", "AppData", "Contacts", "Desktop", "Documents", "Documents and Settings", "Downloads", "Favorites", "Links",
        "Music", "PerfLogs", "Pictures", "Program Files", "Program Files (x86)", "ProgramData", "Recovery", "Saved Games",
        "Searches", "System Volume Information", "Users", "Videos", "Windows", "Windows.old",
    };

    private readonly HashSet<string> _references = new(StringComparer.OrdinalIgnoreCase);
    private readonly KnownPaths _paths;
    private readonly string? _removedFolder;

    /// <param name="removedFolder">Az önce kaldırılan programın klasörü: içinde kalan dosyalar onu kurulu göstermez.</param>
    public SystemInventory(
        KnownPaths paths, InventorySources sources, string? removedFolder = null, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(sources);
        _paths = paths;
        _removedFolder = removedFolder;
        Sources = sources;

        AddSources(cancellation);
        AddShortcuts(cancellation);
        AddFolderNames();
    }

    public InventorySources Sources { get; }

    /// <summary>Kurulu olduğu bilinen adlar.</summary>
    public NameMatcher InstalledNames { get; } = new();

    /// <summary>Klasörün içinde, sistemde bir yerden başvurulan bir dosya var mı?</summary>
    public bool IsReferenced(string folder) => _references.Any(path => PathGuard.IsSameOrInside(path, folder));

    private void AddSources(CancellationToken cancellation)
    {
        foreach (InstalledProgram program in Sources.Programs)
        {
            InstalledNames.Add(program.Name);
            InstalledNames.Add(program.Publisher);
            AddReference(program.IconPath);
            AddReference(program.UninstallerPath);
            if (program.InstallLocation is { } folder && MayExist(folder))
            {
                _references.Add(folder);
                AddProgramFolder(folder);
            }
        }

        foreach (InstalledGame game in Sources.Games)
        {
            cancellation.ThrowIfCancellationRequested();
            InstalledNames.Add(game.Name);
            AddProgramFolder(game.Folder);
        }

        foreach (string name in Sources.StoreApps)
        {
            InstalledNames.Add(name);
        }

        foreach (WindowsService service in Sources.Services.Where(service => !IsInside(service.ExecutablePath, _paths.Windows)))
        {
            InstalledNames.Add(service.Name);
            InstalledNames.Add(service.DisplayName);
            AddReference(service.ExecutablePath);
        }

        foreach (string? path in (IEnumerable<string?>)
        [
            .. Sources.Tasks.Select(task => CommandLine.ExecutablePath(task.Command)),
            .. Sources.Startup.Select(entry => entry.ExecutablePath),
            .. Sources.Processes.Paths,
        ])
        {
            AddReference(path);
        }
    }

    /// <summary>Çalışan kısayolların adları ve hedefleri. Hedefi kaybolmuş kısayol, programın kurulu olduğunu göstermez.</summary>
    private void AddShortcuts(CancellationToken cancellation)
    {
        foreach (ShortcutFileEntry entry in ShortcutPlaces.Files(_paths).Where(entry => entry.HasExtension(".lnk")))
        {
            cancellation.ThrowIfCancellationRequested();
            if (ShortcutFile.Read(entry.File.Path) is { } shortcut
                && (shortcut.Target is null || shortcut.IsAdvertised || MayExist(shortcut.Target)))
            {
                InstalledNames.Add(Path.GetFileNameWithoutExtension(entry.File.Name));
                AddReference(shortcut.Target);
            }
        }
    }

    /// <summary>
    /// Yok olduğu kesin değilse yerinde sayılır: klasörünü yalnızca yöneticiler görebiliyor ya da diski takılı değil olabilir.
    /// </summary>
    private static bool MayExist(string path) => Path.IsPathFullyQualified(path) && LocalFile.Check(path) != Presence.Missing;

    private void AddReference(string? path)
    {
        if (path is null || !MayExist(path) || IsInside(path, _paths.Windows))
        {
            return;
        }

        _references.Add(path);
        InstalledNames.Add(Path.GetFileNameWithoutExtension(path));

        // C:\Program Files\Üretici\Program\x.exe → "Üretici" ve "Program" da kurulu sayılır.
        foreach (string root in (string[])
            [_paths.ProgramFiles, _paths.ProgramFilesX86, _paths.LocalAppData, _paths.RoamingAppData, _paths.ProgramData])
        {
            if (IsInside(path, root) && path.Length > root.Length + 1)
            {
                foreach (string part in path[(root.Length + 1)..].Split('\\').SkipLast(1).Take(2))
                {
                    InstalledNames.Add(part);
                }
            }
        }
    }

    /// <summary>
    /// Kurulum klasöründen, oyunun AppData'da kullandığı iç adları çıkarır: PUBG kendi klasörüne "TslGame" der,
    /// Unity oyunları şirket ve ürün adını app.info dosyasında tutar.
    /// </summary>
    private void AddProgramFolder(string folder)
    {
        InstalledNames.Add(Path.GetFileName(folder));
        if (folder.StartsWith(@"\\", StringComparison.Ordinal))
        {
            // Ağdaki klasöre bakılmaz; sunucu kapalıysa tarama uzun süre beklerdi.
            return;
        }

        foreach (WalkEntry entry in DirectoryWalker.List(folder))
        {
            if (entry.IsDirectory)
            {
                InstalledNames.Add(entry.Name);
                if (entry.Name.EndsWith("_Data", StringComparison.OrdinalIgnoreCase))
                {
                    InstalledNames.Add(entry.Name[..^"_Data".Length]);
                    foreach (string name in GameLibraries.UnityNames(entry.Path))
                    {
                        InstalledNames.Add(name);
                    }
                }
            }
            else if (entry.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                InstalledNames.Add(Path.GetFileNameWithoutExtension(entry.Name));
            }
        }

        // Asıl program dosyası çoğu oyunda daha derindedir: "No Man's Sky\Binaries\NMS.exe", "Oyun\Binaries\Win64\Oyun.exe".
        const int SearchLimit = 4000;
        const int DeepestLevel = 3;
        int level = Level(folder);
        foreach (WalkEntry entry in DirectoryWalker
            .Walk(folder, (parent, _) => Level(parent) - level < DeepestLevel)
            .Take(SearchLimit)
            .Where(entry => !entry.IsDirectory && entry.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)))
        {
            InstalledNames.AddProgramFile(Path.GetFileNameWithoutExtension(entry.Name));
        }

        static int Level(string path) => Path.TrimEndingDirectorySeparator(path).Count(letter => letter == '\\');
    }

    /// <summary>
    /// Kurulum kaydı bırakmayan (taşınabilir) programlar ve kullanıcının kendi projeleri: içinde program dosyası olan
    /// kurulum klasörleri, masaüstündeki, kullanıcı klasöründeki ve disk köklerindeki klasörler "var" sayılır.
    /// </summary>
    private void AddFolderNames()
    {
        foreach (string root in (string[])[_paths.ProgramFiles, _paths.ProgramFilesX86, Path.Combine(_paths.LocalAppData, "Programs")])
        {
            foreach (WalkEntry entry in DirectoryWalker.List(root).Where(entry => entry.IsDirectory
                && !entry.Path.Equals(_removedFolder, StringComparison.OrdinalIgnoreCase)
                && ContainsProgram(entry.Path)))
            {
                InstalledNames.Add(entry.Name);
            }
        }

        IEnumerable<string> personalRoots = [_paths.Desktop, _paths.Documents, _paths.UserProfile, .. _paths.FixedDrives];
        foreach (string root in personalRoots)
        {
            // Noktayla başlayanlar (.vscode gibi) program ayarıdır, kullanıcının projesi değil.
            foreach (WalkEntry entry in DirectoryWalker.List(root).Where(entry => entry.IsDirectory
                && entry.Name[0] != '.' && !WindowsFolders.Contains(entry.Name)))
            {
                // Belgeler'deki oyun kaydı klasörü, oyunun hâlâ kurulu olduğunu göstermez.
                if (root != _paths.Documents || ContainsProgram(entry.Path))
                {
                    InstalledNames.Add(entry.Name);
                }
            }
        }
    }

    internal static bool ContainsProgram(string folder)
    {
        const int SearchLimit = 4000;
        return DirectoryWalker.Walk(folder).Take(SearchLimit)
            .Any(entry => !entry.IsDirectory && entry.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsInside(string? path, string root) => path is not null && PathGuard.IsSameOrInside(path, root);
}
