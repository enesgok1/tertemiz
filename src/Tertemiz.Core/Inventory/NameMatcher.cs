using System.Globalization;
using Tertemiz.Core.Text;

namespace Tertemiz.Core.Inventory;

/// <summary>
/// "Bu klasör kurulu bir programa ait olabilir mi?" sorusunu yanıtlar. Yanlışlıkla "eski kalıntı" demek,
/// kalıntıyı kaçırmaktan kötüdür: en küçük benzerlikte bile "ait olabilir" der.
/// </summary>
public sealed class NameMatcher
{
    /// <summary>Tek başına hiçbir programı ayırt etmeyen sözcükler.</summary>
    private static readonly HashSet<string> GenericWords = new(StringComparer.Ordinal)
    {
        "application", "applications", "apps", "beta", "bin", "cache", "client", "common", "company", "config", "corp",
        "corporation", "data", "desktop", "development", "digital", "driver", "drivers", "edition", "engine", "entertainment",
        "files", "free", "game", "games", "gaming", "global", "group", "helper", "home", "host", "inc", "install", "installer",
        "interactive", "international", "launcher", "library", "limited", "local", "manager", "media", "microsoft", "mobile",
        "network", "online", "package", "platform", "player", "plugin", "plugins", "portable", "premium", "production",
        "productions", "professional", "program", "programs", "project", "projects", "public", "publishing", "release", "runtime",
        "saved", "server", "service", "services", "settings", "setup", "software", "solutions", "studio", "studios", "suite",
        "support", "system", "systems", "team", "technologies", "technology", "temp", "test", "tool", "tools", "update",
        "updater", "user", "users", "utilities", "utility", "version", "video", "windows", "world", "yeni", "klasor", "eski",
        "with", "from", "your", "this", "that",
        // Her programın içinde bulunan teknik klasörler.
        "assets", "backup", "backups", "content", "crash", "crashes", "crashpad", "crashreports", "database", "debug", "default",
        "docs", "documentation", "downloads", "dump", "dumps", "extensions", "fonts", "icons", "images", "lib", "libs", "license",
        "licenses", "locale", "locales", "localstorage", "log", "logs", "models", "modules", "music", "platforms", "profile",
        "profiles", "redist", "resource", "resources", "save", "savedgames", "savegame", "savegames", "saves", "scripts",
        "shaders", "sounds", "storage", "styles", "textures", "themes", "tmp", "translations", "updates", "userdata", "web",
        "webcache", "webview",
    };

    private readonly HashSet<string> _compactNames = new(StringComparer.Ordinal);
    private readonly HashSet<string> _words = new(StringComparer.Ordinal);
    private readonly HashSet<string> _programFiles = new(StringComparer.Ordinal);

    public int Count => _compactNames.Count;

    /// <summary>Bilgisayarda var olduğu bilinen bir ad ekler (program, yayıncı, oyun, klasör, exe).</summary>
    public void Add(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        string compact = TextFold.Compact(name);
        if (compact.Length < 2 || GenericWords.Contains(compact))
        {
            return;
        }

        _compactNames.Add(compact);
        foreach (string word in TextFold.Words(name))
        {
            _words.Add(word);
        }
    }

    /// <summary>
    /// Kurulum klasörünün derinindeki bir program dosyasının adı. Orada "node", "python" gibi yardımcılar da bulunduğu için
    /// benzerlik aranmaz, yalnızca birebir aynı ad eşleşir; bu yüzden "NMS" gibi üç harfli ad da kabul edilir.
    /// </summary>
    public void AddProgramFile(string name)
    {
        const int ShortestName = 3;
        string compact = TextFold.Compact(name);
        if (compact.Length >= ShortestName && !GenericWords.Contains(compact) && !compact.All(char.IsAsciiDigit))
        {
            _programFiles.Add(compact);
        }
    }

    public bool Matches(string folderName) => FindMatch(folderName) is not null;

    /// <summary>
    /// Ad, bilinen bir adla birebir aynı mı? Program klasörlerinin içindeki "Code Cache", "18" gibi alt klasörler
    /// benzerlikle aranırsa her şeye benzediği için onlarda bu kullanılır.
    /// </summary>
    public bool MatchesExactly(string folderName)
    {
        string compact = TextFold.Compact(folderName);
        const int MeaningfulLength = 4;
        return _programFiles.Contains(compact)
            || (compact.Length >= MeaningfulLength && !compact.All(char.IsAsciiDigit) && _compactNames.Contains(compact));
    }

    /// <summary>"Logs", "Backup" gibi, hangi programa ait olduğu adından anlaşılamayan klasör.</summary>
    public static bool IsGeneric(string folderName) => GenericWords.Contains(TextFold.Compact(folderName));

    /// <summary>Klasör adının benzediği kurulu ad. Benzeyen yoksa null.</summary>
    internal string? FindMatch(string folderName)
    {
        string compact = TextFold.Compact(folderName);
        if (compact.Length < 2)
        {
            // Yalnızca işaret ya da başka alfabe: neye ait olduğu anlaşılamıyor, dokunulmaz.
            return folderName;
        }

        if (_compactNames.Contains(compact) || _words.Contains(compact) || _programFiles.Contains(compact))
        {
            return compact;
        }

        const int MeaningfulLength = 4;
        if (compact.Length >= MeaningfulLength && !GenericWords.Contains(compact)
            && _compactNames.FirstOrDefault(name => name.Length >= MeaningfulLength
                && (name.Contains(compact, StringComparison.Ordinal) || compact.Contains(name, StringComparison.Ordinal))) is { } similar)
        {
            return similar;
        }

        return TextFold.Words(folderName).Find(word => word.Length >= MeaningfulLength && !GenericWords.Contains(word)
            && !int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out _) && _words.Contains(word));
    }
}
