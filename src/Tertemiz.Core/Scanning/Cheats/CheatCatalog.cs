using Tertemiz.Core.Text;

namespace Tertemiz.Core.Scanning.Cheats;

/// <summary>Aracın ne işe yaradığı. Kullanıcıya gösterilen açıklamayı ve işaretli gelip gelmeyeceğini belirler.</summary>
internal enum CheatKind
{
    Cheat,
    Injector,
    Spoofer,
    DriverLoader,
    Bot,

    /// <summary>Hile paylaşılan site: indirilen arşiv sitenin adını taşır, içindeki her şey olabilir.</summary>
    Site,

    Trainer,
    MemoryTool,
    AutoClicker,
}

/// <summary>Adı bilinen bir hile aracı.</summary>
/// <param name="Aliases">Klasör ve dosyalarda kullandığı adlar; küçük harf, boşluksuz.</param>
internal sealed record CheatTool(string Name, CheatKind Kind, params string[] Aliases)
{
    public string Id => Aliases[0];

    /// <summary>Adı başka şeylerin de adı olabilir (ör. "Solara"): tek başına kesin kanıt sayılmaz.</summary>
    public bool IsAmbiguous { get; init; }

    /// <summary>Klasörün bu araca ait olduğunu gösteren alt klasör; ad çok genelse aranır (ör. "Stand").</summary>
    public string? RequiredChild { get; init; }

    /// <summary>Kurduğu sürücü ve hizmet adlarının başlangıcı.</summary>
    public IReadOnlyList<string> ServicePrefixes { get; init; } = [];

    /// <summary>HKEY_CURRENT_USER altında bıraktığı ayar anahtarı.</summary>
    public string? SettingsKey { get; init; }

