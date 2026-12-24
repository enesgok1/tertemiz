using Tertemiz.Core.Inventory;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;
using Tertemiz.Core.Text;

namespace Tertemiz.Core.Scanning.Junk;

/// <summary>Programların, oyun mağazalarının ve oyunların yeniden oluşturabildiği dosyalar.</summary>
internal static class AppJunk
{
    private static readonly TimeSpan OneWeek = TimeSpan.FromDays(7);
    private static readonly TimeSpan OneMonth = TimeSpan.FromDays(30);

    /// <summary>Kendi kuralı olduğu için genel "gömülü tarayıcı" aramasında atlanan klasörler.</summary>
    private static readonly string[] HasOwnRule = ["Opera Software", "Microsoft", "Riot Client"];

    /// <summary>Gömülü tarayıcılı programların kendi düzenlerindeki, yeniden oluşan klasörler (VS Code ve türevleri).</summary>
    private static readonly string[] EmbeddedCaches = ["CachedData", "CachedExtensionVSIXs"];

    public static IEnumerable<JunkRule> Rules(KnownPaths paths, SystemInventory inventory) =>
        [.. StoreRules(paths, inventory), .. EmbeddedBrowserApps(paths), .. ProgramRules(paths), GameLogs(paths)];

    private static IEnumerable<JunkRule> StoreRules(KnownPaths paths, SystemInventory inventory)
    {
        string local = paths.LocalAppData;

        if (inventory.Sources.SteamLibraries is [string steam, ..])
        {
            yield return App("steam", "Steam önbelleği", ["steam"],
            [
                .. BrowserJunk.ChromiumSweeps(Path.Combine(local, "Steam", "htmlcache")),
                new FolderSweep(Path.Combine(steam, "appcache", "httpcache")),
                new FolderSweep(Path.Combine(steam, "logs")) { MinimumAge = OneWeek },
                new FolderSweep(Path.Combine(steam, "dumps")) { MinimumAge = OneWeek },
            ]);

            yield return new JunkRule
            {
                Id = "steam-golgelendirici",
                Category = FindingCategory.ShaderCache,
                Title = "Steam gölgelendirici önbelleği",
                Reason = "Steam'in oyunlar için indirdiği hazır gölgelendiriciler. Kaldırılan oyunlarınki de burada kalır.",
                Warning = "Oyunlar ilk açılışta bunları yeniden hazırlar, kısa süre takılma olabilir.",
                Sweeps =
                [
                    .. inventory.Sources.SteamLibraries.Select(library =>
                        new FolderSweep(Path.Combine(library, "steamapps", "shadercache"))),
                ],
                Risk = RiskLevel.Review,
                Recommended = false,
                BlockingProcesses = ["steam"],
            };
        }

        string epic = Path.Combine(local, "EpicGamesLauncher", "Saved");
        yield return App("epic", "Epic Games önbelleği", ["EpicGamesLauncher"],
        [
            .. WebCaches(epic),
            new FolderSweep(Path.Combine(epic, "Logs")) { MinimumAge = OneWeek },
            new FolderSweep(Path.Combine(epic, "Crashes")) { MinimumAge = OneWeek },
        ]);

        string riot = Path.Combine(local, "Riot Games", "Riot Client");
        yield return App("riot", "Riot Client önbelleği", ["RiotClientServices", "RiotClientUx", "Riot Client"],
        [
            new FolderSweep(Path.Combine(riot, "HttpCache")),
            new FolderSweep(Path.Combine(riot, "Logs")) { MinimumAge = OneWeek },
            new FolderSweep(Path.Combine(riot, "Crashes")) { MinimumAge = OneWeek },
            new FolderSweep(Path.Combine(paths.SystemDrive, "Riot Games", "League of Legends", "Logs")) { MinimumAge = OneWeek },
            .. BrowserJunk.ChromiumSweeps(Path.Combine(paths.RoamingAppData, "Riot Client")),
        ]);

        string battleNet = Path.Combine(local, "Battle.net");
        yield return App("battlenet", "Battle.net önbelleği", ["Battle.net", "Agent"],
        [
            new FolderSweep(Path.Combine(battleNet, "Cache")),
            new FolderSweep(Path.Combine(battleNet, "BrowserCaches")),
            new FolderSweep(Path.Combine(battleNet, "Logs")) { MinimumAge = OneWeek },
            new FolderSweep(Path.Combine(paths.ProgramData, "Blizzard Entertainment", "Battle.net", "Cache")),
        ]);

        string ea = Path.Combine(local, "Electronic Arts", "EA Desktop");
        yield return App("ea", "EA uygulaması önbelleği", ["EADesktop", "EABackgroundService"],
        [
            .. BrowserJunk.ChromiumSweeps(Path.Combine(ea, "CEF", "BrowserCache")),
            new FolderSweep(Path.Combine(ea, "Logs")) { MinimumAge = OneWeek },
        ]);

        string fiveM = Path.Combine(local, "FiveM", "FiveM.app");
        yield return new JunkRule
        {
            Id = "fivem",
            Category = FindingCategory.AppCache,
            Title = "FiveM sunucu önbelleği",
            Reason = "Girdiğin sunuculardan inen araç, harita ve kıyafet dosyaları. Çoğu zaman FiveM'in kapladığı yerin büyük kısmı budur.",
            Warning = "Sunuculara ilk girişte bu dosyalar yeniden iner.",
            Sweeps =
            [
                new FolderSweep(Path.Combine(fiveM, "data", "server-cache")),
                new FolderSweep(Path.Combine(fiveM, "data", "server-cache-priv")),
                new FolderSweep(Path.Combine(fiveM, "logs")) { MinimumAge = OneWeek },
                new FolderSweep(Path.Combine(fiveM, "crashes")) { MinimumAge = OneWeek },
            ],
            Risk = RiskLevel.Review,
            Recommended = false,
            BlockingProcesses = ["FiveM"],
        };
    }

