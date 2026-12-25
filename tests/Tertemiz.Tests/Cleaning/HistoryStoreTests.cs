using Tertemiz.Core.Cleaning;
using Tertemiz.Core.Model;
using Tertemiz.Core.Safety;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Cleaning;

public sealed class HistoryStoreTests : IDisposable
{
    private readonly Sandbox _pc = new();
    private readonly HistoryStore _history;

    public HistoryStoreTests() => _history = new HistoryStore(_pc.Paths);

    public void Dispose() => _pc.Dispose();

    private string FilePath => Path.Combine(_pc.Paths.AppHome, "gecmis.json");

    private static CleanupReport Report(DateTime at, params (string Title, CleanupStatus Status, long Bytes)[] items) => new(
        [
            .. items.Select(item => new CleanupOutcome(
                new Finding
                {
                    Key = item.Title,
                    Category = FindingCategory.BrowserCache,
                    Title = item.Title,
                    About = "",
                    Reason = "",
                    Effect = "",
                    Risk = RiskLevel.Safe,
                    Targets = [new SweepTarget([new MeasuredSweep(new FolderSweep(@"C:\x"), item.Bytes, 1)])],
                },
                item.Status,
                item.Bytes,
                null)),
        ],
        WasStopped: false,
        TimeSpan.FromSeconds(1),
        at);

    [Fact]
    public void İlk_açılışta_geçmiş_boştur()
    {
        CleanupHistory history = _history.Read();

        Assert.Equal(0, history.TotalCleanups);
        Assert.Empty(history.Recent);
    }

    [Fact]
    public void Temizlik_kaydedilir_ve_aynen_okunur()
    {
        var at = new DateTime(2026, 12, 24, 13, 45, 0, DateTimeKind.Local);

        _history.Add(Report(at, ("Chrome önbelleği", CleanupStatus.Done, 700), ("Steam", CleanupStatus.Partial, 50), ("Discord", CleanupStatus.Skipped, 0)));

        CleanupHistory history = new HistoryStore(_pc.Paths).Read();
        Assert.Equal(750, history.TotalFreedBytes);
        Assert.Equal(1, history.TotalCleanups);
        PastCleanup cleanup = Assert.Single(history.Recent);
        Assert.Equal(at, cleanup.CompletedAt);
        Assert.Equal(["Chrome önbelleği", "Steam"], cleanup.Items.Select(item => item.Title));
        Assert.Equal(750, cleanup.BytesFor(RemovalMethod.Permanent));
        Assert.Equal(0, cleanup.BytesFor(RemovalMethod.Quarantine));
    }

    [Fact]
    public void Hiçbir_şey_silinmediyse_kayıt_açılmaz()
    {
        _history.Add(Report(DateTime.Now, ("Discord", CleanupStatus.Skipped, 0)));

        Assert.False(File.Exists(FilePath));
    }

    [Fact]
    public void Dökümde_son_elli_temizlik_kalır_toplam_eksilmez()
    {
        for (int i = 1; i <= 55; i++)
        {
            _history.Add(Report(DateTime.Now, ($"Temizlik {i}", CleanupStatus.Done, 10)));
        }

        CleanupHistory history = _history.Read();
        Assert.Equal(50, history.Recent.Count);
        Assert.Equal("Temizlik 55", history.Recent[0].Items[0].Title);
        Assert.Equal(55, history.TotalCleanups);
        Assert.Equal(550, history.TotalFreedBytes);
    }

    [Fact]
    public void Geçmiş_silinince_toplam_kalır()
    {
        _history.Add(Report(DateTime.Now, ("Chrome önbelleği", CleanupStatus.Done, 700)));

        _history.Clear();

        CleanupHistory history = _history.Read();
        Assert.Empty(history.Recent);
        Assert.Equal(700, history.TotalFreedBytes);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ yarım")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    public void Bozuk_dosya_uygulamayı_açılmaz_yapmaz(string content)
    {
        Sandbox.TextFile(FilePath, content);

        Assert.Empty(_history.Read().Recent);

        _history.Add(Report(DateTime.Now, ("Chrome önbelleği", CleanupStatus.Done, 700)));
        Assert.Equal(700, _history.Read().TotalFreedBytes);
    }
}
