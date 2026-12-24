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
    public void Kalanlarin_nedeni_soylenir()
    {
        Assert.Null(new DeletionSummary { Deleted = 3 }.Problem);
        Assert.Equal(
            "2 öğe şu an kullanımda olduğu için kaldı. 1 öğe için Windows izin vermedi.",
            new DeletionSummary { Deleted = 3, InUse = 2, Denied = 1 }.Problem);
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
    public void Tek_dosya_tarifi_de_yas_suzgecine_uyar()
    {
        string dump = Sandbox.File(Path.Combine(_sandbox.Paths.Windows, "MEMORY.DMP"), 2048, ageDays: 2);
        var sweep = new FolderSweep(dump) { MinimumAge = TimeSpan.FromDays(7) };

        Assert.Equal(FolderMeasure.Empty, sweep.Measure(Sandbox.Now));
        _deleter.Sweep(sweep, Sandbox.Now);
        Assert.True(File.Exists(dump));

        Sandbox.Age(dump, 8);
        Assert.Equal(2048, sweep.Measure(Sandbox.Now).Bytes);
        _deleter.Sweep(sweep, Sandbox.Now);
        Assert.False(File.Exists(dump));
    }

    [Fact]
    public void Baska_yerde_de_kullanilan_dosya_yer_acmis_sayilmaz()
    {
        string cache = Path.Combine(_sandbox.Paths.LocalAppData, "uv", "cache");
        string shared = Sandbox.File(Path.Combine(cache, "ortak.pyd"), 5000);
        string project = Path.Combine(_sandbox.Paths.Documents, "proje", "ortak.pyd");
        Sandbox.HardLink(project, shared);
        Sandbox.File(Path.Combine(cache, "yalniz.pyd"), 300);

        DeletionSummary summary = _deleter.Sweep(new FolderSweep(cache), Sandbox.Now);

        Assert.Equal(2, summary.Deleted);
        Assert.Equal(300, summary.FreedBytes);
        Assert.Equal(5000, new FileInfo(project).Length);
    }

    [Fact]
    public void Klasorun_icinde_paylasilan_dosyada_gorunen_boyut_bosalan_yerle_ayni()
    {
        string cache = Path.Combine(_sandbox.Paths.LocalAppData, "uv", "cache");
        string package = Sandbox.File(Path.Combine(cache, "archive-v0", "paket.pyd"), 5000);
        Sandbox.HardLink(Path.Combine(cache, "environments-v2", "paket.pyd"), package);
        Sandbox.File(Path.Combine(cache, "archive-v0", "tek.pyd"), 300);
        var sweep = new FolderSweep(cache);

        FolderMeasure measured = sweep.Measure(Sandbox.Now);
        DeletionSummary summary = _deleter.Sweep(sweep, Sandbox.Now);

        Assert.Equal(5300, measured.Bytes);
        Assert.Equal(measured.Bytes, summary.FreedBytes);
        Assert.Equal(measured.Files, summary.Deleted);
    }

    [Fact]
    public void Bir_dosyanin_adlari_ayni_anda_silinse_de_bosalan_yer_bir_kez_sayilir()
    {
        string cache = Path.Combine(_sandbox.Paths.LocalAppData, "uv", "cache");
        for (int file = 0; file < 200; file++)
        {
            string shared = Sandbox.File(Path.Combine(cache, "0", $"{file}.pyd"), 1000);
            for (int name = 1; name < 8; name++)
            {
                Sandbox.HardLink(Path.Combine(cache, $"{name}", $"{file}.pyd"), shared);
            }
        }

        DeletionSummary summary = _deleter.Sweep(new FolderSweep(cache), Sandbox.Now);

        Assert.Equal(200_000, summary.FreedBytes);
        Assert.Equal(1600, summary.Deleted);
        Assert.Null(summary.Problem);
    }

    [Fact]
    public void Buyuk_agac_paralel_silinirken_sayilar_tutar()
    {
        string cache = Path.Combine(_sandbox.Paths.LocalAppData, "npm-cache", "_cacache");
        for (int i = 0; i < 300; i++)
        {
            Sandbox.File(Path.Combine(cache, "v2", $"{i % 20:x2}", $"{i:x4}", "icerik"), 10 + i);
        }

        var sweep = new FolderSweep(cache);
        long expected = Enumerable.Range(0, 300).Sum(i => 10 + i);
        long reported = 0;
        FolderMeasure measured = sweep.Measure(Sandbox.Now);
        DeletionSummary summary = _deleter.Sweep(sweep, Sandbox.Now, onFreed: bytes => Interlocked.Add(ref reported, bytes));

        Assert.Equal(expected, measured.Bytes);
        Assert.Equal(300, measured.Files);
        Assert.Equal(expected, summary.FreedBytes);
        Assert.Equal(expected, reported);
        Assert.Equal(300, summary.Deleted);
        Assert.Empty(Directory.EnumerateFileSystemEntries(cache));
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

        DeletionSummary summary = _deleter.Sweep(new FolderSweep(_sandbox.Paths.Temp), Sandbox.Now, cancellation: source.Token);

        Assert.NotNull(summary.Refusal);
        Assert.Equal(0, summary.Deleted);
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

        Assert.NotNull(SafeDeleter.DeleteTree(_sandbox.Paths.Documents, own).Refusal);
        Assert.NotNull(SafeDeleter.DeleteTree(own, own).Refusal);
        Assert.NotNull(SafeDeleter.DeleteTree(Path.Combine(own, "..", ".."), own).Refusal);
        Assert.Null(SafeDeleter.DeleteTree(entry, own).Refusal);

        Assert.True(File.Exists(precious));
        Assert.True(Directory.Exists(own));
        Assert.False(Directory.Exists(entry));
    }

    [Fact]
    public void Bozuk_tarihli_dosya_yeni_sayilir_yas_siniri_yoksa_silinir()
    {
        string broken = Sandbox.BreakDates(Sandbox.File(Temp("bozuk.tmp"), 700));
        string old = Sandbox.File(Temp("eski.tmp"), 1000, ageDays: 30);

        DeletionSummary aged = _deleter.Sweep(
            new FolderSweep(_sandbox.Paths.Temp) { MinimumAge = TimeSpan.FromHours(24) }, Sandbox.Now);

        Assert.Equal(1000, aged.FreedBytes);
        Assert.False(File.Exists(old));
        Assert.True(File.Exists(broken));

        Assert.Equal(700, _deleter.Sweep(new FolderSweep(_sandbox.Paths.Temp), Sandbox.Now).FreedBytes);
        Assert.False(File.Exists(broken));
    }

    [Fact]
    public void Program_klasorune_baglanmis_onbellek_supurulmez()
    {
        string program = Sandbox.File(Path.Combine(_sandbox.Paths.ProgramFiles, "Oyun", "oyun.exe"));
        string cache = Path.Combine(_sandbox.Paths.LocalAppData, "Program", "Cache");
        Sandbox.Junction(cache, Path.GetDirectoryName(program)!);

        DeletionSummary summary = _deleter.Sweep(new FolderSweep(cache), Sandbox.Now);

        Assert.NotNull(summary.Refusal);
        Assert.True(File.Exists(program));
    }

    [Fact]
    public void Baglantiyla_korunan_yere_cikan_dosya_silinmez()
    {
        string system = Sandbox.File(Path.Combine(_sandbox.Paths.Windows, "System32", "kernel.dll"));
        Sandbox.Junction(Path.Combine(_sandbox.Root, "gecis"), Path.GetDirectoryName(system)!);

        DeletionSummary summary = _deleter.DeleteFile(Path.Combine(_sandbox.Root, "gecis", "kernel.dll"), _sandbox.Root);

        Assert.NotNull(summary.Refusal);
        Assert.True(File.Exists(system));
    }
}