    /// <summary>
    /// Discord, Slack, VS Code gibi gömülü tarayıcı kullanan programlar aynı klasör düzenini paylaşır: tek tek ad yazmak yerine
    /// düzen tanınır. "Local Storage" (oturum bilgisi) varlığı aranır ama temizlenmez.
    /// </summary>
    private static IEnumerable<JunkRule> EmbeddedBrowserApps(KnownPaths paths)
    {
        foreach (string root in (string[])[paths.RoamingAppData, paths.LocalAppData])
        {
            foreach (WalkEntry folder in DirectoryWalker.List(root))
            {
                if (!folder.IsDirectory || folder.IsLink || HasOwnRule.Contains(folder.Name, StringComparer.OrdinalIgnoreCase)
                    || !Directory.Exists(Path.Combine(folder.Path, "Local Storage"))
                    || !Directory.Exists(Path.Combine(folder.Path, "Code Cache")))
                {
                    continue;
                }

                string name = DisplayName(folder.Name);
                yield return App("gomulu-" + TextFold.Compact(folder.Name), name + " önbelleği", [folder.Name, name],
                [
                    .. BrowserJunk.ChromiumSweeps(folder.Path),
                    .. EmbeddedCaches.Select(cache => new FolderSweep(Path.Combine(folder.Path, cache))),
                    new FolderSweep(Path.Combine(folder.Path, "logs")) { MinimumAge = OneWeek },
                ]);
            }
        }
    }

