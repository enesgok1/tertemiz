using System.IO.Enumeration;
using Tertemiz.Core.Safety;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Safety;

public sealed class FolderCrawlerTests : IDisposable
{
    private readonly Sandbox _sandbox = new();

    public void Dispose() => _sandbox.Dispose();

    /// <summary>Yardımcı iş parçacıklarının devreye girdiği, 64 klasörden büyük bir ağaç kurar.</summary>
    private string BigTree(int folders)
    {
        string root = Path.Combine(_sandbox.Paths.LocalAppData, "agac");
        for (int i = 0; i < folders; i++)
        {
            Sandbox.File(Path.Combine(root, $"a{i % 7}", $"b{i % 31}", $"c{i}", "x.bin"), 1 + i, ageDays: 1 + (i % 10));
        }

        return root;
    }

    [Fact]
    public void Buyuk_agacta_her_dosya_bir_kez_sayilir()
    {
        string root = BigTree(400);

        FolderMeasure measure = DirectoryWalker.Measure(root);

        Assert.Equal(400, measure.Files);
        Assert.Equal(Enumerable.Range(0, 400).Sum(i => 1 + i), measure.Bytes);
        Assert.Equal(Sandbox.Now.AddDays(-1).ToLocalTime(), measure.Newest!.Value, TimeSpan.FromSeconds(2));
    }

    [Fact]
    public void Baglantinin_ici_olcume_girmez()
    {
        string root = BigTree(100);
        Sandbox.File(Path.Combine(_sandbox.Paths.Videos, "film.mp4"), 100_000);
        Sandbox.Junction(Path.Combine(root, "tuzak"), _sandbox.Paths.Videos);

        Assert.Equal(100, DirectoryWalker.Measure(root).Files);
    }

    /// <summary>uv önbelleği böyledir: tek paket onlarca ortama bağlanır. Her ad ayrı sayılınca 10 GB yer 56 GB görünüyordu.</summary>
    [Fact]
    public void Ayni_dosyanin_oteki_adlari_boyuta_eklenmez()
    {
        string root = Path.Combine(_sandbox.Paths.LocalAppData, "uv", "cache");
        string package = Sandbox.File(Path.Combine(root, "archive-v0", "a1", "torch.pyd"), 5000);
        Sandbox.HardLink(Path.Combine(root, "environments-v2", "b1", "torch.pyd"), package);
        Sandbox.HardLink(Path.Combine(root, "environments-v2", "b2", "torch.pyd"), package);
        Sandbox.File(Path.Combine(root, "archive-v0", "a2", "torch.pyd"), 5000);

        FolderMeasure measure = DirectoryWalker.Measure(root);

        Assert.Equal(10_000, measure.Bytes);
        Assert.Equal(4, measure.Files);
    }

    [Fact]
    public void Kalabalik_tek_klasorde_hicbir_dosya_atlanmaz()
    {
        string root = Path.Combine(_sandbox.Paths.LocalAppData, "kalabalik");
        for (int i = 0; i < 1200; i++)
        {
            Sandbox.File(Path.Combine(root, $"okuma arabelleğine tek seferde sığmayan uzunca bir dosya adı {i}.tmp"), 1 + (i % 9));
        }

        FolderMeasure measure = DirectoryWalker.Measure(root);

        Assert.Equal(1200, measure.Files);
        Assert.Equal(Enumerable.Range(0, 1200).Sum(i => 1 + (i % 9)), measure.Bytes);
    }

    [Fact]
    public void Cok_uzun_yoldaki_dosya_da_olculur()
    {
        string root = Path.Combine(_sandbox.Paths.LocalAppData, "derin");
        string folder = Path.Combine([root, .. Enumerable.Range(0, 12).Select(i => $"otuz harfi geçen klasör adı {i:000}")]);
        Assert.True(folder.Length > 300);
        Sandbox.File(Path.Combine(folder, "dip.bin"), 640);

        Assert.Equal(640, DirectoryWalker.Measure(root).Bytes);
    }

    [Fact]
    public void Tarihi_bozuk_dosya_yeni_sayilir()
    {
        string root = Path.Combine(_sandbox.Paths.LocalAppData, "bozuk");
        Sandbox.BreakDates(Sandbox.File(Path.Combine(root, "bozuk.tmp"), 700));
        Sandbox.File(Path.Combine(root, "eski.tmp"), 30, ageDays: 40);

        Assert.Equal(730, DirectoryWalker.Measure(root).Bytes);
        Assert.Equal(30, new FolderSweep(root) { MinimumAge = TimeSpan.FromDays(7) }.Measure(Sandbox.Now).Bytes);
    }

    [Fact]
    public void Acilamayan_klasor_bos_gelir()
    {
        using var listing = new FolderListing(Path.Combine(_sandbox.Root, "yok"));

        Assert.False(listing.MoveNext());
    }

    [Fact]
    public void Alt_klasorlere_girmeyen_tarif_yalnizca_ustteki_dosyayi_olcer()
    {
        string root = BigTree(100);
        Sandbox.File(Path.Combine(root, "ust.bin"), 77);

        FolderMeasure measure = new FolderSweep(root) { Recurse = false }.Measure(Sandbox.Now);

        Assert.Equal(1, measure.Files);
        Assert.Equal(77, measure.Bytes);
    }

    [Fact]
    public void Iptal_edilince_buyuk_agacta_da_durur()
    {
        string root = BigTree(200);
        using var source = new CancellationTokenSource();
        source.Cancel();

        Assert.ThrowsAny<OperationCanceledException>(() => DirectoryWalker.Measure(root, source.Token));
    }

    [Fact]
    public async Task Tek_dosyadaki_beklenmeyen_hata_taramayi_kilitlemez()
    {
        string root = BigTree(400);
        int seen = 0;

        Task crawl = Task.Run(() => FolderCrawler.Crawl<object>(
            [root],
            recurse: true,
            enter: null,
            (ref FileSystemEntry _, object _) =>
            {
                // İlk 64 klasörden sonra: yardımcılar çalışmaya başlamış olsun.
                if (Interlocked.Increment(ref seen) == 300)
                {
                    throw new InvalidOperationException("deneme");
                }
            },
            CancellationToken.None));

        Assert.Same(crawl, await Task.WhenAny(crawl, Task.Delay(TimeSpan.FromSeconds(10))));
        await Assert.ThrowsAnyAsync<Exception>(() => crawl);
    }
}
