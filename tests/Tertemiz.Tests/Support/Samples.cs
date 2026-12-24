using Tertemiz.Core.Cleaning;
using Tertemiz.Core.Files;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;
using Tertemiz.Core.Scanning;
using Tertemiz.Core.Security;
using Tertemiz.Core.Startup;

namespace Tertemiz.Tests.Support;

/// <summary>Ekran testlerinin örnek verisi; gerçek bir bilgisayarda çıkabilecek türden, uzunlu kısalı metinlerle.</summary>
internal static class Samples
{
    private const string Home = @"C:\Users\deneme";
    private const long Mega = 1L << 20;
    private const long Giga = 1L << 30;

    public static Finding Cheat { get; } = new()
    {
        Key = "hile:orbit",
        Category = FindingCategory.Cheats,
        Title = "OrbitMenu",
        Reason = "Adı bilinen bir hile menüsüyle aynı. İçinde menü ayarları ve şifreli bir giriş dosyası var.",
        Location = Home + @"\AppData\Local\OrbitMenu",
        LastActivity = DateTime.UtcNow.AddDays(-40),
        Risk = RiskLevel.Review,
        Label = "Kesin",
        Recommended = true,
        Targets = [Quarantined(Home + @"\AppData\Local\OrbitMenu", 8 * 1024)],
    };

    public static Finding Suspicious { get; } = new()
    {
        Key = "hile:rastgele",
        Category = FindingCategory.Cheats,
        Title = "Rastgele adlı klasör (ab3974ed…)",
        Reason = "Hile yükleyicileri kendini gizlemek için böyle rastgele adlı klasörler açar. Bilinen bir programa ait değil.",
        Location = Home + @"\AppData\Local\ab3974edfd9b1116485ba884340b96f5",
        LastActivity = DateTime.UtcNow.AddDays(-32),
        Risk = RiskLevel.Caution,
        Label = "Şüpheli",
        Warning = "İçinde ne olduğundan emin değilsen önce Microsoft Defender ile tara.",
        Targets = [Quarantined(Home + @"\AppData\Local\ab3974edfd9b1116485ba884340b96f5", 95 * Mega)],
    };

    public static Finding Leftover { get; } = new()
    {
        Key = "kalinti:eski",
        Category = FindingCategory.Leftovers,
        Title = "EskiProgram",
        Reason = "Bu ada uyan kurulu bir program bulunamadı. Son değişiklik: 12 Mart 2026.",
        Location = Home + @"\AppData\Roaming\EskiProgram",
        LastActivity = DateTime.UtcNow.AddDays(-287),
        Risk = RiskLevel.Review,
        Recommended = true,
        Targets = [Quarantined(Home + @"\AppData\Roaming\EskiProgram", 640 * Mega)],
    };

    public static Finding Broken { get; } = new()
    {
        Key = "bozuk:hizmet",
        Category = FindingCategory.BrokenEntries,
        Title = "EskiProgram Güncelleyici",
        Reason = "Dosyası silinmiş bir hizmet kaydı.",
        Location = @"Kayıt defteri: HKLM\SYSTEM\CurrentControlSet\Services\EskiProgramUpdater",
        Risk = RiskLevel.Safe,
        Label = "Hizmet kaydı",
        Recommended = true,
        RequiresAdmin = true,
        Targets = [new ServiceTarget("EskiProgramUpdater")],
    };

    public static Finding Temp { get; } = new()
    {
        Key = "cop:gecici",
        Category = FindingCategory.SystemJunk,
        Title = "Geçici dosyalar",
        Reason = "Programların işi bitince arkasında bıraktığı dosyalar. Son 24 saatte oluşanlara ve açık olanlara dokunulmaz.",
        Location = Home + @"\AppData\Local\Temp",
        Risk = RiskLevel.Safe,
        Recommended = true,
        Targets = [Swept(Home + @"\AppData\Local\Temp", 3 * Giga, 12_480)],
    };

    public static Finding Chrome { get; } = new()
    {
        Key = "cop:chrome",
        Category = FindingCategory.BrowserCache,
        Title = "Google Chrome önbelleği",
        Reason = "Sitelerin yeniden indirilebilen resim ve kod kopyaları. Şifrelerin, geçmişin ve açık oturumların yerinde kalır.",
        Location = Home + @"\AppData\Local\Google\Chrome\User Data",
        Risk = RiskLevel.Safe,
        Recommended = true,
        Targets =
        [
            Swept(Home + @"\AppData\Local\Google\Chrome\User Data\Default\Cache", 661 * Mega, 8_210) with { BlockingProcesses = ["chrome"] },
        ],
    };

