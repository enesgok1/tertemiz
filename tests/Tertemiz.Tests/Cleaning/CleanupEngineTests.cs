using Tertemiz.Core.Cleaning;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Cleaning;

public sealed class CleanupEngineTests : IDisposable
{
    private readonly Sandbox _pc = new();
    private readonly TestRegistry _registry = new();
    private readonly List<string> _binned = [];
    private readonly List<string> _log = [];
    private RunningProcesses _running = new([], []);
    private bool _binCanBeEmptied = true;
    private Func<string, int>? _sendToBin;

    public void Dispose()
    {
        _registry.Dispose();
        _pc.Dispose();
    }

    private QuarantineStore Quarantine => new(_pc.Paths, _pc.Guard, QuarantineStoreTests.TestGuard(_registry), isElevated: false);

    /// <summary>Geri Dönüşüm Kutusu taklidi: gönderilen dosya diskten kalkar, adı not edilir.</summary>
    private CleanupEngine Engine() => new(
        _pc.Guard,
        Quarantine,
        () => _running,
        () =>
        {
            _log.Add("kutu boşaltıldı");
            return _binCanBeEmptied;
        },
        path =>
        {
            _log.Add("kutuya: " + Path.GetFileName(path));
            if (_sendToBin is { } send)
            {
                return send(path);
            }

            _binned.Add(path);
            File.Delete(path);
            return 0;
        });

    private CleanupReport Clean(params Finding[] findings) => Engine().Run(Plan(findings));

    private static CleanupPlan Plan(params Finding[] findings) =>
        CleanupPlan.Create(findings, isElevated: true, (_, size) => size > 1_000_000 ? RecycleBinFit.TooLarge : RecycleBinFit.Fits);

    private static Finding Item(string title, params CleanupTarget[] targets) => new()
    {
        Key = title,
        Category = FindingCategory.AppCache,
        Title = title,
        About = "",
        Reason = "",
        Effect = "",
        Risk = RiskLevel.Safe,
        Targets = targets,
    };

    private string Cache(string program, int bytes)
    {
        string folder = Path.Combine(_pc.Paths.LocalAppData, program, "Cache");
        Sandbox.File(Path.Combine(folder, "a.bin"), bytes);
        return folder;
    }

    private Finding CacheItem(string program, int bytes, params string[] blockingProcesses) =>
        Item(program, new SweepTarget([new MeasuredSweep(new FolderSweep(Cache(program, bytes)), bytes, 1)]) { BlockingProcesses = blockingProcesses });

    private Finding Personal(string name, int bytes, string[]? copies = null)
    {
        string path = Sandbox.File(Path.Combine(_pc.Paths.Documents, name), bytes);
        return Item(name, new PathsTarget([new ScopedPath(path, _pc.Paths.Documents, bytes) { Stamp = FileStamp.Read(path) }], RemovalMethod.RecycleBin)
        {
            SurvivingCopies = [.. (copies ?? []).Select(copy => FileStamp.Read(copy)!)],
        });
    }

    [Fact]
    public void Üç_yöntem_ayrı_ayrı_toplanır()
    {
        string leftover = Sandbox.File(Path.Combine(_pc.Paths.LocalAppData, "Eski", "a.txt"), 300);
        var quarantined = Item("Eski", new PathsTarget(
            [new ScopedPath(Path.GetDirectoryName(leftover)!, _pc.Paths.LocalAppData, 300)], RemovalMethod.Quarantine));

        CleanupReport report = Clean(CacheItem("Oyun", 100), quarantined, Personal("film.mkv", 5000));

        Assert.All(report.Outcomes, outcome => Assert.Equal(CleanupStatus.Done, outcome.Status));
        Assert.Equal(100, report.FreedBytes);
        Assert.Equal(300, report.QuarantinedBytes);
        Assert.Equal(5000, report.RecycledBytes);
        Assert.Empty(report.Unfinished);
        Assert.False(report.WasStopped);
        Assert.Single(Quarantine.List());
        Assert.Single(_binned);
        Assert.False(File.Exists(leftover));
    }

    [Fact]
    public void Kutu_dosyalar_gönderilmeden_önce_boşaltılır()
    {
        CleanupReport report = Clean(Personal("film.mkv", 5000), Item("Geri Dönüşüm Kutusu", new RecycleBinTarget(700, 2)));

        Assert.Equal(["kutu boşaltıldı", "kutuya: film.mkv"], _log);
        Assert.Equal(700, report.FreedBytes);
    }

