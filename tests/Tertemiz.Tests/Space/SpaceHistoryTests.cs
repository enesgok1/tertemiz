using Tertemiz.Core.Platform;
using Tertemiz.Core.Space;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Space;

public sealed class SpaceHistoryTests : IDisposable
{
    private const long Gigabyte = 1L << 30;

    private static readonly DateTime s_today = new(2026, 12, 24, 15, 0, 0, DateTimeKind.Local);

    private readonly Sandbox _sandbox = new();
    private readonly SpaceHistory _history;

    public SpaceHistoryTests() => _history = new SpaceHistory(_sandbox.Paths, isElevated: false);

    public void Dispose() => _sandbox.Dispose();

    /// <summary>Boyutu içindekilerin toplamı olan klasör. <paramref name="loose"/>: içinde tek tek görünmeyen küçük dosyalar.</summary>
    private static SpaceFolder Folder(string name, long loose, params SpaceFolder[] folders) =>
        new(name, loose + folders.Sum(folder => folder.Bytes), 1, folders, 0);

    private static SpaceMap Map(double daysAgo, params SpaceFolder[] folders) => Map(500 * Gigabyte, daysAgo, folders);

    private static SpaceMap Map(long totalBytes, double daysAgo, params SpaceFolder[] folders) =>
        new(new DriveUsage("C:", "Test", totalBytes, 0), Folder("C:", 0, folders), 0, s_today.AddDays(-daysAgo));

    private int? DaysToBaseline(SpaceMap map) =>
        _history.FindBaseline(map) is { } before ? (int)(map.MadeAt - before.MadeAt).TotalDays : null;

    private IReadOnlyList<FolderGrowth> Growth(SpaceMap before, SpaceMap now)
    {
        _history.Add(before);
        return SpaceHistory.FindGrowth(now, _history.FindBaseline(now)!);
    }

    [Fact]
    public void Ilk_haritanin_karsilastirilacagi_bir_sey_yok() => Assert.Null(_history.FindBaseline(Map(0)));

    /// <summary>Aynı gün iki kez bakan kullanıcıya "0 günde büyüdü" denmez.</summary>
    [Fact]
    public void Ayni_gunun_haritasiyla_karsilastirilmaz()
    {
        _history.Add(Map(0.2));

        Assert.Null(_history.FindBaseline(Map(0)));
    }

    [Fact]
    public void En_az_otuz_gunluklerin_en_yenisiyle_karsilastirilir()
    {
        foreach (int daysAgo in new[] { 70, 45, 33, 20, 5 })
        {
            _history.Add(Map(daysAgo));
        }

        Assert.Equal(33, DaysToBaseline(Map(0)));
    }

    [Fact]
    public void Otuz_gunluk_yoksa_en_eskisiyle_karsilastirilir()
    {
        _history.Add(Map(12));
        _history.Add(Map(3));

        Assert.Equal(12, DaysToBaseline(Map(0)));
    }

    /// <summary>Her gün harita çıkaran biri için dosya büyüyüp gitmesin.</summary>
    [Fact]
    public void Her_gun_harita_cikarilsa_da_haftada_biri_saklanir()
    {
        for (int daysAgo = 120; daysAgo > 0; daysAgo--)
        {
            _history.Add(Map(daysAgo));
        }

        string file = Assert.Single(Directory.GetFiles(_sandbox.Paths.AppHome));
        Assert.InRange(File.ReadAllText(file).Split("MadeAt").Length - 1, 5, 7);
        Assert.InRange(DaysToBaseline(Map(0))!.Value, 30, 37);
    }

    [Fact]
    public void Ayni_harfle_takilan_baska_diskle_karsilastirilmaz()
    {
        _history.Add(Map(500 * Gigabyte, 10));

        Assert.Null(_history.FindBaseline(Map(1000 * Gigabyte, 0)));
    }

