using System.Globalization;
using System.Security.Principal;
using Microsoft.Win32;
using Tertemiz.Core.Platform;

namespace Tertemiz.Core.Security;

/// <summary>Bilgisayarın güvenlik ayarlarının ham hali. Okunamayan ayar null kalır.</summary>
public sealed record ProtectionState
{
    /// <summary>Hangi program olursa olsun (Defender ya da başka bir virüs koruması) koruma çalışıyor mu?</summary>
    public bool? Antivirus { get; init; }

    public bool? Firewall { get; init; }

    /// <summary>Defender'ın ayarlarını başka programların kapatmasını engelleyen koruma. Defender kullanılmıyorsa null.</summary>
    public bool? TamperProtection { get; init; }

    /// <summary>Kullanıcı Hesabı Denetimi (UAC) açık mı?</summary>
    public bool? AccountControl { get; init; }

    /// <summary>Yönetici yetkisi isteyen program açılırken Windows soruyor mu?</summary>
    public bool AsksBeforeElevating { get; init; } = true;

    /// <summary>
    /// Yönetici yetkisi UAC'den hiç geçmeden mi geliyor? Ayar açılsa da bilgisayar yeniden başlayana kadar böyledir;
    /// Windows'un kendi Administrator hesabında hep böyledir.
    /// </summary>
    public bool ElevatesSilently { get; init; }

    public bool? MemoryIntegrity { get; init; }

    /// <summary>Windows yalnızca imzalı sürücüleri mi yüklüyor? Test kipinde yanlış olur.</summary>
    public bool? DriverSignatures { get; init; }

    public bool DriverBlocklist { get; init; } = true;

    /// <summary>Bilgisayar Güvenli Önyükleme'yi desteklemiyorsa null.</summary>
    public bool? SecureBoot { get; init; }

    public bool SmartScreen { get; init; } = true;

    /// <summary>Güncellemeyi yürüten hizmetlerden devre dışı bırakılmış olanlar.</summary>
    public IReadOnlyList<string> DisabledUpdateServices { get; init; } = [];

    /// <summary>Kendiliğinden güncelleme bir ilkeyle kapatılmış mı?</summary>
    public bool UpdatesOffByPolicy { get; init; }

    /// <summary>Güncellemeler duraklatıldıysa ne zamana kadar (yerel saat).</summary>
    public DateTime? UpdatesPausedUntil { get; init; }

    /// <summary>Açık vekil sunucunun adresi; kapalıysa null.</summary>
    public string? Proxy { get; init; }

    /// <summary>Virüs taramasının atladığı yerler. Yönetici yetkisi yoksa null.</summary>
    public IReadOnlyList<DefenderExclusion>? Exclusions { get; init; } = [];

    public IReadOnlyList<HostsEntry> Hosts { get; init; } = [];

