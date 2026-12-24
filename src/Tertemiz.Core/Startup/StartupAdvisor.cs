using System.Diagnostics;
using System.Text.RegularExpressions;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;

namespace Tertemiz.Core.Startup;

/// <summary>Açılışta başlayan bir program için öneri.</summary>
public enum StartupAdvice
{
    CanDisable,
    YourCall,
    Keep,
}

/// <summary>Açılış girdisinin kullanıcıya gösterilen hali.</summary>
public sealed record StartupInfo(StartupEntry Entry, string Name, StartupAdvice Advice, string Explanation)
{
    /// <summary>İmzanın sahibi; program imzasızsa null.</summary>
    public string? Publisher { get; init; }

    /// <summary>Başlatılacak program bilgisayarda yok.</summary>
    public bool IsMissing { get; init; }
}

/// <summary>Açılış girdilerine anlaşılır bir ad ve "kapatırsam ne olur" açıklaması verir.</summary>
public sealed partial class StartupAdvisor(KnownPaths paths)
{
    private const string UnknownText = "Kapatırsan yalnızca kendiliğinden başlamaz. İstediğinde elle açabilirsin.";

    private sealed record Known(string? Name, StartupAdvice Advice, string Text, params string[] Programs);

    /// <summary>
    /// Yaygın programlar. Listede olmayan program için öneri verilmez, karar kullanıcıya bırakılır:
    /// tanınmayan bir şeyi "gereksiz" diye göstermek yanıltıcı olur.
    /// </summary>
    private static readonly Known[] Catalog =
    [
        new("Windows Güvenliği", StartupAdvice.Keep, "Virüs koruması uyarılarını gösterir.", "SecurityHealthSystray"),
        new("Riot Vanguard", StartupAdvice.Keep, "Riot oyunlarının hile koruması. Kapatırsan Valorant ve League of Legends açılmayabilir.", "vgtray"),
        new(null, StartupAdvice.Keep, "Virüs koruması. Açık kalması gerekir.", "avp", "avpui", "egui", "ekrn", "bdagent", "avastui", "avgui", "mbamtray", "mbam"),
        new(null, StartupAdvice.Keep, "Ses kartının ayarları. Kapatırsan mikrofon ya da kulaklık algılaması bozulabilir.", "RtkAudUService64", "RtHDVCpl", "RAVCpl64", "WavesSvc64", "NahimicSvc64"),
        new(null, StartupAdvice.Keep, "Dokunmatik yüzeyin hareketleri bununla çalışır.", "SynTPEnh", "ETDCtrl", "AsusTPLoader"),
        new("Google güncelleyicisi", StartupAdvice.Keep, "Chrome'un güvenlik güncellemelerini getirir. Kısa süre çalışıp kapanır.", "GoogleUpdate", "updater"),
        new("Microsoft Edge güncelleyicisi", StartupAdvice.Keep, "Edge'in güvenlik güncellemelerini getirir. Kısa süre çalışıp kapanır.", "MicrosoftEdgeUpdate"),
        new("AMD ekran kartı ayarları", StartupAdvice.Keep, "Ekran kartı için yaptığın ayarları açılışta uygular.", "cncmd", "RadeonSoftware"),
        new("AMD oyun kaydı", StartupAdvice.CanDisable, "Oyun içi kayıt ve yayın için. Kullanmıyorsan kapatabilirsin.", "RSServCmd"),
        new("AMD gürültü engelleme", StartupAdvice.CanDisable, "Mikrofon ve hoparlördeki arka plan sesini temizler. Kullanmıyorsan kapatabilirsin.", "AMDNoiseSuppression"),
        new("Steam", StartupAdvice.CanDisable, "Oyun açtığında kendiliğinden başlar, açılışta beklemesi gerekmez.", "steam"),
        new("Epic Games", StartupAdvice.CanDisable, "Oyun açtığında kendiliğinden başlar, açılışta beklemesi gerekmez.", "EpicGamesLauncher"),
        new("Riot Client", StartupAdvice.CanDisable, "Oyun açtığında kendiliğinden başlar, açılışta beklemesi gerekmez.", "RiotClientServices"),
        new(null, StartupAdvice.CanDisable, "Oyun açtığında kendiliğinden başlar, açılışta beklemesi gerekmez.", "EADesktop", "EALauncher", "Origin", "upc", "UbisoftConnect", "GalaxyClient", "Battle.net", "Battle.net Launcher", "Launcher", "RockstarService", "FACEIT-launcher", "FACEIT"),
        new("Discord", StartupAdvice.CanDisable, "Kapatırsan sen açana kadar mesaj bildirimi gelmez.", "Discord", "DiscordPTB", "DiscordCanary"),
        new(null, StartupAdvice.CanDisable, "Kapatırsan sen açana kadar mesaj bildirimi gelmez.", "Telegram", "WhatsApp", "slack", "ms-teams", "Teams", "Skype", "Zoom", "Viber"),
        new("Spotify", StartupAdvice.CanDisable, "Müzik dinlemek istediğinde elle açabilirsin.", "Spotify", "SpotifyWebHelper"),
        new(null, StartupAdvice.CanDisable, "Tarayıcıyı arka planda hazır bekletir ve bellek harcar.", "msedge", "chrome", "opera", "launcher_opera", "brave", "vivaldi", "firefox"),
        new("OneDrive", StartupAdvice.YourCall, "Dosyalarını buluta yedekler. Kapatırsan sen açana kadar eşitleme durur.", "OneDrive", "OneDriveLauncher"),
        new(null, StartupAdvice.YourCall, "Dosyalarını buluta yedekler. Kapatırsan sen açana kadar eşitleme durur.", "GoogleDriveFS", "Dropbox", "MEGAsync", "iCloudServices", "iCloudDrive"),
        new(null, StartupAdvice.YourCall, "Farenin, klavyenin ya da kulaklığının özel tuş ve ışık ayarları için. Kullanmıyorsan kapatabilirsin.", "lghub", "lghub_system_tray", "LCore", "SteelSeriesGG", "SteelSeriesEngine", "Razer Synapse 3", "RazerAppEngine", "iCUE", "NGenuity2", "ArmouryCrate", "ArmourySwAgent"),
        new("GIGABYTE Control Center", StartupAdvice.YourCall, "Anakartın fan ve ışık ayarları için. Özel ayar yapmadıysan kapatabilirsin.", "GCC"),
        new(null, StartupAdvice.CanDisable, "Uzaktan bağlantı programı. Bu bilgisayara uzaktan bağlanılmıyorsa kapat.", "AnyDesk", "TeamViewer", "parsecd", "RustDesk"),
        new(null, StartupAdvice.CanDisable, "Kullanacağın zaman elle açabilirsin.", "Docker Desktop", "jetbrains-toolbox", "Overwolf", "OverwolfLauncher", "Medal", "CCleaner64", "CCleaner", "Creative Cloud", "AdobeGCInvokerUtility", "acrotray", "iTunesHelper", "jusched", "qbittorrent", "uTorrent", "BitTorrent", "CurseForge"),
    ];

