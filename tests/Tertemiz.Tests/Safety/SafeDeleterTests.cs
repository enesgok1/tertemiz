using Tertemiz.Core.Safety;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Safety;

public sealed class SafeDeleterTests : IDisposable
{
    private readonly Sandbox _sandbox = new();
    private readonly SafeDeleter _deleter;

    public SafeDeleterTests() => _deleter = new SafeDeleter(_sandbox.Guard);

    public void Dispose() => _sandbox.Dispose();

    private string Temp(params string[] parts) => Path.Combine([_sandbox.Paths.Temp, .. parts]);

    [Fact]
    public void Eski_dosyalar_silinir_yeniler_kalir()
    {
        string old = Sandbox.File(Temp("eski.tmp"), 1000, ageDays: 3);
        string nested = Sandbox.File(Temp("a", "b", "eski.tmp"), 500, ageDays: 3);
        string fresh = Sandbox.File(Temp("a", "yeni.tmp"), 700);

        DeletionSummary summary = _deleter.Sweep(
            new FolderSweep(_sandbox.Paths.Temp) { MinimumAge = TimeSpan.FromHours(24) }, Sandbox.Now);

        Assert.False(File.Exists(old));
        Assert.False(File.Exists(nested));
        Assert.True(File.Exists(fresh));
        Assert.True(Directory.Exists(_sandbox.Paths.Temp));
        Assert.Equal(1500, summary.FreedBytes);
        Assert.Equal(2, summary.Deleted);
        Assert.Equal(0, summary.Skipped);
    }

    [Fact]
    public void Arsivden_yeni_cikan_eski_tarihli_dosya_yeni_sayilir()
    {
        string extracted = Sandbox.File(Temp("arsiv.dll"), ageDays: 900);
        File.SetCreationTimeUtc(extracted, Sandbox.Now);

        _deleter.Sweep(new FolderSweep(_sandbox.Paths.Temp) { MinimumAge = TimeSpan.FromHours(24) }, Sandbox.Now);

        Assert.True(File.Exists(extracted));
    }

    [Fact]
    public void Olculen_ile_silinen_ayni()
    {
        Sandbox.File(Temp("1.tmp"), 1234, ageDays: 2);
        Sandbox.File(Temp("x", "2.tmp"), 4321, ageDays: 5);
        Sandbox.File(Temp("x", "3.tmp"), 99);
        var sweep = new FolderSweep(_sandbox.Paths.Temp) { MinimumAge = TimeSpan.FromHours(24) };

        FolderMeasure measured = sweep.Measure(Sandbox.Now);
        DeletionSummary summary = _deleter.Sweep(sweep, Sandbox.Now);

        Assert.Equal(5555, measured.Bytes);
        Assert.Equal(measured.Bytes, summary.FreedBytes);
        Assert.Equal(measured.Files, summary.Deleted);
    }

    [Fact]
    public void Bos_kalan_eski_klasorler_de_gider()
    {
        Sandbox.File(Temp("eski", "alt", "x.tmp"), ageDays: 4);
        Sandbox.Age(Temp("eski", "alt"), 4);
        Sandbox.Age(Temp("eski"), 4);

        _deleter.Sweep(new FolderSweep(_sandbox.Paths.Temp), Sandbox.Now);

        Assert.Empty(Directory.EnumerateFileSystemEntries(_sandbox.Paths.Temp));
    }

    [Fact]
    public void Kalip_verilince_yalnizca_uyanlar_silinir_klasorler_kalir()
    {
        string folder = Path.Combine(_sandbox.Paths.LocalAppData, "Program");
        string log = Sandbox.File(Path.Combine(folder, "log", "a.log"));
        string data = Sandbox.File(Path.Combine(folder, "log", "veri.db"));

        _deleter.Sweep(new FolderSweep(folder) { Pattern = "*.log" }, Sandbox.Now);

        Assert.False(File.Exists(log));
        Assert.True(File.Exists(data));
        Assert.True(Directory.Exists(Path.Combine(folder, "log")));
    }

