using System.Text.RegularExpressions;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;
using Tertemiz.Core.Text;

namespace Tertemiz.Core.Scanning.Leftovers;

/// <summary>
/// Kaldırılmış programların AppData, ProgramData ve Program Files altında bıraktığı klasörleri bulur. Bir klasör yalnızca
/// adı kurulu hiçbir şeye benzemiyorsa, sistemde ona başvuran yoksa ve uzun süredir dokunulmamışsa önerilir.
/// </summary>
public sealed partial class LeftoverScanner : IScanner
{
    /// <summary>Bundan uzun süredir dokunulmayan, içeriği için uyarı gerekmeyen kalıntı işaretli gelir.</summary>
    private const int RecommendedAgeDays = 90;

    private const string UpdaterSuffix = "updater";

    public string Activity => "Eski program kalıntıları aranıyor";

    /// <param name="HoldsSaves">Oyunların kayıtlarını koyduğu ortak yer: dosya adından anlaşılmasa da içindeki oyun kaydıdır.</param>
    private sealed record Root(string Folder, bool RequiresAdmin, bool HoldsSaves = false);

    private sealed record Candidate(WalkEntry Folder, Root Root);

    private sealed record Part(Candidate Candidate, FolderContents Contents)
    {
        public string Name => Candidate.Folder.Name;

        public string Path => Candidate.Folder.Path;
    }

    public IEnumerable<Finding> Scan(ScanContext context, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(context);
        KnownPaths paths = context.Paths;
        List<Root> roots =
        [
            new(paths.LocalAppData, false),
            new(paths.LocalAppDataLow, false),
            new(paths.RoamingAppData, false),
            new(Path.Combine(paths.LocalAppData, "Programs"), false),
            new(paths.ProgramData, true),
            new(paths.ProgramFiles, true),
            new(paths.ProgramFilesX86, true),
            new(Path.Combine(paths.RoamingAppData, "Godot", "app_userdata"), false, HoldsSaves: true),
            new(Path.Combine(paths.RoamingAppData, "RenPy"), false, HoldsSaves: true),
            new(Path.Combine(paths.RoamingAppData, "LOVE"), false, HoldsSaves: true),
        ];

        // Oyunlar bu klasörlerin dışında (D:\Oyunlar, Steam kitaplığı) durabilir ve kaldırılınca ayarlarını orada bırakır.
        if (Path.GetDirectoryName(context.Options.Removed?.Folder) is { } place
            && !roots.Exists(root => root.Folder.Equals(place, StringComparison.OrdinalIgnoreCase)))
        {
            roots.Add(new(place, roots.Exists(root => root.RequiresAdmin && PathGuard.IsSameOrInside(place, root.Folder))));
        }

        // Aynı programın Local, Roaming ve ProgramData'daki klasörleri tek satırda toplanır.
        List<List<Candidate>> groups =
        [
            .. from root in roots
               from folder in DirectoryWalker.List(root.Folder)
               where IsOwnerGone(folder, context)
               group new Candidate(folder, root) by GroupName(folder.Name) into sameName
               select sameName.ToList(),
        ];

        var findings = new List<Finding>();
        var empty = new List<Candidate>();
        foreach (List<Candidate> group in groups)
        {
            cancellation.ThrowIfCancellationRequested();
            List<Part> parts = group.ConvertAll(candidate => new Part(candidate, Read(candidate, cancellation)));
            FolderContents contents = FolderContents.Sum(parts.Select(part => part.Contents));

            // İçi okunamayan klasör boş sayılmaz; hakkında bir şey bilinmediği için hiç önerilmez.
            if (contents.HasSecrets || contents is { Files: 0, IsIncomplete: true })
            {
                continue;
            }

            // Boş klasörde dosya tarihi yoktur, klasörün kendi tarihine bakılır.
            DateTime newestUtc = contents.Files > 0 ? contents.NewestUtc : group.Max(candidate => candidate.Folder.NewestUtc);
            if (context.NowUtc - newestUtc < TimeSpan.FromDays(context.Options.LeftoverAgeDays))
            {
                continue;
            }

            if (contents.Files == 0)
            {
                empty.AddRange(group);
            }
            else
            {
                findings.Add(Describe(parts, contents, newestUtc, context));
            }
        }

        if (empty.Count > 0)
        {
            findings.Add(DescribeEmpty(empty));
        }

        return findings;
    }