    private static IEnumerable<JunkRule> ProgramRules(KnownPaths paths)
    {
        string local = paths.LocalAppData;
        string roaming = paths.RoamingAppData;

        yield return App("spotify", "Spotify arayüz önbelleği", ["Spotify"],
            BrowserJunk.ChromiumSweeps(Path.Combine(local, "Spotify", "Browser")));

        string adobe = Path.Combine(roaming, "Adobe", "Common");
        yield return App("adobe", "Adobe medya önbelleği", ["Adobe Premiere Pro", "AfterFX", "Adobe Media Encoder"],
        [
            new FolderSweep(Path.Combine(adobe, "Media Cache Files")) { MinimumAge = OneMonth },
            new FolderSweep(Path.Combine(adobe, "Media Cache")) { MinimumAge = OneMonth },
            new FolderSweep(Path.Combine(adobe, "Peak Files")) { MinimumAge = OneMonth },
        ]);

        yield return App("capcut", "CapCut önbelleği", ["CapCut"],
            [new FolderSweep(Path.Combine(local, "CapCut", "User Data", "Cache")) { MinimumAge = OneMonth }]);

        yield return App("obs", "OBS Studio günlükleri", ["obs64"],
        [
            new FolderSweep(Path.Combine(roaming, "obs-studio", "logs")) { MinimumAge = OneMonth },
            new FolderSweep(Path.Combine(roaming, "obs-studio", "crashes")) { MinimumAge = OneMonth },
        ]);

        yield return App("onedrive", "OneDrive günlükleri", [],
            [new FolderSweep(Path.Combine(local, "Microsoft", "OneDrive", "logs")) { MinimumAge = OneWeek }]);

        yield return App("java", "Java önbelleği", ["java", "javaw"],
            [new FolderSweep(Path.Combine(paths.LocalAppDataLow, "Sun", "Java", "Deployment", "cache"))]);
    }

    /// <summary>Unreal Engine oyunlarının ortak düzeni: AppData\Local\Oyun\Saved\{Logs, Crashes, webcache}. Kayıtlar SaveGames'te durur.</summary>
    private static JunkRule GameLogs(KnownPaths paths)
    {
        var sweeps = new List<FolderSweep>();
        foreach (WalkEntry folder in DirectoryWalker.List(paths.LocalAppData))
        {
            string saved = Path.Combine(folder.Path, "Saved");
            if (!folder.IsDirectory || folder.Name.Equals("EpicGamesLauncher", StringComparison.OrdinalIgnoreCase) || !Directory.Exists(saved))
            {
                continue;
            }

            sweeps.AddRange(WebCaches(saved));
            sweeps.Add(new FolderSweep(Path.Combine(saved, "Logs")) { MinimumAge = OneWeek });
            sweeps.Add(new FolderSweep(Path.Combine(saved, "Crashes")) { MinimumAge = OneWeek });
        }

        return new JunkRule
        {
            Id = "oyun-gunlugu",
            Category = FindingCategory.AppCache,
            Title = "Oyun günlükleri ve çökme raporları",
            Reason = "Oyunların bir haftadan eski işlem ve çökme kayıtları. Oyun kayıtların ve ayarların yerinde kalır.",
            Sweeps = sweeps,
        };
    }

    private static IEnumerable<FolderSweep> WebCaches(string saved) =>
        from entry in DirectoryWalker.List(saved)
        where entry.IsDirectory && entry.Name.StartsWith("webcache", StringComparison.OrdinalIgnoreCase)
        from sweep in BrowserJunk.ChromiumSweeps(entry.Path)
        select sweep;

    private static string DisplayName(string folder) => folder switch
    {
        "Code" => "Visual Studio Code",
        [>= 'a' and <= 'z', _, ..] => char.ToUpperInvariant(folder[0]) + folder[1..],
        _ => folder,
    };

    private static JunkRule App(string id, string title, IReadOnlyList<string> processes, IEnumerable<FolderSweep> sweeps) => new()
    {
        Id = "uygulama-" + id,
        Category = FindingCategory.AppCache,
        Title = title,
        Reason = "Programın yeniden oluşturabildiği geçici kopyalar ve eski günlükler. Oturumun ve ayarların yerinde kalır.",
        Sweeps = [.. sweeps],
        BlockingProcesses = processes,
    };
}
