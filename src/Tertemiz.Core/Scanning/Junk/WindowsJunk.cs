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
            About = "Programların çalışırken kısa süreliğine açtığı dosyalar.",
            Reason = "İşi biten programlar bunları silmeyi unutur, zamanla birikir. Son 24 saatte oluşanlara ve kullanımda olanlara dokunulmaz.",
            Effect = "Programların, ayarların ve belgelerin yerinde kalır.",
            Sweeps = [new FolderSweep(paths.Temp) { MinimumAge = OneDay }],
        };

        yield return new JunkRule
        {
            Id = "windows-gecici",
            Category = FindingCategory.SystemJunk,
            Title = "Windows geçici dosyaları",
            About = "Windows'un ve kurulum programlarının kısa süreliğine açtığı dosyalar.",
            Reason = "İşi biten kurulumlar bunları silmeyi unutur, zamanla birikir. Son 24 saatte oluşanlara dokunulmaz.",
            Effect = "Windows ve programların aynı şekilde çalışır.",
            Sweeps = [new FolderSweep(Path.Combine(windows, "Temp")) { MinimumAge = OneDay }],
            RequiresAdmin = true,
        };

        yield return new JunkRule
        {
            Id = "guncelleme",
            Category = FindingCategory.SystemJunk,
            Title = "Windows Update indirmeleri",
            About = "Windows'un güncellenmek için internetten indirdiği dosyalar.",
            Reason = "En az iki haftalık. Güncelleme kurulduktan sonra bu dosyalara gerek kalmaz.",
            Effect = "Kurulu güncellemeler kalır. Gereken bir dosya olursa Windows onu yeniden indirir.",
            Sweeps = [new FolderSweep(Path.Combine(windows, "SoftwareDistribution", "Download")) { MinimumAge = TwoWeeks }],
            RequiresAdmin = true,
        };

        yield return new JunkRule
        {
            Id = "hata-raporu",
            Category = FindingCategory.SystemJunk,
            Title = "Program çökme raporları",
            About = "Bir program aniden kapandığında yazılan hata kayıtları.",
            Reason = "Yalnızca programı yapanların hatayı bulmasına yarar. Bir haftadan yeni olanlara dokunulmaz.",
            Effect = "Programların aynı şekilde çalışır.",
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
            About = "Windows'un, yaşanan sorunları Microsoft'a bildirmek için sakladığı kayıtlar.",
            Reason = "Sana bir faydası yok ve en az bir haftalık.",
            Effect = "Windows aynı şekilde çalışır. Eski sorunların ayrıntısı artık görülemez.",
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
            About = "Bilgisayar mavi ekran verip kapandığında Windows'un kaydettiği dosyalar.",
            Reason = "Yalnızca o çökmenin nedenini araştırmaya yarar ve en az bir aylık.",
            Effect = "Windows aynı şekilde çalışır. O eski çökmelerin nedeni artık araştırılamaz.",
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
            About = "Windows'un güncelleme ve kurulum gibi işleri yaparken tuttuğu notlar.",
            Reason = "En az bir aylık. Yalnızca eski bir sorunu araştırırken işe yarar.",
            Effect = "Windows aynı şekilde çalışır.",
            Sweeps = [new FolderSweep(Path.Combine(windows, "Logs")) { MinimumAge = OneMonth }],
            RequiresAdmin = true,
        };

        // INetCache\Content.Outlook bilerek yok: e-posta ekinden açılıp düzenlenen belgeler orada durabilir.
        yield return new JunkRule
        {
            Id = "internet-gecici",
            Category = FindingCategory.SystemJunk,
            Title = "Eski internet önbelleği",
            About = "Internet Explorer'ın ve bazı programların internetten indirip sakladığı resim ve sayfa kopyaları.",
            Reason = "Zamanla birikir, asılları zaten internette duruyor.",
            Effect = "Gereken bir dosya olursa internetten yeniden iner.",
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
            About = "Ekran kartı yazılımı kurulurken diske açılan kurulum dosyaları.",
            Reason = "Kurulum bittikten sonra kullanılmaz, öylece durur.",
            Effect = "Ekran kartın ve oyunların aynı şekilde çalışır.",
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
            About = "Programları kuran araçların kurulum sırasında açtığı dosyalar.",
            Reason = "Kurulum bitmiş ama araç kendi dosyalarını silmemiş.",
            Effect = "Kurduğun programlar aynı şekilde çalışır.",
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
            About = "Oyunların görüntüyü hızlı çizebilmek için ekran kartına göre hazırladığı dosyalar.",
            Reason = "Artık oynamadığın oyunlarınki de burada durur. Oyunda görüntü bozukluğu ya da takılma varsa silmek işe yarayabilir.",
            Effect = "Oyunların ve kayıtların yerinde kalır, bu dosyalar oynadıkça yeniden hazırlanır.",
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
