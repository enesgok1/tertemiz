using Tertemiz.Core.Text;

namespace Tertemiz.Core.Security;

/// <summary>Bir ayarın durumu, en ciddisi en üstte sıralansın diye önem sırasıyla.</summary>
public enum ProtectionLevel
{
    Danger,
    Attention,
    Unknown,
    Good,
}

/// <summary>Koruma sayfasındaki bir satır.</summary>
/// <param name="Detail">Ayarın şu anki hali ve kullanıcı için anlamı.</param>
public sealed record ProtectionCheck(ProtectionLevel Level, string Title, string Detail)
{
    /// <summary>Ayarın değiştirildiği Windows sayfası ya da programı.</summary>
    public string? SettingsPage { get; init; }

    /// <summary>Windows'ta düğmesi olmayan ayarlar için yöneticinin çalıştıracağı komut.</summary>
    public string? Command { get; init; }

    /// <summary>Ayar okunamadı, çünkü Windows onu yalnızca yöneticiye gösteriyor.</summary>
    public bool NeedsAdmin { get; init; }

    /// <summary>Tek tek kaldırılabilen Defender kayıtları.</summary>
    public IReadOnlyList<DefenderExclusion> Exclusions { get; init; } = [];

    /// <summary>Tek tek kapatılabilen hosts satırları.</summary>
    public IReadOnlyList<HostsEntry> Hosts { get; init; } = [];
}

/// <summary>Güvenlik ayarlarını kullanıcının anlayacağı satırlara çevirir. Hile kurarken kapatılması istenen ayarlara bakar.</summary>
public static class ProtectionReport
{
    private const string VirusPage = "windowsdefender://threat/";
    private const string FirewallPage = "windowsdefender://network/";
    private const string CoreIsolationPage = "windowsdefender://coreisolation/";
    private const string SmartScreenPage = "windowsdefender://appbrowser/";
    private const string UpdatePage = "ms-settings:windowsupdate";
    private const string ProxyPage = "ms-settings:network-proxy";
    private const string AccountControlProgram = "UserAccountControlSettings.exe";

    /// <summary>Windows'un kendi duraklatma sınırı beş hafta; daha uzunu bir araçla ayarlanmıştır.</summary>
    private static readonly TimeSpan LongestPause = TimeSpan.FromDays(36);

    /// <summary>Güncellemeyi yürüten hizmetler ve Windows'un onlara verdiği başlatma türü.</summary>
    internal static readonly IReadOnlyDictionary<string, string> UpdateServices = new Dictionary<string, string>
    {
        ["UsoSvc"] = "delayed-auto",
        ["wuauserv"] = "demand",
    };

    private static readonly string[] ProgramExtensions = ["exe", "dll", "sys", "scr", "com", "bat", "cmd", "ps1", "vbs", "js", "msi"];

    public static IReadOnlyList<ProtectionCheck> Create(ProtectionState state, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(state);
        ProtectionCheck?[] checks =
        [
            Antivirus(state),
            TamperProtection(state),
            Exclusions(state),
            AccountControl(state),
            DriverSignatures(state),
            DriverBlocklist(state),
            MemoryIntegrity(state),
            SecureBoot(state),
            Firewall(state),
            SmartScreen(state),
            WindowsUpdate(state, now),
            Hosts(state),
            Proxy(state),
        ];

        return [.. checks.OfType<ProtectionCheck>().OrderBy(check => check.Level)];
    }

    private static ProtectionCheck Antivirus(ProtectionState state) => Switch(
        state.Antivirus,
        "Virüs koruması",
        "Açık.",
        ProtectionLevel.Danger,
        "Kapalı. Bilgisayara giren zararlı dosyalar fark edilmez. Bir hile ya da crack kurarken kapattıysan yeniden aç.",
        VirusPage);

    private static ProtectionCheck? TamperProtection(ProtectionState state) => state.TamperProtection is null
        ? null
        : Switch(
            state.TamperProtection,
            "Kurcalama koruması",
            "Açık. Başka programlar virüs korumasını kapatamaz.",
            ProtectionLevel.Attention,
            "Kapalı. Herhangi bir program virüs korumasını sana sormadan kapatabilir.",
            VirusPage);

    private static ProtectionCheck Firewall(ProtectionState state) => Switch(
        state.Firewall,
        "Güvenlik duvarı",
        "Açık.",
        ProtectionLevel.Danger,
        "Kapalı. Aynı ağdaki başka cihazlar bu bilgisayara serbestçe bağlanmayı deneyebilir.",
        FirewallPage);

