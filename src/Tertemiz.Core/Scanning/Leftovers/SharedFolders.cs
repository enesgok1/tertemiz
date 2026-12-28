using Tertemiz.Core.Inventory;
using Tertemiz.Core.Safety;
using Tertemiz.Core.Text;

namespace Tertemiz.Core.Scanning.Leftovers;

/// <summary>
/// Kaldırılmış bir programa ait olmadığı bilinen klasörler: Windows'un ve donanım üreticilerinin kendi klasörleri,
/// birçok programın ortak kullandıkları ve şifre, cüzdan, oyun koruması gibi asla önerilmemesi gerekenler.
/// </summary>
internal static class SharedFolders
{
    /// <summary>Sadeleştirilmiş adlar (küçük harf, işaretsiz).</summary>
    private static readonly HashSet<string> Names = new(StringComparer.Ordinal)
    {
        // Windows
        "applicationdata", "applicationverifier", "comms", "commonfiles", "connecteddevicesplatform", "crashdumps", "d3dscache",
        "dbg", "desktop", "diagnostics", "documents", "elevateddiagnostics", "emieu", "emiesitelist", "emieuserlist",
        "emiebrowsermodelist", "favorites", "history", "hyperv", "identities", "iis", "iisexpress", "inetcache", "inethistory",
        "internetexplorer", "isolatedstorage", "macromedia", "modifiablewindowsapps", "msbuild", "networkservice",
        "packagecache", "packages", "peerdistrepub", "penworkspace", "placeholdertilelogofolder", "programs", "publishers",
        "referenceassemblies", "softwaredistribution", "ssh", "startmenu", "temp", "templates", "temporaryinternetfiles",
        "tiledatalayer", "uninstallinformation", "useraccountpictures", "usoprivate", "usoshared", "virtualstore", "whesvc",
        "lxss", "wsl", "groove", "gamedvr",

        // Donanım üreticileri: sürücüler kayıt bırakmadan bu klasörleri kullanır
        "amd", "amdcommon", "amdtools", "ati", "nvidia", "nvidiacorporation", "intel", "realtek", "radeoninstaller", "comgr",
        "intl", "asus", "msi", "gigabyte", "asrock", "dell", "hp", "lenovo", "acer",

        // Birçok programın ortak kullandığı bileşenler
        "bugsplat", "bugsplatrc", "cache", "cef", "crashreportclient", "gameanalytics", "electron", "electronbuilder",
        "fontconfig", "sentry", "squirreltemp", "unrealengine", "unrealenginelauncher", "defaultcompany", "java", "sun", "oracle",
        "cachedassets", "ebwebview",

        // Oyun motorları: içindeki her klasör ayrı bir oyunundur, LeftoverScanner onlara tek tek bakar
        "godot", "love", "renpy",

        // Yazılım geliştirme araçları
        "android", "awstoolkit", "bun", "cargo", "composer", "deno", "docker", "dotnet", "dotslash", "gcloud", "gem", "github",
        "githubcli", "git", "gobuild", "gradle", "identityservice", "jetbrains", "jupyter", "kotlin", "matplotlib", "maven",
        "msplaywright", "msplaywrightgo", "nodegyp", "nodejs", "npm", "npmcache", "nuget", "nvm", "packer", "pip", "plastic4",
        "pnpm", "pnpmcache", "pnpmstate", "pnpmstore", "prisma", "pypa", "python", "ruff", "rustup", "servicehub", "typescript",
        "unity", "unityhub", "uv", "virtualenv", "virtualbox", "vmware", "vstelemetry", "xdgconfig", "xdgdata", "yarn", "astro",
        "comvercelcli", "easclipackage", "eascli", "expo", "fastmcp", "vitest", "claude", "claudecli", "gsutil", "google",
    };

    /// <summary>
    /// Cüzdan, şifre kasası, mesajlaşma ve oyun kimliği: program kaldırılmış olsa bile içindekiler geri gelmez, hiç önerilmez.
    /// </summary>
    private static readonly HashSet<string> Irreplaceable = new(StringComparer.Ordinal)
    {
        "1password", "atomic", "authy", "armory", "binance", "bitcoin", "bitwarden", "coinomi", "dashlane", "dogecoin", "electrum",
        "ethereum", "exodus", "guarda", "keepass", "keepassxc", "lastpass", "ledgerlive", "litecoin", "metamask", "monero",
        "signal", "telegramdesktop", "thunderbird", "trezorsuite", "wasabiwallet", "whatsapp", "winauth", "zcash", "enpass",
        "nordpass", "roboform", "stickypassword", "outlook", "bitmonero", "multibit",

        // FiveM'in oyuncu kimliği
        "digitalentitlements", "citizenfx",
    };

    /// <summary>Klasör kalıntı taramasının dışında mı tutulmalı?</summary>
    public static bool Contains(string name)
    {
        string compact = TextFold.Compact(name);
        return Names.Contains(compact)
            || Irreplaceable.Contains(compact)
            || AntiCheat.Contains(name)
            || compact.StartsWith("microsoft", StringComparison.Ordinal)
            || compact.StartsWith("windows", StringComparison.Ordinal)
            || compact.StartsWith("regid", StringComparison.Ordinal)
            // "eas-cli-nodejs", "prisma-nodejs": Node.js araçlarının ayar klasörleri.
            || compact.EndsWith("nodejs", StringComparison.Ordinal)
            || name.StartsWith('.')
            || NameMatcher.IsGeneric(name)
            || HasNoReadableName(compact);
    }

    /// <summary>{GUID} ya da 3fa9c1… gibi adlardan klasörün sahibi anlaşılamaz.</summary>
    internal static bool HasNoReadableName(string compactName)
    {
        const int ShortestHash = 16;
        return compactName.Length < 2 || (compactName.Length >= ShortestHash && compactName.All(char.IsAsciiHexDigit));
    }
}