    public bool OwnsService(string serviceName) =>
        ServicePrefixes.Any(prefix => serviceName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Bilinen hile araçları. Liste kullanıcının değiştirebileceği bir dosyada değil kodda durur.</summary>
internal static class CheatCatalog
{
    /// <summary>Bundan kısa adlar başka sözcüklerin başlangıcı olabilir; onlarda birebir eşleşme aranır.</summary>
    private const int ShortestPrefix = 8;

    /// <summary>Adın sonuna eklenen, aracı değiştirmeyen sözcükler: "kdmapper-master", "WeModSetup".</summary>
    private static readonly string[] Suffixes =
    [
        "installer", "launcher", "portable", "download", "release", "cracked", "updated", "bypass", "loader", "master", "latest",
        "public", "cheats", "turkce", "client", "crack", "cheat", "setup", "final", "hile", "hack", "beta", "free", "full", "main",
        "menu", "win", "new", "v", "x",
    ];

    public static CheatTool CheatEngine { get; } = new("Cheat Engine", CheatKind.MemoryTool, "cheatengine", "mycheattables")
    {
        ServicePrefixes = ["cedriver", "dbk32", "dbk64"],
        SettingsKey = @"Software\Cheat Engine",
    };

    public static IReadOnlyList<CheatTool> Tools { get; } =
    [
        CheatEngine,
        new("ArtMoney", CheatKind.MemoryTool, "artmoney"),

        // Enjektörler
        new("Extreme Injector", CheatKind.Injector, "extremeinjector"),
        new("GH Injector", CheatKind.Injector, "ghinjector", "guidedhackinginjector"),
        new("Xenos Injector", CheatKind.Injector, "xenosinjector"),
        new("Xenos", CheatKind.Injector, "xenos") { IsAmbiguous = true },
        new("Fate Injector", CheatKind.Injector, "fateinjector"),
        new("Face Injector", CheatKind.Injector, "faceinjector"),
        new("Saz Injector", CheatKind.Injector, "sazinjector"),
        new("Manual Map Injector", CheatKind.Injector, "manualmapinjector"),
        new("Winject", CheatKind.Injector, "winject") { IsAmbiguous = true },

        // Windows'un sürücü korumasını aşanlar
        new("kdmapper", CheatKind.DriverLoader, "kdmapper"),
        new("drvmap", CheatKind.DriverLoader, "drvmap"),
        new("DSEFix", CheatKind.DriverLoader, "dsefix"),
        new("EfiGuard", CheatKind.DriverLoader, "efiguard"),
        new("gdrv-loader", CheatKind.DriverLoader, "gdrvloader"),
        new("KDU", CheatKind.DriverLoader, "kdu") { IsAmbiguous = true },

        // Donanım kimliği değiştirenler
        new("HWID Spoofer", CheatKind.Spoofer, "hwidspoofer"),
        new("SecHex", CheatKind.Spoofer, "sechex", "sechexspoofy"),
        new("AMIDEWIN", CheatKind.Spoofer, "amidewin") { IsAmbiguous = true },

        // Nişancı oyunları
        new("Aimware", CheatKind.Cheat, "aimware"),
        new("Nixware", CheatKind.Cheat, "nixware"),
        new("Legendware", CheatKind.Cheat, "legendware"),
        new("EZfrags", CheatKind.Cheat, "ezfrags"),
        new("Iniuria", CheatKind.Cheat, "iniuria"),
        new("Memesense", CheatKind.Cheat, "memesense"),
        new("Millionware", CheatKind.Cheat, "millionware"),
        new("Spirthack", CheatKind.Cheat, "spirthack"),
        new("PlagueCheat", CheatKind.Cheat, "plaguecheat"),
        new("ExLoader", CheatKind.Cheat, "exloader"),
        new("VAC Bypass", CheatKind.Cheat, "vacbypass"),
        new("EngineOwning", CheatKind.Cheat, "engineowning"),
        new("Phantom Overlay", CheatKind.Cheat, "phantomoverlay"),
        new("Interwebz", CheatKind.Cheat, "interwebz"),
        new("AimJunkies", CheatKind.Cheat, "aimjunkies"),
        new("Artificial Aiming", CheatKind.Cheat, "artificialaiming"),
        new("Lavicheats", CheatKind.Cheat, "lavicheats"),
        new("IWantCheats", CheatKind.Cheat, "iwantcheats"),
        new("SkyCheats", CheatKind.Cheat, "skycheats"),
        new("SecureCheats", CheatKind.Cheat, "securecheats"),
        new("Aimmy", CheatKind.Cheat, "aimmy"),
        new("Onetap", CheatKind.Cheat, "onetap") { IsAmbiguous = true },
        new("Neverlose", CheatKind.Cheat, "neverlose") { IsAmbiguous = true },
        new("Interium", CheatKind.Cheat, "interium") { IsAmbiguous = true },
        new("skeet.cc", CheatKind.Cheat, "skeetcc") { IsAmbiguous = true },
        new("Unibot", CheatKind.Cheat, "unibot") { IsAmbiguous = true },

        // GTA ve FiveM
        new("Kiddion's Modest Menu", CheatKind.Cheat, "modestmenu", "kiddion", "kiddions", "kiddionsmodestmenu"),
        new("YimMenu", CheatKind.Cheat, "yimmenu"),
        new("2Take1", CheatKind.Cheat, "2take1", "2take1menu", "popstardevs"),
        new("Cherax", CheatKind.Cheat, "cherax"),
        new("Kekhack", CheatKind.Cheat, "kekhack"),
        new("Ozark", CheatKind.Cheat, "ozarkmenu"),
        new("Stand", CheatKind.Cheat, "standlaunchpad"),
        new("Stand", CheatKind.Cheat, "stand") { IsAmbiguous = true, RequiredChild = "Lua Scripts" },
        new("Eulen", CheatKind.Cheat, "eulen") { IsAmbiguous = true },
        new("skript.gg", CheatKind.Cheat, "skriptgg") { IsAmbiguous = true },

        // Rob Run: ötekiler adındaki sözcüklerden tanınır, "menu" ise tek başına bir şey anlatmaz.
        new("Rob Run Menu", CheatKind.Cheat, "robrunmenu") { IsAmbiguous = true },

        // Roblox
        new("JJSploit", CheatKind.Cheat, "jjsploit"),
        new("Synapse X", CheatKind.Cheat, "synapsex"),
        new("SirHurt", CheatKind.Cheat, "sirhurt"),
        new("ProtoSmasher", CheatKind.Cheat, "protosmasher"),
        new("Nezur", CheatKind.Cheat, "nezur"),
        new("Seliware", CheatKind.Cheat, "seliware"),
        new("Zorara", CheatKind.Cheat, "zorara"),
        new("WeAreDevs", CheatKind.Cheat, "wearedevs"),
        new("Oxygen U", CheatKind.Cheat, "oxygenu"),
        new("Arceus X", CheatKind.Cheat, "arceusx"),
        new("Vega X", CheatKind.Cheat, "vegax") { IsAmbiguous = true },
        new("Delta Executor", CheatKind.Cheat, "deltaexecutor"),
        new("Xeno Executor", CheatKind.Cheat, "xenoexecutor", "xenoui"),
        new("Scriptware", CheatKind.Cheat, "scriptware") { IsAmbiguous = true },
        new("Krnl", CheatKind.Cheat, "krnl") { IsAmbiguous = true },
        new("Fluxus", CheatKind.Cheat, "fluxus") { IsAmbiguous = true },
        new("Solara", CheatKind.Cheat, "solara") { IsAmbiguous = true },
        new("Evon", CheatKind.Cheat, "evon") { IsAmbiguous = true },

        // Minecraft
        new("Wurst", CheatKind.Cheat, "wurstclient"),
        new("Meteor Client", CheatKind.Cheat, "meteorclient"),
        new("LiquidBounce", CheatKind.Cheat, "liquidbounce"),
        new("Aristois", CheatKind.Cheat, "aristois"),
        new("Inertia Client", CheatKind.Cheat, "inertiaclient"),
        new("RusherHack", CheatKind.Cheat, "rusherhack"),
        new("BleachHack", CheatKind.Cheat, "bleachhack"),
        new("ThunderHack", CheatKind.Cheat, "thunderhack"),
        new("SalHack", CheatKind.Cheat, "salhack"),
        new("Sigma Client", CheatKind.Cheat, "sigmaclient", "sigmajello", "sigma5"),
        new("FDP Client", CheatKind.Cheat, "fdpclient"),
        new("KAMI Blue", CheatKind.Cheat, "kamiblue"),
        new("Impact Client", CheatKind.Cheat, "impactclient"),
        new("Vape Client", CheatKind.Cheat, "vapev4", "vapelite", "vapeclient"),
        new("Horion", CheatKind.Cheat, "horion", "horioninjector") { IsAmbiguous = true },

        // LoL, Knight Online, Metin2 ve botlar
        new("LeagueSharp", CheatKind.Cheat, "leaguesharp"),
        new("EnsoulSharp", CheatKind.Cheat, "ensoulsharp"),
        new("EloBuddy", CheatKind.Cheat, "elobuddy"),
        new("HanBot", CheatKind.Cheat, "hanbot"),
        new("Bot of Legends", CheatKind.Cheat, "botoflegends", "bolstudio"),
        new("R3nzSkin", CheatKind.Cheat, "r3nzskin"),
        new("KOXP", CheatKind.Cheat, "koxp"),
        new("M2Bob", CheatKind.Bot, "m2bob"),
        new("phBot", CheatKind.Bot, "phbot"),
        new("OpenKore", CheatKind.Bot, "openkore"),
        new("L2Walker", CheatKind.Bot, "l2walker"),
        new("Honorbuddy", CheatKind.Bot, "honorbuddy"),

        new("UnknownCheats", CheatKind.Site, "unknowncheats"),
        new("elitepvpers", CheatKind.Site, "elitepvpers"),
        new("MPGH", CheatKind.Site, "mpgh", "mpghnet") { IsAmbiguous = true },

        // Tek kişilik oyunlar
        new("WeMod", CheatKind.Trainer, "wemod"),
        new("PLITCH", CheatKind.Trainer, "plitch"),
        new("Cheat Happens", CheatKind.Trainer, "cheathappens"),
        new("MrAntiFun", CheatKind.Trainer, "mrantifun"),
        new("FLiNG Trainer", CheatKind.Trainer, "flingtrainer"),
        new("Menyoo", CheatKind.Trainer, "menyoo", "menyoostuff"),
        new("Enhanced Native Trainer", CheatKind.Trainer, "enhancednativetrainer"),

        new("Otomatik tıklayıcı", CheatKind.AutoClicker, "autoclicker"),
        new("OP Auto Clicker", CheatKind.AutoClicker, "opautoclicker"),
        new("GS Auto Clicker", CheatKind.AutoClicker, "gsautoclicker"),
        new("Speed Auto Clicker", CheatKind.AutoClicker, "speedautoclicker"),
        new("Fast Auto Clicker", CheatKind.AutoClicker, "fastautoclicker"),
    ];

    private static readonly Dictionary<string, CheatTool> ByAlias =
        Tools.SelectMany(tool => tool.Aliases, (tool, alias) => (tool, alias)).ToDictionary(pair => pair.alias, pair => pair.tool, StringComparer.Ordinal);

    /// <summary>Yalnızca .minecraft klasörünün içinde anlam taşıyan kısa adlar.</summary>
    private static readonly Dictionary<string, CheatTool> MinecraftFolders = new(StringComparer.Ordinal)
    {
        ["wurst"] = ByAlias["wurstclient"],
        ["meteor"] = ByAlias["meteorclient"],
        ["impact"] = ByAlias["impactclient"],
        ["inertia"] = ByAlias["inertiaclient"],
        ["sigma"] = ByAlias["sigmaclient"],
        ["vape"] = ByAlias["vapeclient"],
        ["future"] = new("Future Client", CheatKind.Cheat, "futureclient"),
        ["konas"] = new("Konas", CheatKind.Cheat, "konas"),
    };

    /// <summary>Counter-Strike'ın kendi klasöründe hilelerin açtığı ayar klasörleri.</summary>
    private static readonly Dictionary<string, CheatTool> CounterStrikeFolders = new(StringComparer.Ordinal)
    {
        ["nl"] = ByAlias["neverlose"],
        ["ot"] = ByAlias["onetap"],
        ["gamesense"] = ByAlias["skeetcc"],
        ["skeet"] = ByAlias["skeetcc"],
        ["fatality"] = new("Fatality", CheatKind.Cheat, "fatalitywin") { IsAmbiguous = true },
        ["primordial"] = new("Primordial", CheatKind.Cheat, "primordialdev") { IsAmbiguous = true },
        ["pandora"] = new("Pandora", CheatKind.Cheat, "pandoragg") { IsAmbiguous = true },
    };

    /// <summary>Araçların kendi ayar anahtarları (HKEY_CURRENT_USER). Kayıt koruması yalnızca bunların silinmesine izin verir.</summary>
    public static IReadOnlySet<string> SettingsKeys { get; } =
        Tools.Select(tool => tool.SettingsKey).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);

    public static CheatTool? FindInMinecraft(string folderName) =>
        Find(folderName) ?? MinecraftFolders.GetValueOrDefault(TextFold.Compact(folderName));

    public static CheatTool? FindInCounterStrike(string folderName) =>
        Find(folderName) ?? CounterStrikeFolders.GetValueOrDefault(TextFold.Compact(folderName));

    /// <summary>Klasör ya da (uzantısız) dosya adı bilinen bir araca uyuyor mu?</summary>
    public static CheatTool? Find(string name)
    {
        string compact = TextFold.Compact(name);
        string rest = compact;
        while (rest.Length > 0)
        {
            if (ByAlias.TryGetValue(rest, out CheatTool? tool))
            {
                return tool;
            }

            string shorter = WithoutSuffix(rest);
            if (shorter.Length == rest.Length)
            {
                break;
            }

            rest = shorter;
        }

        // Adın başında "cheatengine75…", ortasında "knight online koxp 2024".
        return ByAlias.FirstOrDefault(pair => pair.Key.Length >= ShortestPrefix && !pair.Value.IsAmbiguous
                && compact.StartsWith(pair.Key, StringComparison.Ordinal)).Value
            ?? NameTokens.Of(name).Select(token => ByAlias.GetValueOrDefault(token)).FirstOrDefault(tool => tool is { IsAmbiguous: false });
    }

    private static string WithoutSuffix(string compact)
    {
        string trimmed = compact.TrimEnd('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
        if (trimmed.Length < compact.Length)
        {
            return trimmed;
        }

        return Array.Find(Suffixes, suffix => compact.EndsWith(suffix, StringComparison.Ordinal)) is { } found
            ? compact[..^found.Length]
            : compact;
    }

    /// <summary>Aracın ne olduğunu ve neden durmaması gerektiğini anlatır.</summary>
    public static string About(CheatKind kind) => kind switch
    {
        CheatKind.Injector => "Çalışan bir oyunun içine dışarıdan kod yükleyen araç. Hileler oyuna çoğunlukla böyle girer.",
        CheatKind.Spoofer => "Bilgisayarının donanım kimliğini değiştiren araç.",
        CheatKind.DriverLoader => "Windows'un güvenlik denetimini aşıp sisteme izinsiz sürücü yükleyen araç.",
        CheatKind.Bot => "Oyunu senin yerine oynayan program.",
        CheatKind.Site => "Hile paylaşılan bir siteden indirilmiş dosya.",
        CheatKind.Trainer => "Tek kişilik oyunlarda sınırsız can ya da para gibi hileler açan program.",
        CheatKind.MemoryTool => "Çalışan bir oyundaki can ya da para gibi değerleri değiştiren program.",
        CheatKind.AutoClicker => "Fareye senin yerine art arda tıklayan program.",
        _ => "Bilinen bir oyun hilesi.",
    };

    public static string Reason(CheatKind kind) => kind switch
    {
        CheatKind.Injector or CheatKind.Bot => "Oyun hesabının kapanmasına yol açabilir.",
        CheatKind.Spoofer => "Windows'u ve program lisanslarını bozabilir.",
        CheatKind.DriverLoader => "Bilgisayarını zararlı yazılımlara açık bırakır.",
        CheatKind.Site => "İçinde hile, hatta şifre çalan bir yazılım olabilir.",
        CheatKind.Trainer or CheatKind.MemoryTool => "Açıkken çevrimiçi oyuna girersen hesabını riske atar.",
        CheatKind.AutoClicker => "Kendi başına zararsız ama çevrimiçi oyunlarda hile sayılır.",
        _ => "Oyun hesabının kapanmasına yol açabilir. Bu programlar sık sık şifre çalan yazılım da taşır.",
    };

    public static string Effect(CheatKind kind) => kind switch
    {
        CheatKind.Site => "İndirdiğin bu dosya gider. İçinden bir şey kurduysan o ayrıca durur.",
        CheatKind.Spoofer => "Bu araç artık çalışmaz. Daha önce değiştirdiği kimlik eski haline dönmeyebilir.",
        _ => "Bu araç artık çalışmaz. Oyunların yerinde kalır.",
    };

    /// <summary>Tek kişilik oyunlarda bilerek kullanılan araçlar işaretli gelmez, karar kullanıcının.</summary>
    public static bool MayBeWanted(CheatKind kind) => kind is CheatKind.Trainer or CheatKind.MemoryTool or CheatKind.AutoClicker;
}
