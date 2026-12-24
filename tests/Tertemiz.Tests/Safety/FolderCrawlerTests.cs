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