    /// <summary>Ayarları bilgisayardan okur, hiçbir şeyi değiştirmez.</summary>
    public static ProtectionState Read(HostsFile hosts)
    {
        ArgumentNullException.ThrowIfNull(hosts);
        const string Policies = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System";
        const string Defender = @"SOFTWARE\Microsoft\Windows Defender";
        const string UpdatePolicies = @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU";
        const string Services = @"SYSTEM\CurrentControlSet\Services";
        const int ServiceDisabled = 4;
        const int TamperProtectionOn = 5;

        uint? integrity = ReadCodeIntegrity();
        return new ProtectionState
        {
            Antivirus = ReadProvider(Win32.WSC_SECURITY_PROVIDER_ANTIVIRUS),
            Firewall = ReadProvider(Win32.WSC_SECURITY_PROVIDER_FIREWALL),
            TamperProtection = RunningProcesses.Capture().IsRunning("MsMpEng") && Number($@"{Defender}\Features", "TamperProtection") is { } tamper
                ? (tamper & TamperProtectionOn) == TamperProtectionOn
                : null,
            AccountControl = Number(Policies, "EnableLUA") is { } accountControl ? accountControl != 0 : null,
            AsksBeforeElevating = Number(Policies, "ConsentPromptBehaviorAdmin") != 0,
            ElevatesSilently = KnownPaths.IsElevated && HasUndividedRights(),
            MemoryIntegrity = Has(integrity, Win32.CODEINTEGRITY_OPTION_HVCI_KMCI_ENABLED),
            DriverSignatures = Has(integrity, Win32.CODEINTEGRITY_OPTION_ENABLED) is { } enforced
                ? enforced && Has(integrity, Win32.CODEINTEGRITY_OPTION_TESTSIGN) == false
                : null,
            DriverBlocklist = Number(@"SYSTEM\CurrentControlSet\Control\CI\Config", "VulnerableDriverBlocklistEnable") != 0,
            SecureBoot = Number(@"SYSTEM\CurrentControlSet\Control\SecureBoot\State", "UEFISecureBootEnabled") is { } secureBoot ? secureBoot != 0 : null,
            SmartScreen = Number(@"SOFTWARE\Policies\Microsoft\Windows\System", "EnableSmartScreen") != 0
                && !"Off".Equals(Text(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer", "SmartScreenEnabled"), StringComparison.OrdinalIgnoreCase),
            DisabledUpdateServices =
                [.. ProtectionReport.UpdateServices.Keys.Where(service => Number($@"{Services}\{service}", "Start") == ServiceDisabled)],
            UpdatesOffByPolicy = Number(UpdatePolicies, "NoAutoUpdate") is not (null or 0),
            UpdatesPausedUntil = ReadPause(),
            Proxy = ReadProxy(),
            Exclusions = DefenderExclusions.Read(),
            Hosts = hosts.Read(),
        };
    }

    private static bool? Has(uint? options, uint flag) => options is { } known ? (known & flag) != 0 : null;

    private static int? Number(string keyPath, string valueName) => RegistryText.Number(RegistryHive.LocalMachine, keyPath, valueName);

    private static string? Text(string keyPath, string valueName) => RegistryText.Text(RegistryHive.LocalMachine, keyPath, valueName);

    /// <summary>UAC çalışırken Windows, yönetici hesabının yetkisini kısıtlı ve tam olarak ikiye böler. Bölünmemişse kimseye sorulmamıştır.</summary>
    private static unsafe bool HasUndividedRights()
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        int type;
        return Win32.GetTokenInformation(identity.AccessToken, Win32.TokenElevationType, &type, sizeof(int), out _)
            && type == Win32.TokenElevationTypeDefault;
    }

    /// <summary>Güvenlik Merkezi'ne sorar; başka bir virüs koruması kuruluysa onun durumunu söyler.</summary>
    private static bool? ReadProvider(uint provider)
    {
        const int Good = 0;
        const int NotMonitored = 1;
        return Win32.WscGetSecurityProviderHealth(provider, out int health) == Win32.ERROR_SUCCESS && health != NotMonitored
            ? health == Good
            : null;
    }

    private static unsafe uint? ReadCodeIntegrity()
    {
        var info = new Win32.SYSTEM_CODEINTEGRITY_INFORMATION { Length = (uint)sizeof(Win32.SYSTEM_CODEINTEGRITY_INFORMATION) };
        return Win32.NtQuerySystemInformation(Win32.SystemCodeIntegrityInformation, &info, info.Length, out _) == 0
            ? info.CodeIntegrityOptions
            : null;
    }

    private static DateTime? ReadPause() =>
        DateTime.TryParse(
            Text(@"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "PauseUpdatesExpiryTime"),
            CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
            out DateTime until) && until > DateTime.UtcNow
            ? until.ToLocalTime()
            : null;

    private static string? ReadProxy()
    {
        const string InternetSettings = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
        return RegistryText.Text(RegistryHive.CurrentUser, InternetSettings, "AutoConfigURL")
            ?? (RegistryText.Number(RegistryHive.CurrentUser, InternetSettings, "ProxyEnable") is null or 0
                ? null
                : RegistryText.Text(RegistryHive.CurrentUser, InternetSettings, "ProxyServer"));
    }
}
