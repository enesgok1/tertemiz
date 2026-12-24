using Tertemiz.Core.Cleaning;
using Tertemiz.Core.Model;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Shell;

/// <summary>Temizlik bitince gösterilen sonuç.</summary>
public sealed class CleanupSummary
{
    public CleanupSummary(CleanupReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        int quarantined = Count(report, RemovalMethod.Quarantine);
        int recycled = Count(report, RemovalMethod.RecycleBin);
        Title = report.WasStopped ? "Temizlik durduruldu"
            : quarantined + recycled + Count(report, RemovalMethod.Permanent) == 0 ? "Hiçbir şey silinmedi"
            : "Temizlik bitti";
        Freed = report.FreedBytes == 0 ? null : Format.Size(report.FreedBytes);
        Quarantined = Describe(quarantined, report.QuarantinedBytes);
        Recycled = Describe(recycled, report.RecycledBytes);
        Unfinished = report.Unfinished;
    }

    public string Title { get; }

    /// <summary>Diskte gerçekten boşalan yer; hiç boşalmadıysa null.</summary>
    public string? Freed { get; }

    /// <summary>Karantinaya giden, ör. "3 öğe, 1,2 GB"; yoksa null.</summary>
    public string? Quarantined { get; }

    /// <summary>Geri Dönüşüm Kutusu'na giden; yoksa null.</summary>
    public string? Recycled { get; }

    /// <summary>Kalanlar ve nedenleri.</summary>
    public IReadOnlyList<CleanupOutcome> Unfinished { get; }

    private static int Count(CleanupReport report, RemovalMethod method) => report.Outcomes.Count(
        outcome => outcome.Finding.Method == method && outcome.Status is CleanupStatus.Done or CleanupStatus.Partial);

    private static string? Describe(int items, long bytes) => items == 0 ? null
        : bytes == 0 ? $"{Format.Number(items)} öğe"
        : $"{Format.Number(items)} öğe, {Format.Size(bytes)}";
}