    public static Finding Packages { get; } = new()
    {
        Key = "cop:npm",
        Category = FindingCategory.DeveloperCache,
        Title = "npm paket önbelleği",
        Reason = "İndirilmiş paket kopyaları. Silinirse bir sonraki kurulumda internetten yeniden iner.",
        Location = Home + @"\AppData\Local\npm-cache",
        Risk = RiskLevel.Safe,
        Targets = [Swept(Home + @"\AppData\Local\npm-cache", 9 * Giga, 102_331)],
    };

    /// <summary>Her başlıktan en az bir öneri.</summary>
    public static ScanResult Scan { get; } =
        new([Cheat, Suspicious, Leftover, Broken, Temp, Chrome, Packages], [], TimeSpan.FromSeconds(9), DateTime.Now);

    public static IReadOnlyList<LargeFile> LargeFiles { get; } =
    [
        Large(@"D:\Projelerim\Deneme\Source Metin2 Kraizy.tar", 10_900 * Mega, 190, FileKind.Archive),
        Large(@"D:\SteamLibrary\steamapps\common\Uzun Adlı Bir Oyun\Content\Paks\pakchunk0-WindowsClient.pak", 8 * Giga, 12, FileKind.Other,
            "Steam oyununa ait. Yer açmak istersen oyunu Steam'den kaldır."),
        Large(Home + @"\Videos\2026-03-02 21-14-08.mkv", 4 * Giga, 297, FileKind.Video),
        Large(Home + @"\Downloads\Win11_24H2_Turkish_x64.iso", 5_600 * Mega, 88, FileKind.DiskImage),
        Large(Home + @"\Downloads\kurulum.exe", 700 * Mega, 3, FileKind.Installer),
    ];

    public static IReadOnlyList<DuplicateGroup> Duplicates { get; } =
    [
        new(
        [
            Copy(@"D:\Videolarım\tatil.mp4", 2 * Giga, 210),
            Copy(Home + @"\Desktop\tatil (1).mp4", 2 * Giga, 180),
            Copy(Home + @"\Downloads\tatil.mp4", 2 * Giga, 180),
        ]),
        new(
        [
            Copy(@"D:\Projelerim\Site\public\arka-plan.png", 14 * Mega, 20, inProject: true),
            Copy(Home + @"\Pictures\arka-plan.png", 14 * Mega, 25),
        ]),
    ];

    public static IReadOnlyList<StartupInfo> Startup { get; } =
    [
        new(Entry("Discord", @"C:\Users\deneme\AppData\Local\Discord\Update.exe"), "Discord", StartupAdvice.CanDisable,
            "Mesajlaşma programı. Açınca zaten çalışır; Windows ile başlaması şart değil.") { Publisher = "Discord Inc." },
        new(Entry("OneDrive", Home + @"\AppData\Local\Microsoft\OneDrive\OneDrive.exe"), "Microsoft OneDrive", StartupAdvice.YourCall,
            "Dosyalarını buluta eşitler. Kapatırsan eşitleme durur.") { Publisher = "Microsoft Corporation" },
        new(Entry("SecurityHealth", @"C:\Windows\System32\SecurityHealthSystray.exe", requiresAdmin: true), "Windows Güvenliği", StartupAdvice.Keep,
            "Virüs korumasının bildirim simgesi.") { Publisher = "Microsoft Corporation" },
        new(Entry("Eski", @"C:\Program Files\Eski\eski.exe", enabled: false), "Eski", StartupAdvice.CanDisable,
            "Dosyası artık yok. Kapatılması hiçbir şeyi bozmaz.") { IsMissing = true },
    ];

    public static IReadOnlyList<ProgramUsage> Programs { get; } =
    [
        new("Visual Studio Code", @"C:\Program Files\Microsoft VS Code\Code.exe", 614 * Mega, 0.02, false),
        new("Google Chrome", @"C:\Program Files\Google\Chrome\Application\chrome.exe", 291 * Mega, 0.01, false),
        new("Microsoft Defender", @"C:\ProgramData\Microsoft\Windows Defender\MsMpEng.exe", 289 * Mega, 0, true),
        new("Discord", @"C:\Users\deneme\AppData\Local\Discord\Update.exe", 264 * Mega, 0.004, false),
    ];