    [Fact]
    public void Acik_dosya_atlanir_ve_sayilir()
    {
        string path = Sandbox.File(Temp("acik.tmp"), 100, ageDays: 3);
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            DeletionSummary summary = _deleter.Sweep(new FolderSweep(_sandbox.Paths.Temp), Sandbox.Now);

            Assert.True(File.Exists(path));
            Assert.Equal(1, summary.InUse);
            Assert.Equal(0, summary.FreedBytes);
        }
    }

    [Fact]
    public void Salt_okunur_dosya_silinir()
    {
        string path = Sandbox.File(Temp("salt.tmp"), ageDays: 3);
        File.SetAttributes(path, FileAttributes.ReadOnly);

        DeletionSummary summary = _deleter.Sweep(new FolderSweep(_sandbox.Paths.Temp), Sandbox.Now);

        Assert.False(File.Exists(path));
        Assert.Equal(1, summary.Deleted);
    }

    [Fact]
    public void Icerideki_baglanti_kaldirilir_gosterdigi_klasore_dokunulmaz()
    {
        string precious = Sandbox.File(Path.Combine(_sandbox.Paths.Documents, "tez.docx"));
        Sandbox.Junction(Temp("tuzak"), _sandbox.Paths.Documents);

        _deleter.Sweep(new FolderSweep(_sandbox.Paths.Temp), Sandbox.Now);

        Assert.True(File.Exists(precious));
        Assert.False(Directory.Exists(Temp("tuzak")));
    }

    [Fact]
    public void Belgelere_yonlendirilmis_onbellek_klasoru_supurulmez()
    {
        string precious = Sandbox.File(Path.Combine(_sandbox.Paths.Documents, "tez.docx"), ageDays: 400);
        string cache = Path.Combine(_sandbox.Paths.LocalAppData, "Program", "Cache");
        Sandbox.Junction(cache, _sandbox.Paths.Documents);

        DeletionSummary summary = _deleter.Sweep(new FolderSweep(cache), Sandbox.Now);

        Assert.NotNull(summary.Refusal);
        Assert.True(File.Exists(precious));
    }

    [Fact]
    public void Yol_uzerindeki_baglantidan_disari_cikan_dosya_silinmez()
    {
        string precious = Sandbox.File(Path.Combine(_sandbox.Paths.Documents, "tez.docx"));
        string scope = Path.Combine(_sandbox.Paths.LocalAppData, "Program");
        Sandbox.Junction(Path.Combine(scope, "gecis"), _sandbox.Paths.Documents);

        DeletionSummary summary = _deleter.DeleteFile(Path.Combine(scope, "gecis", "tez.docx"), scope);

        Assert.True(File.Exists(precious));
        Assert.Equal(1, summary.Denied);
    }

    [Fact]
    public void Tek_dosya_tarifi_yalnizca_o_dosyayi_siler()
    {
        string dump = Sandbox.File(Path.Combine(_sandbox.Paths.Windows, "MEMORY.DMP"), 2048);
        string other = Sandbox.File(Path.Combine(_sandbox.Paths.Windows, "explorer.exe"));

        DeletionSummary summary = _deleter.Sweep(new FolderSweep(dump), Sandbox.Now);

        Assert.Null(summary.Refusal);
        Assert.False(File.Exists(dump));
        Assert.True(File.Exists(other));
        Assert.Equal(2048, summary.FreedBytes);
    }

    [Fact]
    public void Korunan_klasor_supurulmez()
    {
        string precious = Sandbox.File(Path.Combine(_sandbox.Paths.Desktop, "odev.txt"));

        DeletionSummary summary = _deleter.Sweep(new FolderSweep(_sandbox.Paths.Desktop), Sandbox.Now);

        Assert.NotNull(summary.Refusal);
        Assert.True(File.Exists(precious));
    }

    [Fact]
    public void Olmayan_klasor_sessizce_gecilir()
    {
        DeletionSummary summary = _deleter.Sweep(new FolderSweep(Path.Combine(_sandbox.Paths.LocalAppData, "yok")), Sandbox.Now);

        Assert.Equal(new DeletionSummary(), summary);
    }

    [Fact]
    public void Iptal_edilince_durur()
    {
        Sandbox.File(Temp("1.tmp"), ageDays: 2);
        using var source = new CancellationTokenSource();
        source.Cancel();

        Assert.Throws<OperationCanceledException>(
            () => _deleter.Sweep(new FolderSweep(_sandbox.Paths.Temp), Sandbox.Now, source.Token));
    }

    [Fact]
    public void Cok_uzun_yol_silinebilir()
    {
        string deep = _sandbox.Paths.Temp;
        for (int i = 0; i < 12; i++)
        {
            deep = Path.Combine(deep, new string((char)('a' + i), 30));
        }

        string path = Sandbox.File(Path.Combine(deep, "x.tmp"));
        Assert.True(path.Length > 300);

        DeletionSummary summary = _deleter.Sweep(new FolderSweep(_sandbox.Paths.Temp), Sandbox.Now);

        Assert.Equal(1, summary.Deleted);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void Karantina_silicisi_kendi_klasorunun_disina_cikamaz()
    {
        string own = Sandbox.Folder(Path.Combine(_sandbox.Paths.AppHome, "Karantina"));
        string entry = Path.Combine(own, "2026");
        Sandbox.File(Path.Combine(entry, "dosyalar", "0"));
        string precious = Sandbox.File(Path.Combine(_sandbox.Paths.Documents, "tez.docx"));

        Assert.NotNull(SafeDeleter.DeleteOwnFolder(_sandbox.Paths.Documents, own).Refusal);
        Assert.NotNull(SafeDeleter.DeleteOwnFolder(own, own).Refusal);
        Assert.NotNull(SafeDeleter.DeleteOwnFolder(Path.Combine(own, "..", ".."), own).Refusal);
        Assert.Null(SafeDeleter.DeleteOwnFolder(entry, own).Refusal);

        Assert.True(File.Exists(precious));
        Assert.True(Directory.Exists(own));
        Assert.False(Directory.Exists(entry));
    }
}
