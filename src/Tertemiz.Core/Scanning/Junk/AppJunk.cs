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
            yield return App("steam", "Steam önbelleği",
            "Steam'in mağaza sayfalarından sakladığı resimler ile eski hata kayıtları.", ["steam"],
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
                About = "Steam'in, oyunlar görüntüyü hızlı çizebilsin diye indirdiği hazır dosyalar.",
                Reason = "Kaldırdığın oyunlarınki de burada kalmış olabilir.",
                Effect = "Oyunların ve kayıtların yerinde kalır. Gerekenler yeniden iner ya da hazırlanır.",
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
        yield return App("epic", "Epic Games önbelleği",
            "Epic Games'in mağaza sayfalarından sakladığı resimler ile eski hata kayıtları.", ["EpicGamesLauncher"],
        [
            .. WebCaches(epic),
            new FolderSweep(Path.Combine(epic, "Logs")) { MinimumAge = OneWeek },
            new FolderSweep(Path.Combine(epic, "Crashes")) { MinimumAge = OneWeek },
        ]);

        string riot = Path.Combine(local, "Riot Games", "Riot Client");
        yield return App("riot", "Riot Client önbelleği",
            "Valorant ve League of Legends'ı açan Riot programının sakladığı resimler ile eski hata kayıtları.", ["RiotClientServices", "RiotClientUx", "Riot Client"],
        [
            new FolderSweep(Path.Combine(riot, "HttpCache")),
            new FolderSweep(Path.Combine(riot, "Logs")) { MinimumAge = OneWeek },
            new FolderSweep(Path.Combine(riot, "Crashes")) { MinimumAge = OneWeek },
            new FolderSweep(Path.Combine(paths.SystemDrive, "Riot Games", "League of Legends", "Logs")) { MinimumAge = OneWeek },
            .. BrowserJunk.ChromiumSweeps(Path.Combine(paths.RoamingAppData, "Riot Client")),
        ]);

        string battleNet = Path.Combine(local, "Battle.net");
        yield return App("battlenet", "Battle.net önbelleği",
            "Blizzard oyunlarını açan Battle.net programının sakladığı resimler ile eski işlem kayıtları.", ["Battle.net", "Agent"],
        [
            new FolderSweep(Path.Combine(battleNet, "Cache")),
            new FolderSweep(Path.Combine(battleNet, "BrowserCaches")),
            new FolderSweep(Path.Combine(battleNet, "Logs")) { MinimumAge = OneWeek },
            new FolderSweep(Path.Combine(paths.ProgramData, "Blizzard Entertainment", "Battle.net", "Cache")),
        ]);

        string ea = Path.Combine(local, "Electronic Arts", "EA Desktop");
        yield return App("ea", "EA uygulaması önbelleği",
            "EA oyunlarını açan programın mağaza sayfalarından sakladığı resimler ile eski işlem kayıtları.", ["EADesktop", "EABackgroundService"],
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
            About = "FiveM'de girdiğin sunuculardan inen araç, harita ve kıyafet dosyaları.",
            Reason = "Bir daha girmeyeceğin sunucularınki de durur ve zamanla çok yer kaplar.",
            Effect = "FiveM, GTA V ve sunuculardaki karakterlerin etkilenmez.",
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
                yield return App("gomulu-" + TextFold.Compact(folder.Name), name + " önbelleği",
                    $"{name} programının açtığı sayfalardan sakladığı resim ve dosya kopyaları ile eski işlem kayıtları.", [folder.Name, name],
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

        yield return App("spotify", "Spotify arayüz önbelleği",
            "Spotify'ın kendi ekranlarını göstermek için sakladığı resim ve sayfa kopyaları. İndirdiğin şarkılar burada değil.", ["Spotify"],
            BrowserJunk.ChromiumSweeps(Path.Combine(local, "Spotify", "Browser")));

        string adobe = Path.Combine(roaming, "Adobe", "Common");
        yield return App("adobe", "Adobe medya önbelleği",
            "Premiere Pro ve After Effects'in, videoları daha akıcı oynatmak için hazırladığı ek dosyalar.", ["Adobe Premiere Pro", "AfterFX", "Adobe Media Encoder"],
        [
            new FolderSweep(Path.Combine(adobe, "Media Cache Files")) { MinimumAge = OneMonth },
            new FolderSweep(Path.Combine(adobe, "Media Cache")) { MinimumAge = OneMonth },
            new FolderSweep(Path.Combine(adobe, "Peak Files")) { MinimumAge = OneMonth },
        ]);

        yield return App("capcut", "CapCut önbelleği",
            "CapCut'ın video düzenlerken hazırladığı geçici dosyalar.", ["CapCut"],
            [new FolderSweep(Path.Combine(local, "CapCut", "User Data", "Cache")) { MinimumAge = OneMonth }]);

        yield return App("obs", "OBS Studio günlükleri",
            "OBS Studio'nun kayıt ve yayın sırasında tuttuğu notlar ile hata kayıtları.", ["obs64"],
        [
            new FolderSweep(Path.Combine(roaming, "obs-studio", "logs")) { MinimumAge = OneMonth },
            new FolderSweep(Path.Combine(roaming, "obs-studio", "crashes")) { MinimumAge = OneMonth },
        ]);

        yield return App("onedrive", "OneDrive günlükleri",
            "OneDrive'ın dosya eşitlerken tuttuğu notlar.", [],
            [new FolderSweep(Path.Combine(local, "Microsoft", "OneDrive", "logs")) { MinimumAge = OneWeek }]);

        yield return App("java", "Java önbelleği",
            "Java'nın internetten açtığı eski uygulamalardan sakladığı kopyalar.", ["java", "javaw"],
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
            About = "Oyunların çalışırken tuttuğu notlar ve aniden kapandıklarında yazdığı hata kayıtları.",
            Reason = "Yalnızca oyunu yapanların hata bulmasına yarar ve en az bir haftalık.",
            Effect = "Oyunların, oyun kayıtların ve ayarların yerinde kalır.",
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

    private static JunkRule App(string id, string title, string about, IReadOnlyList<string> processes, IEnumerable<FolderSweep> sweeps) => new()
    {
        Id = "uygulama-" + id,
        Category = FindingCategory.AppCache,
        Title = title,
        About = about,
        Reason = "Zamanla birikir. Program gerekenleri kendisi yeniden oluşturur.",
        Effect = "Program silinmez, oturumun ve ayarların yerinde kalır. İlk açılış biraz yavaş olabilir.",
        Sweeps = [.. sweeps],
        BlockingProcesses = processes,
    };
}
