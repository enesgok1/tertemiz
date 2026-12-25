using Tertemiz.Core.Model;
using Tertemiz.Core.Safety;
using Tertemiz.Core.Scanning;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Scanning;

public sealed class ScanEngineTests : IDisposable
{
    private readonly Sandbox _pc = new();

    public void Dispose() => _pc.Dispose();

    private sealed class Fake(string activity, Func<IEnumerable<Finding>> scan) : IScanner
    {
        public string Activity => activity;

        public IEnumerable<Finding> Scan(ScanContext context, CancellationToken cancellation) => scan();
    }

    private sealed class Reports : IProgress<ScanProgress>
    {
        public List<ScanProgress> All { get; } = [];

        public void Report(ScanProgress value) => All.Add(value);
    }

    private static Finding Folder(string key, string path, string scope, long bytes, FindingCategory category = FindingCategory.Leftovers) => new()
    {
        Key = key,
        Category = category,
        Title = key,
        About = "",
        Reason = "deneme",
        Effect = "",
        Risk = RiskLevel.Safe,
        Targets = [new PathsTarget([new ScopedPath(path, scope, bytes)], RemovalMethod.Quarantine)],
    };

    private static Finding Sweep(string key, string root) => new()
    {
        Key = key,
        Category = FindingCategory.AppCache,
        Title = key,
        About = "",
        Reason = "deneme",
        Effect = "",
        Risk = RiskLevel.Safe,
        Targets = [new SweepTarget([Measured(root)])],
    };

    private static MeasuredSweep Measured(string root)
    {
        var sweep = new FolderSweep(root);
        FolderMeasure measure = sweep.Measure(Sandbox.Now);
        return new MeasuredSweep(sweep, measure.Bytes, measure.Files);
    }

    private ScanResult Run(ScanOptions options, IProgress<ScanProgress>? progress, params IScanner[] scanners) =>
        new ScanEngine(_pc.Paths, _pc.Guard, scanners).Run(Scans.Context(_pc, options: options), progress);

    [Fact]
    public void Bir_bölümün_hatası_ötekilerin_sonucunu_götürmez_ve_bildirilir()
    {
        string folder = Path.Combine(_pc.Paths.LocalAppData, "Eski");
        ScanResult result = Run(
            new ScanOptions(),
            progress: null,
            new Fake("bozuk bölüm", () => throw new InvalidOperationException("deneme")),
            new Fake("sağlam bölüm", () => [Folder("a", folder, _pc.Paths.LocalAppData, 10)]));

        Assert.Equal("a", Assert.Single(result.Findings).Key);
        Assert.Equal(["bozuk bölüm"], result.FailedActivities);
    }

    [Fact]
    public void Bir_daha_önerme_denen_bulgu_gelmez()
    {
        string folder = Path.Combine(_pc.Paths.LocalAppData, "Eski");

        ScanResult result = Run(
            new ScanOptions { IgnoredKeys = new HashSet<string> { "a" } },
            progress: null,
            new Fake("x", () => [Folder("a", folder, _pc.Paths.LocalAppData, 10)]));

        Assert.Empty(result.Findings);
    }

    [Fact]
    public void Korunan_yeri_gösteren_bulgu_kullanıcıya_hiç_önerilmez()
    {
        ScanResult result = Run(
            new ScanOptions(),
            progress: null,
            new Fake("x", () =>
            [
                Folder("windows", Path.Combine(_pc.Paths.Windows, "System32"), _pc.Paths.Windows, 10),
                Folder("belgeler", _pc.Paths.Documents, _pc.Paths.UserProfile, 10),
                Folder("dışarıda", Path.Combine(_pc.Paths.Desktop, "a"), _pc.Paths.LocalAppData, 10),
                Folder("koruma", _pc.Paths.Desktop, _pc.Paths.Desktop, 0) with { Targets = [new ServiceTarget("vgk")] },
            ]));

        Assert.Empty(result.Findings);
    }