    /// <summary>Her düzeyden denetim: kapatılmış kullanıcı denetimi, tarama dışı klasör, engellenmiş site, duraklatılmış güncelleme.</summary>
    public static IReadOnlyList<ProtectionCheck> Protection { get; } =
    [
        new(ProtectionLevel.Danger, "Kullanıcı Hesabı Denetimi kapalı", "Programlar sana sormadan yönetici yetkisi alabilir.")
        {
            SettingsPage = "UserAccountControlSettings.exe",
        },
        new(ProtectionLevel.Danger, "Virüs taraması dışında bırakılan yerler var", "Defender buralara bakmaz. Kendin eklemediysen kaldır.")
        {
            Exclusions =
            [
                new(ExclusionKind.Path, Home + @"\Downloads\Loader"),
                new(ExclusionKind.Extension, ".dll"),
                new(ExclusionKind.Process, "loader.exe", FromPolicy: true),
            ],
        },
        new(ProtectionLevel.Attention, "Bazı güvenlik siteleri engellenmiş", "hosts dosyasındaki bu satırlar siteleri açılmaz hale getiriyor.")
        {
            Hosts = [new HostsEntry(24, "0.0.0.0 www.virustotal.com", "0.0.0.0", ["www.virustotal.com"])],
        },
        new(ProtectionLevel.Attention, "Bellek bütünlüğü kapalı", "Zararlı sürücülerin Windows çekirdeğine girmesini zorlaştırır.")
        {
            SettingsPage = "windowsdefender://coreisolation",
            Command = "bcdedit /set testsigning off",
        },
        new(ProtectionLevel.Unknown, "Güvenli önyükleme okunamadı", "Bilgisayarın BIOS ayarlarından bakabilirsin."),
        new(ProtectionLevel.Good, "Virüs koruması açık", "Microsoft Defender çalışıyor."),
        new(ProtectionLevel.Good, "Güvenlik duvarı açık", "Bütün ağlarda çalışıyor."),
    ];

    public static QuarantineEntry Quarantined(string title, FindingCategory category, int daysAgo, bool requiresAdmin = false) => new(
        Home + @"\AppData\Local\Tertemiz\Karantina\" + title,
        new QuarantineRecord(
            title, category, DateTime.UtcNow.AddDays(-daysAgo), [new StoredFile(Home + @"\AppData\Local\" + title, "0", true, 95 * Mega)]),
        requiresAdmin);

    public static CleanupHistory History { get; } = new(
        31 * Giga,
        4,
        [
            new PastCleanup(DateTime.Now.AddHours(-3),
            [
                new CleanedItem("Geçici dosyalar", FindingCategory.SystemJunk, RemovalMethod.Permanent, 3 * Giga),
                new CleanedItem("OrbitMenu", FindingCategory.Cheats, RemovalMethod.Quarantine, 8 * 1024),
            ]),
            new PastCleanup(DateTime.Now.AddDays(-9),
            [
                new CleanedItem("Win11_24H2_Turkish_x64.iso", FindingCategory.LargeFiles, RemovalMethod.RecycleBin, 5 * Giga),
            ]),
        ]);

    private static PathsTarget Quarantined(string path, long bytes) =>
        new([new ScopedPath(path, Path.GetDirectoryName(path)!, bytes)], RemovalMethod.Quarantine);

    private static SweepTarget Swept(string folder, long bytes, int files) => new([new MeasuredSweep(new FolderSweep(folder), bytes, files)]);

    private static LargeFile Large(string path, long bytes, int ageDays, FileKind kind, string? keepReason = null) =>
        new(new FileStamp(path, bytes, DateTime.UtcNow.AddDays(-ageDays)), DateTime.Now.AddDays(-ageDays), kind, keepReason);

    private static DuplicateFile Copy(string path, long bytes, int ageDays, bool inProject = false) =>
        new(new FileStamp(path, bytes, DateTime.UtcNow.AddDays(-ageDays)), DateTime.Now.AddDays(-ageDays), inProject);

    private static StartupEntry Entry(string name, string path, bool enabled = true, bool requiresAdmin = false) => new()
    {
        Id = name,
        Name = name,
        Source = StartupSource.Registry,
        Command = $"\"{path}\"",
        ExecutablePath = path,
        Enabled = enabled,
        RequiresAdmin = requiresAdmin,
    };
}
