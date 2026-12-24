using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;

namespace Tertemiz.Core.Scanning.Junk;

/// <summary>
/// Windows'un ve ekran kartının biriktirdiği dosyalar. Prefetch, yazı tipi önbelleği ve Windows\Installer bilerek yok:
/// silinmeleri bilgisayarı hızlandırmaz, yavaşlatır ya da program kaldırmayı bozar.
/// </summary>
internal static class WindowsJunk
{
    private static readonly TimeSpan OneDay = TimeSpan.FromDays(1);
    private static readonly TimeSpan OneWeek = TimeSpan.FromDays(7);
    private static readonly TimeSpan TwoWeeks = TimeSpan.FromDays(14);
    private static readonly TimeSpan OneMonth = TimeSpan.FromDays(30);

    public static IEnumerable<JunkRule> Rules(KnownPaths paths)
    {
        string local = paths.LocalAppData;
        string windows = paths.Windows;
        string reports = Path.Combine(paths.ProgramData, "Microsoft", "Windows", "WER");

        yield return new JunkRule
        {
            Id = "gecici",
            Category = FindingCategory.SystemJunk,
            Title = "Geçici dosyalar",
            Reason = "Programların işi bitince arkasında bıraktığı dosyalar. Son 24 saatte oluşanlara ve açık olanlara dokunulmaz.",
            Sweeps = [new FolderSweep(paths.Temp) { MinimumAge = OneDay }],
        };

        yield return new JunkRule
        {
            Id = "windows-gecici",
            Category = FindingCategory.SystemJunk,
            Title = "Windows geçici dosyaları",
            Reason = "Windows'un ve kurulum programlarının ortak geçici klasörü. Son 24 saatte oluşanlara dokunulmaz.",
            Sweeps = [new FolderSweep(Path.Combine(windows, "Temp")) { MinimumAge = OneDay }],
            RequiresAdmin = true,
        };

        yield return new JunkRule
        {
            Id = "guncelleme",
            Category = FindingCategory.SystemJunk,
            Title = "Windows Update indirmeleri",
            Reason = "Kurulmuş güncellemelerin indirme dosyaları. İki haftadan yeni olanlar bırakılır; gerekirse Windows yeniden indirir.",
            Sweeps = [new FolderSweep(Path.Combine(windows, "SoftwareDistribution", "Download")) { MinimumAge = TwoWeeks }],
            RequiresAdmin = true,
        };

        yield return new JunkRule
        {
            Id = "hata-raporu",
            Category = FindingCategory.SystemJunk,
            Title = "Program çökme raporları",
            Reason = "Çöken programların bıraktığı kayıtlar. Bir haftadan yeni olanlar bırakılır.",
            Sweeps =
            [
                new FolderSweep(Path.Combine(local, "CrashDumps")) { MinimumAge = OneWeek },
                new FolderSweep(Path.Combine(local, "Microsoft", "Windows", "WER")) { MinimumAge = OneWeek },
            ],
        };

        yield return new JunkRule
        {
            Id = "windows-hata-raporu",
            Category = FindingCategory.SystemJunk,
            Title = "Windows hata raporları",
            Reason = "Microsoft'a gönderilmek üzere saklanan eski hata raporları.",
            Sweeps =
            [
                new FolderSweep(Path.Combine(reports, "ReportArchive")) { MinimumAge = OneWeek },
                new FolderSweep(Path.Combine(reports, "ReportQueue")) { MinimumAge = OneWeek },
                new FolderSweep(Path.Combine(reports, "Temp")) { MinimumAge = OneWeek },
            ],
            RequiresAdmin = true,
        };

        yield return new JunkRule
        {
            Id = "mavi-ekran",
            Category = FindingCategory.SystemJunk,
            Title = "Mavi ekran dökümleri",
            Reason = "Windows'un eski çökme anlarında kaydettiği bellek dökümleri.",
            Warning = "Mavi ekran sorununu araştırıyorsan şimdilik bırak.",
            Sweeps =
            [
                new FolderSweep(Path.Combine(windows, "MEMORY.DMP")) { MinimumAge = OneMonth },
                new FolderSweep(Path.Combine(windows, "Minidump")) { MinimumAge = OneMonth },
                new FolderSweep(Path.Combine(windows, "LiveKernelReports")) { Pattern = "*.dmp", MinimumAge = OneMonth },
            ],
            RequiresAdmin = true,
        };

        yield return new JunkRule
        {
            Id = "windows-gunluk",
            Category = FindingCategory.SystemJunk,
            Title = "Eski Windows günlükleri",
            Reason = "Windows bileşenlerinin bir aydan eski işlem kayıtları.",
            Sweeps = [new FolderSweep(Path.Combine(windows, "Logs")) { MinimumAge = OneMonth }],
            RequiresAdmin = true,
        };

        // INetCache\Content.Outlook bilerek yok: e-posta ekinden açılıp düzenlenen belgeler orada durabilir.
        yield return new JunkRule
        {
            Id = "internet-gecici",
            Category = FindingCategory.SystemJunk,
            Title = "Eski internet önbelleği",
            Reason = "Internet Explorer'dan kalan ve bazı programların hâlâ kullandığı indirme önbelleği.",
            Sweeps =
            [
                new FolderSweep(Path.Combine(local, "Microsoft", "Windows", "INetCache", "IE")) { MinimumAge = OneDay },
                new FolderSweep(Path.Combine(local, "Microsoft", "Windows", "INetCache", "Low")) { MinimumAge = OneDay },
            ],
        };

        yield return new JunkRule
        {
            Id = "surucu-kurulumu",
            Category = FindingCategory.SystemJunk,
            Title = "Ekran kartı sürücüsü kurulum artıkları",
            Reason = "Sürücü kurulurken diske açılan dosyalar. Kurulum bittikten sonra kullanılmaz.",
            Sweeps =
            [
                new FolderSweep(Path.Combine(paths.SystemDrive, "AMD")) { MinimumAge = TwoWeeks },
                new FolderSweep(Path.Combine(paths.SystemDrive, "NVIDIA")) { MinimumAge = TwoWeeks },
                new FolderSweep(Path.Combine(paths.ProgramData, "NVIDIA Corporation", "Downloader")) { MinimumAge = TwoWeeks },
            ],
            RequiresAdmin = true,
        };

        yield return new JunkRule
        {
            Id = "kurulum-artigi",
            Category = FindingCategory.SystemJunk,
            Title = "Kurulum programı artıkları",
            Reason = "Kurulum araçlarının işi bitince silmeyi unuttuğu dosyalar.",
            Sweeps =
            [
                new FolderSweep(Path.Combine(local, "SquirrelTemp")) { MinimumAge = OneWeek },
                new FolderSweep(Path.Combine(paths.SystemDrive, "AI_RecycleBin")) { MinimumAge = OneWeek },
            ],
        };

        yield return new JunkRule
        {
            Id = "golgelendirici",
            Category = FindingCategory.ShaderCache,
            Title = "Ekran kartı gölgelendirici önbelleği",
            Reason = "Oyunların ekran kartın için hazırladığı dosyalar. Oyunlarda görüntü bozulması ya da takılma varsa silmek işe yarar.",
            Warning = "Oyunlar ilk açılışta bunları yeniden hazırlar, kısa süre takılma olabilir.",
            Sweeps =
            [
                new FolderSweep(Path.Combine(local, "D3DSCache")),
                .. ShaderFolders(Path.Combine(local, "AMD"), "DxCache", "DxcCache", "DX9Cache", "VkCache", "OglCache", "GLCache"),
                .. ShaderFolders(Path.Combine(paths.LocalAppDataLow, "AMD"), "DxCache", "DxcCache"),
                .. ShaderFolders(Path.Combine(local, "NVIDIA"), "DXCache", "GLCache"),
                .. ShaderFolders(Path.Combine(paths.LocalAppDataLow, "NVIDIA", "PerDriverVersion"), "DXCache", "GLCache"),
                .. ShaderFolders(Path.Combine(paths.LocalAppDataLow, "Intel"), "ShaderCache"),
            ],
            Risk = RiskLevel.Review,
            Recommended = false,
        };
    }

    private static IEnumerable<FolderSweep> ShaderFolders(string root, params string[] names) =>
        names.Select(name => new FolderSweep(Path.Combine(root, name)));
}