    private static FolderContents Read(Candidate candidate, CancellationToken cancellation)
    {
        FolderContents contents = FolderContents.Read(candidate.Folder.Path, cancellation);
        contents.HasSaves |= candidate.Root.HoldsSaves && contents.Files > 0;
        return contents;
    }

    private static bool IsOwnerGone(WalkEntry folder, ScanContext context) =>
        folder.IsDirectory
        && context.Options.Removed?.Owns(folder, context.Paths) != false
        && !folder.IsLink
        && (folder.Attributes & FileAttributes.System) == 0
        && !SharedFolders.Contains(folder.Name)
        && !PathGuard.IsSameOrInside(folder.Path, context.Paths.AppHome)
        && !PathGuard.IsSameOrInside(folder.Path, context.Paths.ElevatedAppHome)
        && !context.Inventory.InstalledNames.Matches(folder.Name)
        && !context.Inventory.IsReferenced(folder.Path)
        && !HoldsInstalledProduct(folder.Path, context);

    /// <summary>"Üretici\Ürün" düzeninde ürünlerden biri kuruluysa üretici klasörü kullanılıyor demektir.</summary>
    private static bool HoldsInstalledProduct(string folder, ScanContext context) =>
        DirectoryWalker.List(folder).Any(child =>
            child.IsDirectory
            && !SharedFolders.Contains(child.Name)
            && context.Inventory.InstalledNames.MatchesExactly(child.Name));

    /// <summary>"ATK-HUB", "ATK HUB" ve "atk-hub-updater" aynı programdır.</summary>
    private static string GroupName(string folderName)
    {
        string compact = TextFold.Compact(WithoutId(folderName));
        return IsUpdater(folderName) && compact.Length > UpdaterSuffix.Length + 2 ? compact[..^UpdaterSuffix.Length] : compact;
    }

    /// <summary>"Mozilla-1de4eec8-1241-…" → "Mozilla". Sondaki kimlik kullanıcıya bir şey anlatmaz.</summary>
    private static string WithoutId(string folderName)
    {
        string name = TrailingId().Replace(folderName, "");
        return name.Length > 0 ? name : folderName;
    }

