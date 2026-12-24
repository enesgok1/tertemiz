using Tertemiz.Core.Platform;

namespace Tertemiz.Core.Safety;

/// <summary>Koruma kuralının verdiği karar. İzin yoksa nedeni kullanıcıya gösterilecek dilde yazılır.</summary>
public readonly record struct GuardResult(bool Allowed, string? Reason)
{
    public static GuardResult Ok { get; } = new(true, null);

    public static GuardResult No(string reason) => new(false, reason);
}

/// <summary>
/// Silme, taşıma ve geri yükleme öncesindeki son kapı. Tarayıcılarda hata olsa bile Windows'a, kişisel klasörlere,
/// şifre depolarına ve oyun koruma yazılımlarına dokunulmasını engeller.
/// </summary>
public sealed class PathGuard
{
    /// <summary>Kendisi de altındaki her şey de yasak olan yerler.</summary>
    private readonly List<string> _untouchable;

    /// <summary>Yasak yerlerin içindeki, içeriği temizlenebilen klasörler.</summary>
    private readonly List<string> _cleanableInsideUntouchable;

    /// <summary>Yasak yerlerin içindeki, kendisi silinebilen tek dosya: Windows'un çökme dökümü.</summary>
    private readonly string _memoryDump;

    /// <summary>Kendisi (ve onu içeren üst klasörler) silinemez; altındakiler silinebilir.</summary>
    private readonly List<string> _keep;

    /// <summary>İçeriği topluca süpürülemeyen kişisel ve ana klasörler.</summary>
    private readonly List<string> _neverSweep;

    /// <summary>Windows'un, programların ve kullanıcıların alanları. Başka bir yerden bağlantıyla buraya çıkan yola dokunulmaz.</summary>
    private readonly List<string> _areas;

    public PathGuard(KnownPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);

        string windows = paths.Windows;
        string users = Path.GetDirectoryName(paths.UserProfile)!;
        string roamingMicrosoft = Path.Combine(paths.RoamingAppData, "Microsoft");
        string localMicrosoft = Path.Combine(paths.LocalAppData, "Microsoft");
        _memoryDump = Path.Combine(windows, "MEMORY.DMP");
        _areas = [windows, paths.ProgramFiles, paths.ProgramFilesX86, paths.ProgramData, users];

        _untouchable =
        [
            windows,
            Path.Combine(paths.ProgramFiles, "WindowsApps"),
            Path.Combine(paths.ProgramFiles, "Windows Defender"),
            Path.Combine(paths.ProgramFiles, "Windows Defender Advanced Threat Protection"),
            Path.Combine(paths.ProgramFiles, "Common Files", "Microsoft Shared"),
            Path.Combine(paths.ProgramData, "Microsoft"),
            // Kurulu programların onarım ve kaldırma dosyaları: silinirse program kaldırılamaz hale gelir.
            Path.Combine(paths.ProgramData, "Package Cache"),
            Path.Combine(paths.LocalAppData, "Package Cache"),
            Path.Combine(paths.LocalAppData, "Packages"),
            // Windows'un şifre, sertifika ve kimlik depoları.
            Path.Combine(roamingMicrosoft, "Credentials"),
            Path.Combine(roamingMicrosoft, "Crypto"),
            Path.Combine(roamingMicrosoft, "Protect"),
            Path.Combine(roamingMicrosoft, "SystemCertificates"),
            Path.Combine(roamingMicrosoft, "Vault"),
            Path.Combine(localMicrosoft, "Credentials"),
            Path.Combine(localMicrosoft, "Vault"),
            Path.Combine(paths.UserProfile, ".ssh"),
            Path.Combine(paths.UserProfile, ".gnupg"),
            // Oyun koruma yazılımları: bozulursa oyun açılmaz, üstelik bu uygulama ceza atlatma aracı değildir.
            Path.Combine(paths.ProgramFiles, "Riot Vanguard"),
            Path.Combine(paths.ProgramFiles, "FACEIT AC"),
            Path.Combine(paths.ProgramFilesX86, "EasyAntiCheat"),
            Path.Combine(paths.ProgramFilesX86, "EasyAntiCheat_EOS"),
            Path.Combine(paths.ProgramFilesX86, "Common Files", "BattlEye"),
            Path.Combine(paths.RoamingAppData, "EasyAntiCheat"),
            Path.Combine(paths.LocalAppData, "BattlEye"),
            // FiveM'in oyuncu kimliği: silmek ceza atlatmanın bilinen adımı.
            Path.Combine(paths.LocalAppData, "DigitalEntitlements"),
            Path.Combine(paths.RoamingAppData, "CitizenFX"),
            // Tertemiz'in kendi verisi: karantina yalnızca kendi ekranından boşaltılır.
            paths.AppHome,
            paths.ElevatedAppHome,
        ];

