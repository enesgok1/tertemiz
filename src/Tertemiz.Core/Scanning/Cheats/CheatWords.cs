using Tertemiz.Core.Text;

namespace Tertemiz.Core.Scanning.Cheats;

/// <summary>Bir adın hile aracına ne kadar benzediği.</summary>
/// <param name="Score">3 ve üstü "muhtemel", 2 "şüpheli".</param>
/// <param name="Words">Puanı getiren sözcükler; kullanıcıya neden olarak gösterilir.</param>
internal readonly record struct NameRating(int Score, IReadOnlyList<string> Words)
{
    public const int Suspicious = 2;
    public const int Likely = 3;

    public static NameRating None { get; } = new(0, []);
}

/// <summary>Listede olmayan araçları adındaki sözcüklerden tanır: "cs2-external-esp.exe", "valorant hile.rar".</summary>
internal static class CheatWords
{
    /// <summary>Başka hiçbir anlamı olmayan sözcükler; bitişik yazılmış uzun bir adın ortasında da aranır.</summary>
    private static readonly string[] Unmistakable =
        ["aimbot", "wallhack", "triggerbot", "spinbot", "speedhack", "radarhack", "silentaim", "norecoil", "skinchanger"];

    private static readonly HashSet<string> Strong = new(StringComparer.Ordinal)
    {
        "softaim", "aimlock", "colorbot", "esphack", "dllinjector", "hwidspoofer", "hwidspoof", "robloxexecutor", "manualmap",
        "vacbypass", "eacbypass", "bebypass", "battleyebypass", "vanguardbypass", "faceitbypass", AntiCheatBypass,
        "hile", "hilesi", "hileli",
    };

    private static readonly HashSet<string> Medium = new(StringComparer.Ordinal)
    {
        "cheat", "cheats", "cheatloader", "hack", "hacks", "hackloader", "hax", "injector", "enjektor", "spoofer", "spoof", "hwid",
        "godmode", "bunnyhop", "aimassist", "autoaim", "unlockall", "hileler", "hileleri", ModMenu,
    };

    /// <summary>Tek başına masum; yalnızca rekabetçi bir oyunun adıyla yan yana gelince anlam taşır.</summary>
    private static readonly HashSet<string> Weak = new(StringComparer.Ordinal)
    {
        "external", "internal", "loader", "undetected", "bypass", "dumper", "offsets", "aim", "esp", "legit", "rage", "trainer",
        "radar", "macro", "makro", "recoil", "bhop", "executor",
    };

    private static readonly HashSet<string> Shooters = new(StringComparer.Ordinal)
    {
        "cs2", "csgo", "counterstrike", "valorant", "valo", "pubg", "fortnite", "fivem", "warzone", "tarkov", "r6", "r6s",
        "overwatch", "dayz", "zula", "wolfteam", "robrun",
    };

    /// <summary>Oyun adı olabileceği gibi başka anlamı da olan sözcükler (Rust dili, Apex veri aracı).</summary>
    private static readonly HashSet<string> OtherGames = new(StringComparer.Ordinal)
    {
        "rust", "apex", "siege", "cod", "knight", "lol", Minecraft, "gta", "gta5", "gtav", "rdr2", "roblox", "metin", "metin2",
        "pointblank",
    };

    /// <summary>Hileyi değil karşıtını, bir belgeyi, yazı tipini ya da başka bir alanı anlatan sözcükler.</summary>
    private static readonly HashSet<string> Innocent = new(StringComparer.Ordinal)
    {
        // Korunma ve temizlik araçları
        "anti", "anticheat", "antihack", "detector", "detection", "remover", "removal", "scanner", "cleaner", "guard", "shield",
        "protection", "koruma", "korumasi", "kontrol", "kontrolu", "temizleyici", "temizleme", "temizlik", "tespit", "tespiti",
        "kaldirma", "engelleyici", "kalinti", "kalintisi", "kalintilari",
        // Belgeler, dersler, yazı tipleri
        "sheet", "sheets", "cheatsheet", "ttf", "otf", "font", "fonts", "nerd", "ctf", "course", "kurs", "ders", "egitim",
        "tutorial", "book", "kitap", "excel", "office", "matematik",
        // Hesap denetimi ve lisans
        "denetim", "denetimi", "riski", "muhasebe", "finansal", "vergi", "adobe", "photoshop", "illustrator", "activation",
        "activator", "kms",
        // Nişan çalışma programları
        "aimtrainer", "aimlab", "aimlabs", "kovaak", "kovaaks", "aimbooster",
    };

    private static readonly string[] InnocentNames =
    [
        "nethack", "hacknet", "hackathon", "hackrf", "hackmd", "hackintosh", "hackthebox", "hackandslash", "hacknslash", "hackgu",
        "hacktoberfest", "hackgen", "lifehack", "growthhack", "simpleinjector",
    ];

    private const string AntiCheatBypass = "anticheatbypass";
    private const string ModMenu = "modmenu";
    private const string Minecraft = "minecraft";

    /// <param name="name">Uzantısız dosya ya da klasör adı.</param>
    public static NameRating Rate(string name)
    {
        string compact = TextFold.Compact(name);
        // "Hack" aynı zamanda çok kullanılan bir yazı tipi.
        if (compact == "hack" || Array.Exists(InnocentNames, safe => compact.StartsWith(safe, StringComparison.Ordinal)))
        {
            return NameRating.None;
        }

        HashSet<string> tokens = NameTokens.Of(name);
        if (tokens.Overlaps(Innocent) && !tokens.Contains(AntiCheatBypass))
        {
            return NameRating.None;
        }

        List<string> strong = [.. Unmistakable.Where(word => compact.Contains(word, StringComparison.Ordinal)), .. tokens.Where(Strong.Contains)];
        List<string> medium = Except(tokens.Where(Medium.Contains), strong);
        List<string> weak = Except(tokens.Where(Weak.Contains), strong);
        List<string> shooters = [.. tokens.Where(Shooters.Contains)];
        List<string> games = [.. shooters, .. tokens.Where(OtherGames.Contains)];

        // Minecraft'ın "Mod Menu" modu masumdur; hile menüsü hep bir oyunun adıyla anılır.
        if (!games.Exists(game => game != Minecraft))
        {
            medium.Remove(ModMenu);
        }

        if (strong.Count + medium.Count > 0)
        {
            int score = (strong.Count * 3) + (medium.Count * 2) + (games.Count > 0 ? 1 : 0);
            return new NameRating(score, [.. strong, .. medium, .. games.Take(1)]);
        }

        return shooters.Count > 0 && weak.Count > 0
            ? new NameRating(weak.Count + 1, [.. weak, .. shooters.Take(1)])
            : NameRating.None;
    }

    /// <summary>"wallhack" bulunduysa içindeki "hack" ayrıca puan getirmesin.</summary>
    private static List<string> Except(IEnumerable<string> words, List<string> counted) =>
        [.. words.Where(word => !counted.Exists(other => other.Contains(word, StringComparison.Ordinal)))];
}
