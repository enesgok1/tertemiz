using System.Diagnostics;
using Tertemiz.Core.Files;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Space;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Space;

public sealed class SpaceMapperTests : IDisposable
{
    private const long Megabyte = 1024 * 1024;

    private readonly Sandbox _sandbox = new();

    public void Dispose() => _sandbox.Dispose();

    private string At(params string[] names) => Path.Combine([_sandbox.Root, .. names]);

    private SpaceMap Read(IProgress<SearchProgress>? progress = null, long usedBytes = 0, CancellationToken cancellation = default) =>
        SpaceMapper.Read(_sandbox.Paths, new DriveUsage(_sandbox.Root, "Test", usedBytes, 0), progress, cancellation);

    private static SpaceFolder Folder(SpaceFolder folder, params string[] names) =>
        names.Aggregate(folder, (current, name) => current.Entries.OfType<SpaceFolder>().Single(entry => entry.Name == name));

    [Fact]
    public void Klasorler_ve_buyuk_dosyalar_buyukten_kucuge_dizilir()
    {
        Sandbox.BigFile(At("Oyunlar", "a", "dunya.pak"), 30);
        Sandbox.BigFile(At("Oyunlar", "b", "ses.pak"), 40);
        Sandbox.BigFile(At("film.mkv"), 50);
        Sandbox.BigFile(At("Belgeler", "arsiv.zip"), 11);

        SpaceFolder root = Read().Root;

        Assert.Equal(["Oyunlar", "film.mkv", "Belgeler"], root.Entries.Select(entry => entry.Name));
        Assert.Equal([70 * Megabyte, 50 * Megabyte, 11 * Megabyte], root.Entries.Select(entry => entry.Bytes));
        Assert.IsType<SpaceFile>(root.Entries[1]);
        Assert.Equal(["b", "a"], Folder(root, "Oyunlar").Entries.Select(entry => entry.Name));
        Assert.Equal(131 * Megabyte, root.Bytes);
        Assert.Equal(4, root.Files);
        Assert.Equal(2, Folder(root, "Oyunlar").Files);
    }

    [Fact]
    public void Kucukler_tek_tek_gosterilmez_ama_toplamdan_dusmez()
    {
        Sandbox.BigFile(At("Kurulum", "buyuk.iso"), 20);
        Sandbox.BigFile(At("Kurulum", "kucuk1.zip"), 9);
        Sandbox.BigFile(At("Kurulum", "kucuk2.zip"), 8);
        Sandbox.BigFile(At("Kurulum", "ek", "kucuk3.zip"), 7);

        SpaceFolder folder = Folder(Read().Root, "Kurulum");

        Assert.Equal("buyuk.iso", Assert.Single(folder.Entries).Name);
        Assert.Equal(44 * Megabyte, folder.Bytes);
        Assert.Equal(24 * Megabyte, folder.SmallBytes);
        Assert.Equal(3, folder.SmallCount);
    }

    /// <summary>Küçük dosyalarla dolu klasör: hiçbiri tek başına büyük değildir ama klasör büyüktür.</summary>
    [Fact]
    public void Kucuk_dosyalarla_dolan_klasor_yine_gorunur()
    {
        foreach (int i in Enumerable.Range(0, 5))
        {
            Sandbox.BigFile(At("onbellek", $"{i}", "veri.bin"), 3);
        }

        SpaceFolder folder = Folder(Read().Root, "onbellek");

        Assert.Equal(15 * Megabyte, folder.Bytes);
        Assert.Empty(folder.Entries);
        Assert.Equal(5, folder.SmallCount);
    }

    [Fact]
    public void Birden_cok_adi_olan_dosya_bir_kez_sayilir()
    {
        string file = Sandbox.BigFile(At("b", "paket.dll"), 20);
        Sandbox.HardLink(At("a", "paket.dll"), file);
        Sandbox.HardLink(At("c", "paket.dll"), file);

        SpaceFolder root = Read().Root;

        Assert.Equal(20 * Megabyte, root.Bytes);
        Assert.Equal("a", Assert.Single(root.Entries).Name);
        Assert.Equal(3, root.Files);
    }