        foreach (string drive in paths.FixedDrives)
        {
            foreach (string name in (string[])
                ["System Volume Information", "$Recycle.Bin", "Recovery", "Boot", "EFI", "Config.Msi", "bootmgr", "BOOTNXT", "pagefile.sys", "hiberfil.sys", "swapfile.sys"])
            {
                _untouchable.Add(Path.Combine(drive, name));
            }
        }

        _cleanableInsideUntouchable =
        [
            Path.Combine(windows, "Temp"),
            Path.Combine(windows, "SoftwareDistribution", "Download"),
            Path.Combine(windows, "Logs"),
            Path.Combine(windows, "Minidump"),
            Path.Combine(windows, "LiveKernelReports"),
            Path.Combine(paths.ProgramData, "Microsoft", "Windows", "WER"),
            // Ortak Başlat menüsündeki bozuk kısayollar.
            paths.CommonStartMenu,
        ];

        _neverSweep =
        [
            .. paths.FixedDrives,
            paths.SystemDrive,
            users,
            paths.UserProfile,
            Path.Combine(paths.UserProfile, "AppData"),
            paths.LocalAppData,
            paths.LocalAppDataLow,
            paths.RoamingAppData,
            paths.ProgramData,
            paths.ProgramFiles,
            paths.ProgramFilesX86,
            Path.Combine(paths.ProgramFiles, "Common Files"),
            Path.Combine(paths.ProgramFilesX86, "Common Files"),
            Path.Combine(paths.LocalAppData, "Programs"),
            roamingMicrosoft,
            localMicrosoft,
            paths.Desktop,
            paths.PublicDesktop,
            paths.Documents,
            paths.Downloads,
            paths.Pictures,
            paths.Videos,
            paths.Music,
            paths.SavedGames,
            paths.StartMenu,
            paths.CommonStartMenu,
            Path.Combine(paths.StartMenu, "Programs"),
            Path.Combine(paths.CommonStartMenu, "Programs"),
            paths.Startup,
            paths.CommonStartup,
        ];

        if (paths.OneDrive is { } oneDrive)
        {
            _neverSweep.Add(oneDrive);
        }