    [GeneratedRegex(@"[-_ ]*\{?[0-9a-f]{8}(-[0-9a-f]{4}){3}-[0-9a-f]{12}\}?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TrailingId();

    private static bool IsUpdater(string folderName) =>
        TextFold.Compact(folderName).EndsWith(UpdaterSuffix, StringComparison.Ordinal);

    private static Finding Describe(List<Part> parts, FolderContents contents, DateTime newestUtc, ScanContext context)
    {
        // Güncelleyicinin sakladığı eski kurulum dosyası, "kullanılan bir program" değildir.
        bool hasProgram = parts.Exists(part => part.Contents.HasProgram && !IsUpdater(part.Name));
        bool isOldEnough = (context.NowUtc - newestUtc).TotalDays > RecommendedAgeDays;
        DateTime newest = newestUtc.ToLocalTime();
        string? warning = contents.Warning;
        bool isRemoved = context.Options.Removed is not null;
        return new Finding
        {
            Key = "kalinti:" + GroupName(parts[0].Name),
            Category = FindingCategory.Leftovers,
            Title = Title(parts, context.Paths.LocalAppDataLow),
            About = About(parts, contents, context.Paths),
            Reason = (isRemoved ? "Kaldırdığın programdan kaldı." : "Bu ada uyan kurulu bir program bulunamadı.")
                + $" Son değişiklik: {Format.Date(newest)}.",
            Effect = hasProgram ? "Bu programı kurulum yapmadan kullanıyorsan artık açılmaz."
                : contents.HasSaves ? "Oyuna geri dönersen baştan başlaman gerekebilir."
                : "Programı yeniden kurarsan ayarlarını baştan yapman gerekebilir.",
            Location = LocationText.Describe([.. parts.Select(part => part.Path)]),
            LastActivity = newest,
            Risk = warning is not null ? RiskLevel.Caution : hasProgram || !isOldEnough ? RiskLevel.Review : RiskLevel.Safe,
            Warning = warning ?? (hasProgram && !isRemoved ? "İçinde program dosyası var. Kurulumsuz kullandığın bir program olabilir." : null),
            Recommended = isOldEnough && !hasProgram && warning is null,
            RequiresAdmin = parts.Exists(part => part.Candidate.Root.RequiresAdmin),
            Targets =
            [
                new PathsTarget(
                    [.. parts.Select(part => new ScopedPath(part.Path, part.Candidate.Root.Folder, part.Contents.Bytes))],
                    RemovalMethod.Quarantine),
            ],
        };
    }

    /// <summary>Klasörün ne işe yaradığı yerinden, içinde ne olduğu dosyalarından anlaşılır.</summary>
    private static string About(List<Part> parts, FolderContents contents, KnownPaths paths)
    {
        string[] programRoots = [paths.ProgramFiles, paths.ProgramFilesX86, Path.Combine(paths.LocalAppData, "Programs")];
        bool isProgramFolder = parts.Exists(part => programRoots.Contains(part.Candidate.Root.Folder, StringComparer.OrdinalIgnoreCase));
        string kind = isProgramFolder ? "Bir programın kurulduğu klasör."
            : parts.TrueForAll(part => part.Candidate.Root.Folder == paths.LocalAppDataLow) ? "Bir oyunun ya da programın ayar ve kayıtlarını koyduğu klasör."
            : "Bir programın ayarlarını ve kendi dosyalarını koyduğu klasör.";
        string details = contents.Kinds is { Count: > 0 } kinds ? $" Aralarında şunlar var: {string.Join(", ", kinds)}." : "";
        return $"{kind} İçinde {Format.Number(contents.Files)} dosya bulundu.{details}";
    }

    /// <summary>
    /// Unity oyunları LocalLow'da "Yapımcı\Oyun" düzenini kullanır. Yapımcı adını kimse tanımadığı için, tek oyun varsa o
    /// öne yazılır: "Lethal Company (ZeekerssRBLX)".
    /// </summary>
    private static string Title(List<Part> parts, string unityRoot)
    {
        string name = WithoutId(parts.Select(part => part.Name).OrderBy(IsUpdater).ThenBy(name => name.Contains('_')).First());
        if (!parts.TrueForAll(part => part.Candidate.Root.Folder == unityRoot))
        {
            return name;
        }

        List<string> products =
        [
            .. parts.SelectMany(part => DirectoryWalker.List(part.Path))
                .Where(child => child.IsDirectory && !SharedFolders.Contains(child.Name))
                .Select(child => child.Name)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(2),
        ];
        return products.Count == 1 && TextFold.Compact(products[0]) != TextFold.Compact(name) ? $"{products[0]} ({name})" : name;
    }

    private static Finding DescribeEmpty(List<Candidate> folders) => new()
    {
        Key = "kalinti:bos",
        Category = FindingCategory.Leftovers,
        Title = folders.Count == 1 ? $"Boş klasör: {folders[0].Folder.Name}" : $"{Format.Number(folders.Count)} boş program klasörü",
        About = "Programların kendine açtığı klasörler. İçlerinde hiç dosya yok.",
        Reason = "Adlarına uyan kurulu bir program bulunamadı: "
            + string.Join(", ", folders.Select(candidate => candidate.Folder.Name).Distinct(StringComparer.OrdinalIgnoreCase)) + ".",
        Effect = "Yer açılmaz, yalnızca ortalık toparlanır.",
        Location = LocationText.Describe([.. folders.Select(candidate => candidate.Folder.Path)]),
        Risk = RiskLevel.Safe,
        Recommended = true,
        RequiresAdmin = folders.Exists(candidate => candidate.Root.RequiresAdmin),
        Targets =
        [
            new PathsTarget(
                [.. folders.Select(candidate => new ScopedPath(candidate.Folder.Path, candidate.Root.Folder, 0))],
                RemovalMethod.Quarantine),
        ],
    };
}