    private static readonly Dictionary<string, Known> ByProgram = Catalog
        .SelectMany(known => known.Programs.Select(program => (program, known)))
        .ToDictionary(pair => pair.program, pair => pair.known, StringComparer.OrdinalIgnoreCase);

    /// <summary>Programın ne olduğunu söylemeyen genel açıklamalar.</summary>
    private static readonly string[] VagueDescriptions = ["update", "updater", "setup", "launcher", "application", "host", "helper", "service"];

    /// <summary>Girdinin programına bakıp açıklamasını hazırlar. İmza denetimi büyük dosyada zaman alır, arayüzü bekletmeden çağrılmalı.</summary>
    public StartupInfo Describe(StartupEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        string name = Clean(entry.Name);
        if (entry.ExecutablePath is not { } program)
        {
            return new StartupInfo(entry, name, StartupAdvice.YourCall, UnknownText);
        }

        if (LocalFile.Check(program) == Presence.Missing)
        {
            return new StartupInfo(entry, name, StartupAdvice.CanDisable, "Programı artık bilgisayarda yok. Temizlik taraması bu kaydı kaldırmayı önerir.")
            {
                IsMissing = true,
            };
        }

        string? publisher = FileSignature.Read(program) is { IsValid: true } signature ? signature.Publisher : null;
        if (ByProgram.GetValueOrDefault(LaunchedProgram(entry, program)) is { } known)
        {
            return new StartupInfo(entry, known.Name ?? Describe(program) ?? name, known.Advice, known.Text) { Publisher = publisher };
        }

        // Komut satırı araçları (cmd, powershell…) Windows'undur ama başlattıkları şey olmayabilir: adı girdiden alınır.
        // Windows ve Program Files klasörlerine yönetici izni olmadan yazılamaz; imzasızlık orada tek başına şüpheli değildir.
        bool isWindows = PathGuard.IsSameOrInside(program, paths.Windows);
        bool isInstalled = isWindows || PathGuard.IsSameOrInside(program, paths.ProgramFiles) || PathGuard.IsSameOrInside(program, paths.ProgramFilesX86);
        string text = publisher is null && !isInstalled ? "İmzasız, yani kimin yazdığı belli değil. Tanımıyorsan kapat." : UnknownText;
        return new StartupInfo(entry, (isWindows ? null : Describe(program)) ?? name, StartupAdvice.YourCall, text) { Publisher = publisher };
    }