    [Fact]
    public void Aynı_klasör_hile_olarak_bulunduysa_kalıntı_diye_tekrarlanmaz()
    {
        string folder = Path.Combine(_pc.Paths.LocalAppData, "OrbitPremium");

        ScanResult result = Run(
            new ScanOptions(),
            progress: null,
            new Fake("kalıntı", () => [Folder("kalinti", folder, _pc.Paths.LocalAppData, 10)]),
            new Fake("hile", () => [Folder("hile", folder, _pc.Paths.LocalAppData, 10, FindingCategory.Cheats)]));

        Assert.Equal("hile", Assert.Single(result.Findings).Key);
    }

    [Fact]
    public void Hilenin_hizmeti_ayrıca_bozuk_kayıt_diye_gösterilmez()
    {
        Finding Service(string key, FindingCategory category) =>
            Folder(key, Path.Combine(_pc.Paths.LocalAppData, "x"), _pc.Paths.LocalAppData, 0, category) with { Targets = [new ServiceTarget("CEDRIVER73")] };

        ScanResult result = Run(
            new ScanOptions(),
            progress: null,
            new Fake("bozuk", () => [Service("hizmet", FindingCategory.BrokenEntries)]),
            new Fake("hile", () => [Service("hile", FindingCategory.Cheats)]));

        Assert.Equal("hile", Assert.Single(result.Findings).Key);
    }

    [Fact]
    public void İç_içe_bulguların_boyutu_iki_kez_sayılmaz()
    {
        string folder = Path.Combine(_pc.Paths.LocalAppData, "EskiOyun");
        Sandbox.File(Path.Combine(folder, "Logs", "a.log"), 300);
        Sandbox.File(Path.Combine(folder, "b.bin"), 700);
        Sandbox.File(Path.Combine(_pc.Paths.LocalAppData, "BaskaOyun", "Logs", "c.log"), 50);
        Finding logs = Sweep("gunluk", Path.Combine(folder, "Logs"));
        logs = logs with { Targets = [new SweepTarget([Measured(Path.Combine(folder, "Logs")), Measured(Path.Combine(_pc.Paths.LocalAppData, "BaskaOyun", "Logs"))])] };

        ScanResult result = Run(
            new ScanOptions(),
            progress: null,
            new Fake("a", () => [Folder("oyun", folder, _pc.Paths.LocalAppData, 1000)]),
            new Fake("b", () => [logs]));

        Assert.Equal(1050, result.Findings.Sum(finding => finding.Size));
        Assert.Equal(50, result.Findings.Single(finding => finding.Key == "gunluk").Size);
    }

    [Fact]
    public void Üst_klasörü_süpüren_tariften_içindeki_bulgu_düşülür()
    {
        Sandbox.File(Path.Combine(_pc.Paths.Temp, "hile", "a.dll"), 400);
        Sandbox.File(Path.Combine(_pc.Paths.Temp, "b.tmp"), 100);

        ScanResult result = Run(
            new ScanOptions(),
            progress: null,
            new Fake("a", () => [Sweep("gecici", _pc.Paths.Temp)]),
            new Fake("b", () => [Folder("hile", Path.Combine(_pc.Paths.Temp, "hile"), _pc.Paths.Temp, 400, FindingCategory.Cheats)]));

        Assert.Equal(100, result.Findings.Single(finding => finding.Key == "gecici").Size);
    }

    [Fact]
    public void İlerleme_sona_ulaşır_ve_toplamı_gösterir()
    {
        var reports = new Reports();
        Run(
            new ScanOptions(),
            reports,
            new Fake("bir", () => [Folder("a", Path.Combine(_pc.Paths.LocalAppData, "A"), _pc.Paths.LocalAppData, 10)]),
            new Fake("iki", () => []));

        Assert.Equal(1, reports.All[^1].Ratio);
        Assert.Equal(10, reports.All[^1].FoundBytes);
        Assert.All(reports.All, report => Assert.False(string.IsNullOrEmpty(report.Activity)));
    }

    [Fact]
    public void İptal_edilen_tarama_durur()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var engine = new ScanEngine(_pc.Paths, _pc.Guard, [new Fake("x", () => [])]);

        Assert.ThrowsAny<OperationCanceledException>(() => engine.Run(Scans.Context(_pc), progress: null, cancellation.Token));
    }
}