    private static ProtectionCheck AccountControl(ProtectionState state)
    {
        const string Title = "Kullanıcı Hesabı Denetimi (UAC)";
        return state switch
        {
            { AccountControl: true, AsksBeforeElevating: false } => new ProtectionCheck(
                ProtectionLevel.Attention,
                Title,
                "Açık ama sana sormuyor. Yönetici yetkisi isteyen her program bunu sessizce alıyor.")
            { SettingsPage = AccountControlProgram },
            { AccountControl: true, ElevatesSilently: true } => new ProtectionCheck(
                ProtectionLevel.Attention,
                Title,
                "Açık ama şu an çalışmıyor: açtığın her program sana sormadan yönetici yetkisi alıyor. Yeni açtıysan bilgisayarı yeniden başlat."),
            _ => Switch(
                state.AccountControl,
                Title,
                "Açık. Yönetici yetkisi isteyen programlar önce sana soruyor.",
                ProtectionLevel.Danger,
                "Kapalı. Açtığın her program sana sormadan yönetici yetkisi alıyor; zararlı bir program da alır. Açtıktan sonra bilgisayarı yeniden başlat.",
                AccountControlProgram),
        };
    }

    private static ProtectionCheck DriverSignatures(ProtectionState state) => Switch(
        state.DriverSignatures,
        "Sürücü imza denetimi",
        "Açık. Yalnızca imzalı sürücüler yüklenebiliyor.",
        ProtectionLevel.Danger,
        "Kapalı: Windows test kipinde. İmzasız sürücüler Windows'un en derinine yüklenebilir; hile sürücüleri bunu ister. "
            + "Denetimi açmak için aşağıdaki komutu çalıştır, sonra bilgisayarı yeniden başlat.",
        page: null) with
    { Command = state.DriverSignatures == false ? "bcdedit /set testsigning off" : null };

    /// <summary>Bellek bütünlüğü açıkken Windows bu listeyi düğmesi kapalı olsa da uygular (Microsoft, "driver block rules").</summary>
    private static ProtectionCheck DriverBlocklist(ProtectionState state) => Switch(
        state.DriverBlocklist || state.MemoryIntegrity == true,
        "Açığı bilinen sürücüleri engelleme",
        "Açık.",
        ProtectionLevel.Danger,
        "Kapalı. Hile yükleyicileri açığı bilinen eski sürücülerle Windows'un en derinine girer; bu liste onu durdurur.",
        CoreIsolationPage);

    private static ProtectionCheck MemoryIntegrity(ProtectionState state) => Switch(
        state.MemoryIntegrity,
        "Bellek bütünlüğü",
        "Açık.",
        ProtectionLevel.Attention,
        "Kapalı. Açıkken zararlı sürücüler Windows'un belleğini değiştiremez. Eski bilgisayarlarda oyunları biraz yavaşlatabilir. "
            + "Açtıktan sonra bilgisayarı yeniden başlat.",
        CoreIsolationPage);

    private static ProtectionCheck? SecureBoot(ProtectionState state) => state.SecureBoot is null
        ? null
        : Switch(
            state.SecureBoot,
            "Güvenli Önyükleme",
            "Açık.",
            ProtectionLevel.Attention,
            "Kapalı. Bilgisayar açılırken Windows'tan önce zararlı bir yazılım çalışabilir. Bazı oyunların hile koruması da bunu ister. "
                + "Bilgisayarın BIOS ayarlarından açılır.",
            page: null);

    private static ProtectionCheck SmartScreen(ProtectionState state) => Switch(
        state.SmartScreen,
        "Tanınmayan program uyarısı (SmartScreen)",
        "Açık.",
        ProtectionLevel.Attention,
        "Kapalı. İnternetten indirdiğin tehlikeli bir programı açarken Windows seni uyarmaz.",
        SmartScreenPage);

    private static ProtectionCheck WindowsUpdate(ProtectionState state, DateTime now)
    {
        const string Title = "Windows güncellemeleri";
        if (state.DisabledUpdateServices.Count > 0)
        {
            // Ayar sayfasında bunun düğmesi yok: hizmet kapalıyken sayfa yalnızca hata verir.
            return new ProtectionCheck(
                ProtectionLevel.Attention,
                Title,
                "Kapalı: güncellemeyi yürüten hizmet devre dışı bırakılmış. Yeni bulunan güvenlik açıkları bu bilgisayarda kapanmaz. "
                    + "Açmak için aşağıdaki komutu çalıştır, sonra bilgisayarı yeniden başlat.")
            {
                Command = string.Join(
                    Environment.NewLine,
                    state.DisabledUpdateServices.Select(service => $"sc.exe config {service} start= {UpdateServices[service]}")),
            };
        }

        return state.UpdatesPausedUntil - now > LongestPause
            ? new ProtectionCheck(
                ProtectionLevel.Attention,
                Title,
                $"Duraklatılmış. Yeniden başlayacağı tarih: {Format.Date(state.UpdatesPausedUntil!.Value)}. O zamana kadar güvenlik açıkları kapanmaz.")
            { SettingsPage = UpdatePage }
            : Switch(
                !state.UpdatesOffByPolicy,
                Title,
                "Açık.",
                ProtectionLevel.Attention,
                "Kendiliğinden güncelleme bir ilkeyle kapatılmış. Güvenlik açıklarının kapanması için güncellemeleri ayda bir elle denetle.",
                UpdatePage);
    }