        _keep = [.. _neverSweep, .. _cleanableInsideUntouchable, paths.Temp, .. _untouchable];
    }

    /// <summary>Tek bir programa ait olamayacak klasör: Program Files, masaüstü, disk kökü gibi ortak yerler ve onları içerenler.</summary>
    internal bool IsShared(string folder) => _neverSweep.Exists(known => IsSameOrInside(known, folder));

    /// <summary>Dosyanın ya da klasörün kendisi silinebilir ya da karantinaya taşınabilir mi?</summary>
    /// <param name="path">Silinecek dosya ya da klasör.</param>
    /// <param name="scopeRoot">Bulguyu üreten taramanın çalıştığı klasör. Silinen her şey bunun içinde olmalı.</param>
    public GuardResult CanRemove(string path, string scopeRoot)
    {
        if (Normalize(path) is not { } target || Normalize(scopeRoot) is not { } scope)
        {
            return GuardResult.No("Yol geçersiz ya da ağ üzerinde.");
        }

        if (!IsSameOrInside(target, scope))
        {
            return GuardResult.No("Dosya, taranan klasörün dışında.");
        }

        if (_keep.Exists(keep => IsSameOrInside(keep, target)))
        {
            return GuardResult.No("Bu klasör Windows ya da kişisel dosyaların için gerekli.");
        }

        return CheckUntouchable(target);
    }

    /// <summary>Klasörün kendisi kalmak şartıyla içeriği temizlenebilir mi?</summary>
    public GuardResult CanSweep(string folder)
    {
        if (Normalize(folder) is not { } target)
        {
            return GuardResult.No("Yol geçersiz ya da ağ üzerinde.");
        }

        if (target.Equals(Path.GetPathRoot(target), StringComparison.Ordinal) || _neverSweep.Exists(keep => IsSameOrInside(keep, target)))
        {
            return GuardResult.No("Bu klasörün içeriği topluca silinemez.");
        }

        return CheckUntouchable(target);
    }

    /// <summary>
    /// <see cref="CanRemove"/> izin verdikten sonra, açılan dosyanın gerçek yeri için son karar: yol üzerindeki bir klasör
    /// bağlantı olabilir ve başka bir yeri gösterebilir.
    /// </summary>
    internal GuardResult CanRemoveReal(string path, string finalPath, string finalRoot) =>
        IsRedirected(path, finalPath) ? Redirected : CanRemove(finalPath, finalRoot);

    /// <summary><see cref="CanSweep"/> izin verdikten sonra, klasörün gerçek yeri için son karar.</summary>
    internal GuardResult CanSweepReal(string folder, string finalFolder) =>
        IsRedirected(folder, finalFolder) ? Redirected : CanSweep(finalFolder);

    private static GuardResult Redirected { get; } = GuardResult.No("Klasör başka bir yere bağlanmış, güvenlik için dokunulmadı.");

    /// <summary>
    /// Yol, üzerindeki bir bağlantı yüzünden başka bir yere mi çıkıyor? Yer açmak için başka diske taşınmış klasör kabul edilir.
    /// Aynı diskte başka bir yere ya da Windows, program ve kullanıcı klasörlerine çıkan yol kabul edilmez: herhangi bir program
    /// önbelleğinin yerine böyle bir bağlantı koyup yönetici olarak açılmış Tertemiz'e kurulu bir programı sildirebilirdi.
    /// </summary>
    private bool IsRedirected(string path, string finalPath)
    {
        string? expected = Normalize(path);
        return !finalPath.Equals(expected, StringComparison.OrdinalIgnoreCase)
            && (string.Equals(Path.GetPathRoot(finalPath), Path.GetPathRoot(expected), StringComparison.OrdinalIgnoreCase)
                || _areas.Exists(area => IsSameOrInside(finalPath, area)));
    }

    /// <summary>Karantinadaki bir dosya bu konuma geri konabilir mi?</summary>
    public GuardResult CanRestore(string path)
    {
        if (Normalize(path) is not { } target)
        {
            return GuardResult.No("Yol geçersiz ya da ağ üzerinde.");
        }

        return CheckUntouchable(target);
    }

    private GuardResult CheckUntouchable(string target)
    {
        string? blocker = _untouchable.Find(root => IsSameOrInside(target, root));
        if (blocker is null)
        {
            return GuardResult.Ok;
        }

        bool exception = target.Equals(_memoryDump, StringComparison.OrdinalIgnoreCase)
            || _cleanableInsideUntouchable.Exists(allowed => IsSameOrInside(allowed, blocker) && IsSameOrInside(target, allowed));

        return exception ? GuardResult.Ok : GuardResult.No("Bu konum korunuyor.");
    }

    /// <summary>Yolu karşılaştırılabilir hale getirir. Göreli, ağ ve aygıt yolları kabul edilmez.</summary>
    internal static string? Normalize(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)
            || path.Contains('*', StringComparison.Ordinal)
            || path.Contains('?', StringComparison.Ordinal)
            || path.StartsWith(@"\\", StringComparison.Ordinal)
            || !Path.IsPathFullyQualified(path))
        {
            return null;
        }

        try
        {
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }

    /// <summary><paramref name="path"/>, <paramref name="root"/> ile aynı mı ya da onun altında mı?</summary>
    internal static bool IsSameOrInside(string path, string root)
    {
        ReadOnlySpan<char> trimmedRoot = Path.TrimEndingDirectorySeparator(root.AsSpan());
        if (!path.AsSpan().StartsWith(trimmedRoot, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return path.Length == trimmedRoot.Length
            || path[trimmedRoot.Length] == '\\'
            || trimmedRoot[^1] == '\\';
    }
}