    /// <summary>Windows dosyalarının çoğunun bir adı da WinSxS klasöründedir. Orada sayılsalar depo olduğundan kat kat büyük görünürdü.</summary>
    [Fact]
    public void Windows_dosyasi_bilesen_deposunda_degil_asil_yerinde_sayilir()
    {
        string windows = _sandbox.Paths.Windows;
        string file = Sandbox.BigFile(Path.Combine(windows, "WinSxS", "amd64_sistem", "sistem.dll"), 20);
        Sandbox.HardLink(Path.Combine(windows, "zsistem", "sistem.dll"), file);

        SpaceFolder root = Read().Root;

        SpaceFolder folder = Folder(root, Path.GetRelativePath(_sandbox.Root, windows).Split('\\'));
        Assert.Equal("zsistem", Assert.Single(folder.Entries).Name);
    }

    /// <summary>Windows, dosya bir adıyla büyüyünce öteki adının listedeki boyutunu yenilemez.</summary>
    [Fact]
    public void Oteki_adiyla_buyuyen_dosya_gercek_boyutuyla_sayilir()
    {
        string file = Sandbox.File(At("b", "kayit.db"), 1);
        Sandbox.HardLink(At("a", "kayit.db"), file);
        using (var stream = new FileStream(file, FileMode.Open))
        {
            stream.SetLength(20 * Megabyte);
        }

        Assert.Equal(20 * Megabyte, Read().Root.Bytes);
    }

    [Fact]
    public void Baglantinin_ici_ikinci_kez_sayilmaz()
    {
        Sandbox.BigFile(At("Videolar", "film.mkv"), 20);
        Sandbox.Junction(At("Baglanti"), At("Videolar"));

        SpaceFolder root = Read().Root;

        Assert.Equal(20 * Megabyte, root.Bytes);
        Assert.Equal("Videolar", Assert.Single(root.Entries).Name);
    }

    /// <summary>İki sıkıştırma da görünen boyutu değiştirmez; diskte kaplanan yer ise çok daha azdır.</summary>
    [Theory]
    [InlineData("/c")]
    [InlineData("/c /exe:lzx")]
    public void Sikistirilmis_dosya_diskte_kapladigi_yerle_sayilir(string arguments)
    {
        string file = Sandbox.File(At("kayit", "gunluk.txt"), 12 * (int)Megabyte);
        using (Process compact = Process.Start(new ProcessStartInfo("compact.exe", $"{arguments} \"{file}\"")
        {
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        })!)
        {
            compact.StandardOutput.ReadToEnd();
            compact.WaitForExit();
            Assert.Equal(0, compact.ExitCode);
        }

        Assert.InRange(Read().Root.Bytes, 1, 2 * Megabyte);
    }

    [Fact]
    public void Icine_bakilamayan_klasor_sayilir_ve_soylenir()
    {
        Sandbox.BigFile(At("gizli", "veri.bin"), 20);
        Sandbox.BigFile(At("acik", "veri.bin"), 15);
        using IDisposable hidden = Sandbox.Hide(At("gizli"));

        SpaceMap map = Read(usedBytes: 100 * Megabyte);

        Assert.Equal(1, map.UnreadableFolders);
        Assert.Equal(15 * Megabyte, map.Root.Bytes);
        Assert.Equal(85 * Megabyte, map.HiddenBytes);
    }

    /// <summary>Doluluk, harita sürerken azalmış olabilir; eksi bir "görülemeyen yer" gösterilmez.</summary>
    [Fact]
    public void Gorulemeyen_yer_eksiye_dusmez()
    {
        Sandbox.BigFile(At("veri.bin"), 20);

        Assert.Equal(0, Read(usedBytes: Megabyte).HiddenBytes);
    }

    [Fact]
    public void Kok_okunamazsa_bos_harita_yerine_hata_verilir()
    {
        var missing = new DriveUsage(At("olmayan"), "Test", 0, 0);

        Assert.Throws<IOException>(() => SpaceMapper.Read(_sandbox.Paths, missing, null, CancellationToken.None));
    }

    [Fact]
    public void Durdurulunca_harita_cikmaz()
    {
        Sandbox.BigFile(At("veri.bin"), 20);
        using var stop = new CancellationTokenSource();
        stop.Cancel();

        Assert.Throws<OperationCanceledException>(() => Read(cancellation: stop.Token));
    }
}