    private static ProtectionCheck Exclusions(ProtectionState state)
    {
        const string Title = "Virüs taramasının atladığı yerler";
        if (state.Exclusions is not { } exclusions)
        {
            return new ProtectionCheck(ProtectionLevel.Unknown, Title, "Windows bu listeyi yalnızca yöneticiye gösteriyor.") { NeedsAdmin = true };
        }

        return exclusions.Count == 0
            ? new ProtectionCheck(ProtectionLevel.Good, Title, "Yok. Bilgisayarın her yeri taranıyor.")
            : new ProtectionCheck(
                exclusions.Any(IsTooWide) ? ProtectionLevel.Danger : ProtectionLevel.Attention,
                Title,
                $"{Format.Number(exclusions.Count)} kayıt var. Buralara giren zararlı dosyalar fark edilmez. Sen eklemediysen ya da artık gerekmiyorsa kaldır.")
            { Exclusions = [.. exclusions.OrderByDescending(IsTooWide)], SettingsPage = VirusPage };
    }

    private static ProtectionCheck Hosts(ProtectionState state)
    {
        const string Title = "Adres yönlendirmeleri (hosts dosyası)";
        if (state.Hosts.Count == 0)
        {
            return new ProtectionCheck(ProtectionLevel.Good, Title, "Yok.");
        }

        if (state.Hosts.Any(entry => entry.TouchesSecurity))
        {
            return new ProtectionCheck(
                ProtectionLevel.Danger,
                Title,
                "Windows'un ya da virüs korumasının kullandığı adresler değiştirilmiş. Güncelleme ve koruma bu yüzden çalışmayabilir.")
            { Hosts = [.. state.Hosts.OrderByDescending(entry => entry.TouchesSecurity)] };
        }

        return state.Hosts.All(entry => entry.Blocks)
            ? new ProtectionCheck(ProtectionLevel.Good, Title, $"Yalnızca engelleme var: {Format.Number(state.Hosts.Count)} satır.") { Hosts = state.Hosts }
            : new ProtectionCheck(
                ProtectionLevel.Attention,
                Title,
                "Bazı siteler başka bir adrese yönlendirilmiş. Sen eklemediysen kapat: sahte bir siteye gidiyor olabilirsin.")
            { Hosts = [.. state.Hosts.OrderBy(entry => entry.Blocks)] };
    }

    private static ProtectionCheck Proxy(ProtectionState state)
    {
        const string Title = "Vekil sunucu (proxy)";
        return state.Proxy is null
            ? new ProtectionCheck(ProtectionLevel.Good, Title, "Yok. İnternete doğrudan bağlanıyorsun.")
            : new ProtectionCheck(
                ProtectionLevel.Attention,
                Title,
                $"İnternet trafiğin şu adresten geçiyor: {state.Proxy}. Sen ayarlamadıysan kapat.")
            { SettingsPage = ProxyPage };
    }

    /// <summary>Bütün bir diski, kullanıcı klasörünü ya da her programı tarama dışı bırakan kayıt.</summary>
    internal static bool IsTooWide(DefenderExclusion exclusion)
    {
        string value = exclusion.Value.Trim();
        if (exclusion.Kind == ExclusionKind.Extension)
        {
            return ProgramExtensions.Contains(value.TrimStart('*').TrimStart('.'), StringComparer.OrdinalIgnoreCase);
        }

        if (exclusion.Kind == ExclusionKind.Process)
        {
            return false;
        }

        string path = Environment.ExpandEnvironmentVariables(value).TrimEnd('*').TrimEnd('\\');
        string[] parts = path.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length <= 1
            || (parts.Length == 2 && WideFolders.Contains(parts[1], StringComparer.OrdinalIgnoreCase))
            || (parts.Length == 3 && parts[1].Equals("Users", StringComparison.OrdinalIgnoreCase))
            || (parts.Length > 3 && parts[1].Equals("Users", StringComparison.OrdinalIgnoreCase)
                && WideUserFolders.Contains(string.Join('\\', parts.Skip(3)), StringComparer.OrdinalIgnoreCase));
    }

    private static readonly string[] WideFolders = ["Windows", "Program Files", "Program Files (x86)", "ProgramData", "Users"];

    private static readonly string[] WideUserFolders =
    [
        "AppData", @"AppData\Local", @"AppData\Roaming", @"AppData\LocalLow", @"AppData\Local\Temp",
        "Downloads", "Desktop", "Documents",
    ];

    private static ProtectionCheck Switch(bool? on, string title, string good, ProtectionLevel badLevel, string bad, string? page) => on switch
    {
        true => new ProtectionCheck(ProtectionLevel.Good, title, good) { SettingsPage = page },
        false => new ProtectionCheck(badLevel, title, bad) { SettingsPage = page },
        null => new ProtectionCheck(ProtectionLevel.Unknown, title, "Durumu okunamadı.") { SettingsPage = page },
    };
}
