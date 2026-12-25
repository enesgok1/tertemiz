using System.Security;
using Microsoft.Win32;
using Tertemiz.Core.Inventory;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;
using Tertemiz.Core.Startup;

namespace Tertemiz.Core.Scanning.Cheats;

/// <summary>
/// Hile programlarını ve bıraktıkları izleri bulur. Bir aracın klasörü, sürücüsü, açılış kaydı, görevi ve kısayolu tek
/// satırda toplanır ki birlikte kaldırılsın. Windows'un kendi kayıtlarına (Prefetch, olay günlüğü) ve oyun koruma
/// yazılımlarına dokunmaz: bu uygulama temizlik içindir, iz gizleme aracı değildir.
/// </summary>
public sealed class CheatScanner : IScanner
{
    private const string CounterStrikeAppId = "730";

    /// <summary>Çok büyük disklerde taramanın sonsuza uzamaması için bir alanda bakılacak en fazla öğe.</summary>
    private const int EntryLimit = 200_000;

    /// <summary>İçinde indirilmiş hile olmayan, taranması boşuna uzun süren klasörler.</summary>
    private static readonly HashSet<string> SkippedFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "node_modules", ".git", ".svn", ".vs", ".idea", ".gradle", ".cache", "obj", "venv", ".venv", "site-packages", "__pycache__",
        "steamapps", "SteamLibrary", "Epic Games", "Riot Games", "XboxGames", "GOG Galaxy", "$RECYCLE.BIN", "System Volume Information",
        "WindowsApps",
    };

    private readonly Func<string, bool> _hasSettings;

    public CheatScanner()
        : this(HasUserKey)
    {
    }

    /// <summary>Testler gerçek kayıt defterine bakmasın diye sorgu dışarıdan verilebilir.</summary>
    internal CheatScanner(Func<string, bool> hasSettings) => _hasSettings = hasSettings;

    public string Activity => "Hile kalıntıları aranıyor";

    /// <param name="Depth">Kaç kat aşağı inilecek; 1 yalnızca klasörün hemen altı.</param>
    private sealed record Area(string Root, int Depth);

    /// <summary>Aynı araca ait izler.</summary>
    private sealed class Group(CheatTrace trace)
    {
        public CheatTrace Trace => trace;

        public List<(WalkEntry Entry, string ScopeRoot)> Items { get; } = [];

        /// <summary>Hizmet, görev, açılış ve kaldırma kayıtları.</summary>
        public HashSet<CleanupTarget> Records { get; } = [];

        public bool IsInstalled { get; set; }

        public void Add(WalkEntry entry, string scopeRoot)
        {
            if (!Contains(entry.Path))
            {
                Items.Add((entry, scopeRoot));
            }
        }

        public bool Contains(string? path) => path is not null && Items.Exists(item => PathGuard.IsSameOrInside(path, item.Entry.Path));
    }

    public IEnumerable<Finding> Scan(ScanContext context, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(context);
        var groups = new Dictionary<string, Group>(StringComparer.Ordinal);
        Group GroupFor(CheatTrace trace) => groups.TryGetValue(trace.Key, out Group? group) ? group : groups[trace.Key] = new Group(trace);

        foreach ((WalkEntry entry, string root, CheatTrace trace) in Traces(context, cancellation))
        {
            GroupFor(trace).Add(entry, root);
        }

        foreach ((CheatTool tool, CleanupTarget record) in ToolRecords(context.Inventory.Sources))
        {
            GroupFor(CheatTrace.For(tool)).Records.Add(record);
        }

        List<ShortcutFileEntry> shortcuts =
            groups.Count == 0 ? [] : [.. ShortcutPlaces.Files(context.Paths).Where(shortcut => shortcut.HasExtension(".lnk"))];
        foreach (Group group in groups.Values)
        {
            cancellation.ThrowIfCancellationRequested();
            AddRelated(group, context.Inventory.Sources, shortcuts);
        }

        return groups.Values.Select(group => Describe(group, context, cancellation)).ToList();
    }

    private static IEnumerable<(WalkEntry Entry, string Root, CheatTrace Trace)> Traces(ScanContext context, CancellationToken cancellation)
    {
        KnownPaths paths = context.Paths;
        Area[] areas =
        [
            // Programların ayar ve kurulum klasörleri: yalnızca en üstteki adlara bakılır.
            new(paths.LocalAppData, 1),
            new(paths.LocalAppDataLow, 1),
            new(paths.RoamingAppData, 1),
            new(Path.Combine(paths.LocalAppData, "Programs"), 1),
            new(paths.ProgramData, 1),
            new(paths.ProgramFiles, 1),
            new(paths.ProgramFilesX86, 1),
            new(paths.Temp, 1),
            new(paths.UserProfile, 1),
            // İndirilen dosyaların durduğu yerler.
            new(paths.Desktop, 5),
            new(paths.PublicDesktop, 1),
            new(paths.Downloads, 5),
            new(paths.Documents, 5),
            .. paths.FixedDrives.Select(drive => new Area(drive, drive == paths.SystemDrive ? 1 : 4)),
        ];

        return
        [
            .. areas.SelectMany(area => SearchArea(area, context, cancellation)),
            .. paths.FixedDrives.SelectMany(InjectionLogs),
            .. GameFolder(Path.Combine(paths.RoamingAppData, ".minecraft"), CheatCatalog.FindInMinecraft),
            .. GameFolder(Path.Combine(paths.RoamingAppData, ".minecraft", "versions"), CheatCatalog.FindInMinecraft),
            .. SearchArea(new Area(Path.Combine(paths.RoamingAppData, ".minecraft", "mods"), 2), context, cancellation),
            .. context.Inventory.Sources.Games.Where(game => game.AppId == CounterStrikeAppId)
                .SelectMany(game => GameFolder(game.Folder, CheatCatalog.FindInCounterStrike)),
        ];
    }

    private static IEnumerable<(WalkEntry Entry, string Root, CheatTrace Trace)> SearchArea(
        Area area, ScanContext context, CancellationToken cancellation)
    {
        var pending = new Stack<(string Folder, int Depth)>([(area.Root, 1)]);
        int seen = 0;
        while (pending.TryPop(out (string Folder, int Depth) current))
        {
            cancellation.ThrowIfCancellationRequested();
            List<WalkEntry> entries = [.. DirectoryWalker.List(current.Folder)];
            if (current.Depth > 1 && entries.Exists(CheatInspector.IsRepositoryMark))
            {
                // Üzerinde çalışılan bir proje: kaynak klasörlerinin adları hile izi sayılmaz.
                continue;
            }

            foreach (WalkEntry entry in entries)
            {
                if (++seen > EntryLimit)
                {
                    yield break;
                }

                if (entry.IsLink || entry.IsCloudOnly)
                {
                    continue;
                }

                CheatTrace? trace = CheatInspector.Inspect(entry)
                    ?? (entry.IsDirectory && current.Depth == 1 ? CheatInspector.InspectContents(entry) : null);
                if (trace is not null)
                {
                    // Bulunan klasör bütün olarak ele alınır, içindekiler ayrıca listelenmez.
                    yield return (entry, area.Root, trace);
                }
                else if (entry.IsDirectory && current.Depth < area.Depth && MayEnter(entry, context))
                {
                    pending.Push((entry.Path, current.Depth + 1));
                }
            }
        }
    }

    private static bool MayEnter(WalkEntry folder, ScanContext context) =>
        !SkippedFolders.Contains(folder.Name)
        && (folder.Attributes & FileAttributes.System) == 0
        && !context.Inventory.Sources.SteamLibraries.Contains(folder.Path, StringComparer.OrdinalIgnoreCase)
        && !context.Inventory.Sources.Games.Any(game => game.Folder.Equals(folder.Path, StringComparison.OrdinalIgnoreCase));

    private static IEnumerable<(WalkEntry Entry, string Root, CheatTrace Trace)> InjectionLogs(string drive)
    {
        List<WalkEntry> logs = [.. DirectoryWalker.List(drive).Where(CheatInspector.IsInjectionLog)];
        var trace = new CheatTrace(
            "hile:kok-kayitlari", "Diskin ana klasöründeki kayıt dosyaları",
            "Bir programın çalışırken yazdığı notlar.",
            "Oyunlara dışarıdan kod yükleyen araçlar böyle dosyalar bırakır: " + string.Join(", ", logs.Select(log => log.Name)) + ".",
            Certainty.Suspicious);
        return logs.Select(log => (log, drive, trace));
    }

    /// <summary>Oyunun kendi klasöründe hilenin açtığı klasörler.</summary>
    private static IEnumerable<(WalkEntry Entry, string Root, CheatTrace Trace)> GameFolder(string folder, Func<string, CheatTool?> find) =>
        from entry in DirectoryWalker.List(folder)
        where entry.IsDirectory && !entry.IsLink
        let tool = find(entry.Name)
        where tool is not null
        select (entry, folder, CheatTrace.For(tool));

    /// <summary>Dosyası silinmiş olsa da araca ait olduğu adından belli olan sürücü, hizmet ve ayar kayıtları.</summary>
    private IEnumerable<(CheatTool Tool, CleanupTarget Record)> ToolRecords(InventorySources sources)
    {
        foreach (CheatTool tool in CheatCatalog.Tools)
        {
            foreach (WindowsService service in sources.Services.Where(service => tool.OwnsService(service.Name)))
            {
                yield return (tool, new ServiceTarget(service.Name));
            }

            if (tool.SettingsKey is { } key && _hasSettings(key))
            {
                yield return (tool, new RegistryKeyTarget(RegistryHive.CurrentUser, RegistryView.Default, key));
            }
        }
    }

    /// <summary>Bulunan dosyaları çalıştıran kayıtları ve onlara giden kısayolları ekler.</summary>
    private static void AddRelated(Group group, InventorySources sources, List<ShortcutFileEntry> shortcuts)
    {
        foreach (InstalledProgram program in sources.Programs)
        {
            if (group.Contains(program.InstallLocation) || group.Contains(program.UninstallerPath))
            {
                group.IsInstalled = true;
                if (!program.IsWindowsInstaller)
                {
                    group.Records.Add(new RegistryKeyTarget(program.Hive, program.View, program.KeyPath));
                }
            }
        }

        foreach (WindowsService service in sources.Services.Where(service => group.Contains(service.ExecutablePath)))
        {
            group.Records.Add(new ServiceTarget(service.Name));
        }

        foreach (ScheduledTask task in sources.Tasks.Where(task => group.Contains(CommandLine.ExecutablePath(task.Command))))
        {
            group.Records.Add(new ScheduledTaskTarget(task.Path));
        }

        foreach (StartupEntry entry in sources.Startup.Where(entry => group.Contains(entry.ExecutablePath)))
        {
            if (entry.Location is { } location)
            {
                group.Records.Add(new RegistryValueTarget(location.Hive, location.View, location.RunKey, entry.Name));
            }
        }

        // Açılış klasörü de Başlat menüsünün altındadır; oradaki kısayollar da burada yakalanır.
        foreach (ShortcutFileEntry shortcut in shortcuts.Where(shortcut => group.Contains(ShortcutFile.Read(shortcut.File.Path)?.Target)).ToList())
        {
            group.Add(shortcut.File, shortcut.Root);
        }
    }

    private static Finding Describe(Group group, ScanContext context, CancellationToken cancellation)
    {
        CheatTrace trace = group.Trace;
        var items = new List<ScopedPath>();
        DateTime newest = DateTime.MinValue;
        string? warning = null;
        foreach ((WalkEntry entry, string root) in group.Items)
        {
            FolderContents? contents = entry.IsDirectory ? FolderContents.Read(entry.Path, cancellation) : null;
            items.Add(new ScopedPath(entry.Path, root, contents?.Bytes ?? entry.Length));
            DateTime changed = contents is { Files: > 0 } ? contents.NewestUtc : entry.NewestUtc;
            newest = changed > newest ? changed : newest;
            warning ??= contents?.Warning;
        }

        bool isRunning = context.Inventory.Sources.Processes.Paths.Any(group.Contains);
        bool isWanted = trace.Tool is { } tool && CheatCatalog.MayBeWanted(tool.Kind);
        bool isCertain = trace.Certainty == Certainty.Certain && !isWanted;
        List<CleanupTarget> targets =
        [
            // Önce çalışan parçalar durur, sonra dosyalar taşınır.
            .. group.Records.OrderBy(record => record is RegistryKeyTarget),
        ];
        if (items.Count > 0)
        {
            targets.Insert(targets.FindIndex(target => target is RegistryKeyTarget) is var index and >= 0 ? index : targets.Count,
                new PathsTarget(items, RemovalMethod.Quarantine));
        }

        return new Finding
        {
            Key = trace.Key,
            Category = FindingCategory.Cheats,
            Title = trace.Title,
            Label = trace.Certainty switch
            {
                Certainty.Certain => isWanted ? null : "Kesin",
                Certainty.Likely => "Muhtemel",
                _ => "Şüpheli",
            },
            About = trace.About,
            Reason = trace.Reason,
            Effect = trace.Effect,
            Location = items.Count > 0 ? LocationText.Describe([.. items.Select(item => item.Path)], "öğe") : DescribeRecord(targets[0]),
            LastActivity = items.Count > 0 ? newest.ToLocalTime() : null,
            Risk = warning is not null ? RiskLevel.Caution : isCertain ? RiskLevel.Safe : RiskLevel.Review,
            Warning = isRunning ? "Şu an çalışıyor. Silmeden önce programı kapat."
                : group.IsInstalled ? "Hâlâ kurulu. Önce Ayarlar > Uygulamalar bölümünden kaldırman daha temiz olur."
                : warning,
            Recommended = isCertain && !isRunning && !group.IsInstalled && warning is null,
            RequiresAdmin = targets.Exists(target => RequiresAdmin(target, context.Paths)),
            Targets = targets,
        };
    }

    private static string DescribeRecord(CleanupTarget record) => record switch
    {
        ServiceTarget service => $"Windows hizmeti: {service.ServiceName}",
        RegistryKeyTarget key => $@"Kayıt defteri: HKEY_CURRENT_USER\{key.KeyPath}",
        _ => "",
    };

    private static bool RequiresAdmin(CleanupTarget target, KnownPaths paths) => target switch
    {
        ServiceTarget or ScheduledTaskTarget => true,
        RegistryKeyTarget key => key.Hive == RegistryHive.LocalMachine,
        RegistryValueTarget value => value.Hive == RegistryHive.LocalMachine,
        PathsTarget files => files.Items.Any(item =>
            ((string[])[paths.ProgramFiles, paths.ProgramFilesX86, paths.ProgramData, paths.PublicDesktop])
                .Any(root => PathGuard.IsSameOrInside(item.Path, root))),
        _ => false,
    };

    private static bool HasUserKey(string path)
    {
        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(path);
            return key is not null;
        }
        catch (Exception error) when (error is SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }
}