    [Fact]
    public void Boşaltılamayan_kutu_boşalmış_sayılmaz()
    {
        _binCanBeEmptied = false;

        CleanupReport report = Clean(Item("Geri Dönüşüm Kutusu", new RecycleBinTarget(700, 2)));

        CleanupOutcome outcome = Assert.Single(report.Unfinished);
        Assert.Equal(CleanupStatus.Skipped, outcome.Status);
        Assert.NotNull(outcome.Message);
        Assert.Equal(0, report.FreedBytes);
    }

    [Fact]
    public void Açık_programın_önbelleğine_dokunulmaz()
    {
        Finding cache = CacheItem("Tarayıcı", 100, "chrome", "chrome_proxy");
        _running = new RunningProcesses(["chrome"], []);

        CleanupReport report = Clean(cache);

        Assert.Equal(CleanupStatus.Skipped, Assert.Single(report.Outcomes).Status);
        Assert.Contains("açık", report.Outcomes[0].Message, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(_pc.Paths.LocalAppData, "Tarayıcı", "Cache", "a.bin")));
    }

    [Fact]
    public void Taramadan_sonra_değişen_kişisel_dosyaya_dokunulmaz()
    {
        Finding file = Personal("rapor.docx", 100);
        File.AppendAllText(Path.Combine(_pc.Paths.Documents, "rapor.docx"), "yeni satır");

        CleanupReport report = Clean(file);

        Assert.Equal(CleanupStatus.Skipped, Assert.Single(report.Outcomes).Status);
        Assert.True(File.Exists(Path.Combine(_pc.Paths.Documents, "rapor.docx")));
        Assert.Empty(_log);
    }

    [Fact]
    public void Geride_sağlam_kopyası_kalmayan_dosya_silinmez()
    {
        string copy = Sandbox.File(Path.Combine(_pc.Paths.Documents, "yedek", "foto.jpg"), 100);
        Finding file = Personal("foto.jpg", 100, [copy]);
        File.Delete(copy);

        CleanupReport report = Clean(file);

        Assert.Equal(CleanupStatus.Skipped, Assert.Single(report.Outcomes).Status);
        Assert.True(File.Exists(Path.Combine(_pc.Paths.Documents, "foto.jpg")));
    }

    [Fact]
    public void Kopyalardan_biri_silinir_öteki_kalır()
    {
        string copy = Sandbox.File(Path.Combine(_pc.Paths.Documents, "yedek", "foto.jpg"), 100);

        CleanupReport report = Clean(Personal("foto.jpg", 100, [copy]));

        Assert.Equal(100, report.RecycledBytes);
        Assert.True(File.Exists(copy));
        Assert.False(File.Exists(Path.Combine(_pc.Paths.Documents, "foto.jpg")));
    }

    [Fact]
    public void Kutuya_sığmayan_dosya_kalıcı_silinir()
    {
        CleanupReport report = Clean(Personal("dev.iso", 1_500_000));

        Assert.Equal(1_500_000, report.FreedBytes);
        Assert.Equal(0, report.RecycledBytes);
        Assert.Empty(_log);
        Assert.False(File.Exists(Path.Combine(_pc.Paths.Documents, "dev.iso")));
    }

    [Fact]
    public void Klasör_hiçbir_zaman_kalıcı_silinmez()
    {
        string file = Sandbox.File(Path.Combine(_pc.Paths.Documents, "Tatil", "foto.jpg"), 100);

        CleanupReport report = Clean(Item("Tatil", new PathsTarget(
            [new ScopedPath(Path.GetDirectoryName(file)!, _pc.Paths.Documents, 2_000_000)], RemovalMethod.RecycleBin)));

        Assert.Equal(CleanupStatus.Skipped, Assert.Single(report.Outcomes).Status);
        Assert.True(File.Exists(file));
    }

    [Fact]
    public void Kutuya_giden_yol_bağlantıyla_korunan_yere_çıkıyorsa_dokunulmaz()
    {
        string system = Sandbox.File(Path.Combine(_pc.Paths.Windows, "System32", "a.dll"));
        Sandbox.Junction(Path.Combine(_pc.Paths.Documents, "geçiş"), Path.GetDirectoryName(system)!);

        CleanupReport report = Clean(Item("a.dll", new PathsTarget(
            [new ScopedPath(Path.Combine(_pc.Paths.Documents, "geçiş", "a.dll"), _pc.Paths.Documents, 100)], RemovalMethod.RecycleBin)));

        Assert.Equal(CleanupStatus.Skipped, Assert.Single(report.Outcomes).Status);
        Assert.True(File.Exists(system));
        Assert.Empty(_log);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(Win32.ERROR_CANCELLED)]
    [InlineData(Win32.ERROR_SHARING_VIOLATION)]
    public void Kutuya_gitmeyen_dosya_gitti_sayılmaz(int result)
    {
        _sendToBin = _ => result;

        CleanupReport report = Clean(Personal("film.mkv", 100));

        Assert.NotEqual(CleanupStatus.Done, Assert.Single(report.Outcomes).Status);
        Assert.Equal(0, report.RecycledBytes);
    }

    [Fact]
    public void Kullanımdaki_dosya_kalır_kalan_sayısı_söylenir()
    {
        Finding cache = CacheItem("Oyun", 100);
        Sandbox.File(Path.Combine(_pc.Paths.LocalAppData, "Oyun", "Cache", "b.bin"), 50);
        using (new FileStream(Path.Combine(_pc.Paths.LocalAppData, "Oyun", "Cache", "a.bin"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            CleanupReport report = Clean(cache);

            CleanupOutcome outcome = Assert.Single(report.Outcomes);
            Assert.Equal(CleanupStatus.Partial, outcome.Status);
            Assert.Equal("1 öğe şu an kullanımda olduğu için kaldı.", outcome.Message);
            Assert.Equal(50, report.FreedBytes);
        }
    }

    [Fact]
    public void Beklenmeyen_hata_ötekilerin_temizlenmesini_durdurmaz()
    {
        _sendToBin = _ => throw new InvalidOperationException("deneme");

        CleanupReport report = Clean(CacheItem("Bir", 100), Personal("a.bin", 10), CacheItem("İki", 200));

        Assert.Equal(300, report.FreedBytes);
        CleanupOutcome failed = Assert.Single(report.Unfinished);
        Assert.Equal(CleanupStatus.Failed, failed.Status);
        Assert.DoesNotContain("deneme", failed.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Durdurulunca_kalanlara_dokunulmaz()
    {
        using var stop = new CancellationTokenSource();
        _sendToBin = path =>
        {
            File.Delete(path);
            stop.Cancel();
            return 0;
        };

        CleanupReport report = Engine().Run(Plan(Personal("a.bin", 10), Personal("b.bin", 20)), cancellation: stop.Token);

        Assert.True(report.WasStopped);
        Assert.Equal(10, report.RecycledBytes);
        Assert.Single(report.Outcomes);
        Assert.True(File.Exists(Path.Combine(_pc.Paths.Documents, "b.bin")));
    }

    [Fact]
    public void Her_şey_bittikten_sonra_gelen_durdurma_yarıda_kaldı_demez()
    {
        using var stop = new CancellationTokenSource();
        _sendToBin = path =>
        {
            File.Delete(path);
            stop.Cancel();
            return 0;
        };

        CleanupReport report = Engine().Run(Plan(Personal("a.bin", 10)), cancellation: stop.Token);

        Assert.False(report.WasStopped);
        Assert.Equal(CleanupStatus.Done, Assert.Single(report.Outcomes).Status);
    }

    [Fact]
    public async Task İlerleme_sırayla_bildirilir()
    {
        var seen = new List<CleanupProgress>();

        CleanupReport report = await Engine().RunAsync(Plan(CacheItem("Bir", 100), CacheItem("İki", 200)), new Recorder(seen));

        Assert.Equal(300, report.FreedBytes);
        Assert.Equal(["Bir", "İki"], seen.Select(progress => progress.Title).Distinct());
        Assert.Equal(0, seen[0].Ratio);
        Assert.Contains(seen, progress => progress is { Title: "İki", Completed: 1, Total: 2, Ratio: 0.5, FreedBytes: 100 });
    }

    private sealed class Recorder(List<CleanupProgress> seen) : IProgress<CleanupProgress>
    {
        public void Report(CleanupProgress value) => seen.Add(value);
    }
}
