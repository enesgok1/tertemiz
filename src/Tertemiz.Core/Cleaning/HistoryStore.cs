using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Storage;

namespace Tertemiz.Core.Cleaning;

/// <summary>Geçmişteki bir temizlikte kaldırılan tek şey.</summary>
public sealed record CleanedItem(string Title, FindingCategory Category, RemovalMethod Method, long Bytes);

/// <summary>Yapılmış bir temizlik.</summary>
public sealed record PastCleanup(DateTime CompletedAt, IReadOnlyList<CleanedItem> Items)
{
    public long BytesFor(RemovalMethod method) => Items.Where(item => item.Method == method).Sum(item => item.Bytes);
}

/// <summary>Bütün temizliklerin özeti ve sonuncuların dökümü.</summary>
/// <param name="TotalFreedBytes">İlk günden beri boşaltılan yer; dökümü silinmiş eski temizlikler de dahil.</param>
/// <param name="Recent">En yenisi başta.</param>
public sealed record CleanupHistory(long TotalFreedBytes, int TotalCleanups, IReadOnlyList<PastCleanup> Recent)
{
    public static CleanupHistory Empty { get; } = new(0, 0, []);
}

/// <summary>Temizlik geçmişi. Yalnızca bu bilgisayarda, uygulamanın kendi klasöründe durur.</summary>
public sealed class HistoryStore(KnownPaths paths)
{
    private const int Limit = 50;

    private readonly string _path = Path.Combine(paths.AppHome, "gecmis.json");

    public CleanupHistory Read() => JsonFile.Read(_path, CoreJson.Readable.CleanupHistory) ?? CleanupHistory.Empty;

    /// <summary>Temizliği geçmişe ekler. Hiçbir şey kaldırılmadıysa kayıt açılmaz.</summary>
    public CleanupHistory Add(CleanupReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        CleanupHistory history = Read();
        CleanedItem[] items =
        [
            .. report.Outcomes
                .Where(outcome => outcome.Status is CleanupStatus.Done or CleanupStatus.Partial)
                .Select(outcome => new CleanedItem(outcome.Finding.Title, outcome.Finding.Category, outcome.Finding.Method, outcome.Bytes)),
        ];
        if (items.Length == 0)
        {
            return history;
        }

        history = new CleanupHistory(
            history.TotalFreedBytes + report.FreedBytes,
            history.TotalCleanups + 1,
            [new PastCleanup(report.CompletedAt, items), .. history.Recent.Take(Limit - 1)]);
        JsonFile.Write(_path, history, CoreJson.Readable.CleanupHistory);
        return history;
    }

    /// <summary>Dökümü siler, toplamı bırakır.</summary>
    public CleanupHistory Clear()
    {
        CleanupHistory history = Read() with { Recent = [] };
        JsonFile.Write(_path, history, CoreJson.Readable.CleanupHistory);
        return history;
    }
}