    [Fact]
    public void Bozuk_kayit_yok_sayilir_ve_uzerine_yazilir()
    {
        Sandbox.TextFile(Path.Combine(_sandbox.Paths.AppHome, "harita-C.json"), "{ bozuk");

        Assert.Null(_history.FindBaseline(Map(0)));
        _history.Add(Map(3));
        Assert.Equal(3, DaysToBaseline(Map(0)));
    }

    /// <summary>Yönetici daha çok klasör görür; karşılaştırılsalar hiç büyümemiş klasör "büyüdü" görünürdü.</summary>
    [Fact]
    public void Yonetici_haritasi_normal_haritayla_karsilastirilmaz()
    {
        _history.Add(Map(10));
        var elevated = new SpaceHistory(_sandbox.Paths, isElevated: true);

        Assert.Null(elevated.FindBaseline(Map(0)));
        elevated.Add(Map(5));
        Assert.Equal(10, DaysToBaseline(Map(0)));
    }

    [Fact]
    public void Buyume_en_alttaki_nedeniyle_soylenir()
    {
        IReadOnlyList<FolderGrowth> growth = Growth(
            Map(10, Folder("Users", 0, Folder("ali", Gigabyte, Folder("Downloads", Gigabyte))), Folder("Games", 0, Folder("a", Gigabyte))),
            Map(0, Folder("Users", 0, Folder("ali", Gigabyte, Folder("Downloads", 9 * Gigabyte))), Folder("Games", 0, Folder("a", 4 * Gigabyte))));

        Assert.Equal([new FolderGrowth(@"Users\ali\Downloads", 8 * Gigabyte), new FolderGrowth(@"Games\a", 3 * Gigabyte)], growth);
    }

    /// <summary>Büyüme çok sayıda küçük klasöre dağılmışsa üst klasör söylenir; yoksa 8 GB'ın 7'si açıklanmadan kalırdı.</summary>
    [Fact]
    public void Dagilmis_buyumede_ust_klasor_soylenir()
    {
        IReadOnlyList<FolderGrowth> growth = Growth(
            Map(10, Folder("Users", Gigabyte, Folder("ali", Gigabyte))),
            Map(0, Folder("Users", 8 * Gigabyte, Folder("ali", 2 * Gigabyte))));

        Assert.Equal([new FolderGrowth("Users", 8 * Gigabyte)], growth);
    }

    [Fact]
    public void Yeni_gelen_klasorun_icine_girilmez()
    {
        IReadOnlyList<FolderGrowth> growth = Growth(
            Map(10, Folder("Games", Gigabyte)),
            Map(0, Folder("Games", Gigabyte, Folder("Yeni Oyun", 0, Folder("data", 80 * Gigabyte)))));

        Assert.Equal([new FolderGrowth(@"Games\Yeni Oyun", 80 * Gigabyte)], growth);
    }

    /// <summary>Biri temizlenirken öteki büyümüşse toplam değişmez; büyüyen yine söylenir.</summary>
    [Fact]
    public void Baska_yer_kuculse_de_buyuyen_soylenir()
    {
        IReadOnlyList<FolderGrowth> growth = Growth(
            Map(10, Folder("Users", 0, Folder("ali", 0, Folder("Videos", 20 * Gigabyte), Folder("Downloads", Gigabyte)))),
            Map(0, Folder("Users", 0, Folder("ali", 0, Folder("Videos", 2 * Gigabyte), Folder("Downloads", 6 * Gigabyte)))));

        Assert.Equal([new FolderGrowth(@"Users\ali\Downloads", 5 * Gigabyte)], growth);
    }

    [Fact]
    public void Kucuk_degisim_soylenmez()
    {
        IReadOnlyList<FolderGrowth> growth = Growth(
            Map(10, Folder("Users", Gigabyte)),
            Map(0, Folder("Users", Gigabyte + (SpaceHistory.Noticeable / 2))));

        Assert.Empty(growth);
    }
}
