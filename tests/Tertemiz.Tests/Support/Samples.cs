using Tertemiz.Core.Cleaning;
using Tertemiz.Core.Files;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Programs;
using Tertemiz.Core.Safety;
using Tertemiz.Core.Scanning;
using Tertemiz.Core.Security;
using Tertemiz.Core.Space;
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
        About = "Bilinen bir oyun hilesi.",
        Reason = "Oyun hesabının kapanmasına yol açabilir. Bu programlar sık sık şifre çalan yazılım da taşır.",
        Effect = "Bu araç artık çalışmaz. Oyunların yerinde kalır.",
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
        About = "Bir klasör. Tam olarak ne yaptığı bilinmiyor.",
        Reason = "Adı rastgele harf ve rakamdan oluşuyor, içinde giriş bilgisi dosyası var. Hile yükleyicileri böyle klasör açar ama başka bir programın da olabilir.",
        Effect = "Hileye aitse o hile çalışmaz olur. Kullandığın bir programa aitse o program açılmayabilir.",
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
        About = "Bir programın ayarlarını ve kendi dosyalarını koyduğu klasör. İçinde 312 dosya bulundu. Aralarında şunlar var: ayar dosyası, eski işlem kaydı.",
        Reason = "Bu ada uyan kurulu bir program bulunamadı. Son değişiklik: 12 Mart 2026.",
        Effect = "Programı yeniden kurarsan ayarlarını baştan yapman gerekebilir.",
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
        About = "Arka planda kendiliğinden çalışan bir programın kaydı.",
        Reason = "Bu programın dosyası artık yok, Windows'ta yalnızca kaydı kalmış.",
        Effect = "Windows olmayan dosyayı aramayı bırakır. Hiçbir program silinmez.",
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
        About = "Programların çalışırken kısa süreliğine açtığı dosyalar.",
        Reason = "İşi biten programlar bunları silmeyi unutur, zamanla birikir. Son 24 saatte oluşanlara ve kullanımda olanlara dokunulmaz.",
        Effect = "Programların, ayarların ve belgelerin yerinde kalır.",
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
        About = "Girdiğin sitelerin daha hızlı açılması için saklanan resim ve sayfa kopyaları.",
        Reason = "Bir daha girmeyeceğin sitelerinki de durur. Gerekenler internetten yeniden iner.",
        Effect = "Şifrelerin, geçmişin, yer imlerin ve açık oturumların yerinde kalır. Siteler ilk girişte biraz yavaş açılabilir.",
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
        About = "JavaScript ile program yazanların kullandığı npm aracının indirdiği hazır kod parçaları.",
        Reason = "Bitmiş ya da bırakılmış projelerinki de birikir. Program yazmıyorsan işine yaramaz.",
        Effect = "Yazdığın kodlar yerinde kalır. Gerekenler yeniden iner ya da hazırlanır, bu biraz sürebilir.",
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
        Large(Home + @"\Downloads\Win11_24H2_Turkish_x64.iso", 5_600 * Mega, 88, FileKind.DiskImage),
        Large(Home + @"\Videos\2026-03-02 21-14-08.mkv", 4 * Giga, 297, FileKind.Video),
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
            Copy(Home + @"\Pictures\arka-plan.png", 14 * Mega, 25),
            Copy(@"D:\Projelerim\Site\public\arka-plan.png", 14 * Mega, 20, inProject: true),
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

    /// <summary>Hile kurarken korumaları kapatılmış bir bilgisayar.</summary>
    /// <summary>Üç program, iki oyun, iki yardımcı parça. Toplam (yardımcı parçasız) 88 GB.</summary>
    public static SpaceOverview Space { get; } = new(
        [
            new(new DriveUsage("C:", "", 1000 * Giga, 412 * Giga), new UsageChange(30, 38 * Giga)),
            new(new DriveUsage("D:", "DEPO", 932 * Giga, 41 * Giga), null),
        ],
        [
            new("Samsung SSD 980 PRO 1TB", ["C:"], DiskCondition.Good),
            new("ST1000DM010", ["D:"], DiskCondition.Failing),
        ],
        new WindowsSpace(23 * Giga, new Hibernation(true, 6 * Giga), null));

    public static ComparedMap Map { get; } = new(
        new SpaceMap(
            new DriveUsage("C:", "", 1000 * Giga, 412 * Giga),
            new SpaceFolder("C:", 560 * Giga, 812_400,
            [
                new SpaceFolder("Oyunlar", 310 * Giga, 90_000,
                [
                    new SpaceFolder("Çok Uzun Adlı Bir Oyunun Türkçe Yamalı Özel Sürümü", 200 * Giga, 40_000, [], 12),
                    new SpaceFile("kayıt.pak", 100 * Giga),
                ], 3),
                new SpaceFolder("Users", 180 * Giga, 500_000,
                    [new SpaceFolder("deneme", 179 * Giga, 499_000, [new SpaceFile("tatil.mp4", 60 * Giga)], 240)], 2),
                new SpaceFolder("Windows", 41 * Giga, 200_000, [], 90),
                new SpaceFile("pagefile.sys", 16 * Giga),
            ], 31),
            214,
            new DateTime(2026, 12, 28, 14, 0, 0)),
        new PastMap(new DateTime(2026, 11, 20), 1000 * Giga, new Dictionary<string, long>
        {
            [""] = 500 * Giga,
            ["Oyunlar"] = 270 * Giga,
            [@"Oyunlar\Çok Uzun Adlı Bir Oyunun Türkçe Yamalı Özel Sürümü"] = 160 * Giga,
            ["Users"] = 180 * Giga,
            [@"Users\deneme"] = 179 * Giga,
            ["Windows"] = 41 * Giga,
        }));

    public static AppList Apps { get; } = new(
        [
            App("Discord", AppKind.Program, 1 * Giga, 2, "Discord Inc."),
            App("Çizim Atölyesi: Profesyonel Görüntü ve Ses Düzenleyici 2024 Deneme Sürümü", AppKind.Program, 6 * Giga, 214, "Örnek Yazılım ve Bilişim"),
            App("Riot Vanguard", AppKind.Program, null, null, "Riot Games, Inc."),
            App("Işık Yolu", AppKind.Game, 63 * Giga, 126) with { Uninstall = new UninstallStart(UninstallRoute.Steam, "steam://uninstall/570") },
            App("Fırtına Adası", AppKind.Game, 18 * Giga, null, "Örnek Oyun") with
            {
                Uninstall = new UninstallStart(UninstallRoute.Epic, "com.epicgames.launcher://store/library"),
            },
            App("Microsoft Visual C++ 2015-2022 Redistributable (x64)", AppKind.Component, 24 * Mega, null, "Microsoft Corporation") with
            {
                Folder = null,
                IsSizeEstimated = true,
            },
            App("PhysX", AppKind.Component, 150 * Mega, null, "NVIDIA Corporation"),
        ],
        KnowsRuns: true);

    public static ProtectionState Weakened { get; } = new()
    {
        Antivirus = true,
        Firewall = true,
        TamperProtection = true,
        AccountControl = false,
        DriverSignatures = false,
        MemoryIntegrity = false,
        SecureBoot = null,
        DisabledUpdateServices = ["UsoSvc", "wuauserv"],
        Exclusions =
        [
            new(ExclusionKind.Path, Home + @"\Downloads\Loader"),
            new(ExclusionKind.Extension, ".dll"),
            new(ExclusionKind.Process, "loader.exe", FromPolicy: true),
        ],
        Hosts =
        [
            new(24, "0.0.0.0 www.virustotal.com", "0.0.0.0", ["www.virustotal.com"]),
            new(25, "185.12.44.10 discord.com", "185.12.44.10", ["discord.com"]),
        ],
    };

    /// <summary>Defender'ın sırayla: karantinaya aldığı, izin verilen, sonucu bilinmeyen ve sildiği tehditler.</summary>
    public static IReadOnlyList<CaughtThreat> Threats { get; } =
    [
        new(
            "Trojan:Win32/Wacatac.B!ml",
            DateTime.Now.AddDays(-3),
            ThreatOutcome.Quarantined,
            false,
            [Home + @"\Downloads\Loader.zip", Home + @"\Downloads\Loader\Loader.exe", Home + @"\Downloads\Loader\d3d11.dll"],
            []),
        new(
            "HackTool:Win32/AutoKMS",
            DateTime.Now.AddDays(-20),
            ThreatOutcome.Allowed,
            false,
            [Home + @"\Downloads\Anahtar\kms.exe"],
            [Home + @"\Downloads\Anahtar\kms.exe"]),
        new("Behavior:Win32/Persistence.A!ml", DateTime.Now.AddDays(-41), ThreatOutcome.Unfinished, false, [], []),
        new("PUA:Win32/Packunwan", DateTime.Now.AddDays(-60), ThreatOutcome.Removed, false, [Home + @"\Downloads\ucretsiz-oyun.exe"], []),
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

    private static InstalledApp App(string name, AppKind kind, long? size, int? daysAgo, string? publisher = null) => new()
    {
        Id = name,
        Name = name,
        Publisher = publisher,
        Kind = kind,
        Folder = @"C:\Program Files\" + name.Split(':')[0],
        Size = size,
        LastRun = daysAgo is { } days ? DateTime.Now.AddDays(-days) : null,
        Removal = new EpicRemoval(@"C:\yok"),
        Uninstall = new UninstallStart(UninstallRoute.Uninstaller, @"C:\Program Files\kaldir.exe"),
    };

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