    /// <summary>Programın ve aynı klasördeki yardımcılarının şu an kullandığı bellek.</summary>
    public long MemoryOf(StartupEntry entry, IReadOnlyList<ProgramUsage> usage)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(usage);
        if (entry.ExecutablePath is not { } program || Path.GetDirectoryName(program) is not { Length: > 0 } folder)
        {
            return 0;
        }

        bool shared = PathGuard.IsSameOrInside(program, paths.Windows);
        return usage
            .Where(running => running.Path is { } path
                && (shared ? path.Equals(program, StringComparison.OrdinalIgnoreCase) : PathGuard.IsSameOrInside(path, folder)))
            .Sum(running => running.Memory);
    }

    /// <summary>Discord gibi programlar "Update.exe --processStart Discord.exe" ile başlar: asıl program ikincisidir.</summary>
    private static string LaunchedProgram(StartupEntry entry, string program) =>
        ProcessStart().Match(entry.Command ?? "") is { Success: true } match
            ? Path.GetFileNameWithoutExtension(match.Groups[1].Value)
            : Path.GetFileNameWithoutExtension(program);

    private static string? Describe(string program)
    {
        try
        {
            string? text = FileVersionInfo.GetVersionInfo(program).FileDescription?.Trim();
            return string.IsNullOrEmpty(text) || VagueDescriptions.Contains(text, StringComparer.OrdinalIgnoreCase) ? null : text;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Görev adlarının sonundaki kullanıcı ve sürüm kimlikleri kullanıcıya bir şey söylemez.</summary>
    internal static string Clean(string name)
    {
        string clean = Identifiers().Replace(name, "").Trim(' ', '-', '_');
        return clean.Length == 0 ? name : clean;
    }

    [GeneratedRegex(@"\{[0-9A-Fa-f-]{36}\}|S-1-5-[\d-]+|\d+(\.\d+){2,}")]
    private static partial Regex Identifiers();

    [GeneratedRegex(@"--processStart[ =]+""?([^""\s]+\.exe)", RegexOptions.IgnoreCase)]
    private static partial Regex ProcessStart();
}
