using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Text;

namespace Tertemiz.Core.Scanning.Personal;

/// <summary>Geri Dönüşüm Kutusu'nun kapladığı yer.</summary>
public sealed class RecycleBinScanner : IScanner
{
    private const long MinimumBytes = 1024 * 1024;

    private readonly Func<(long Bytes, long Items)> _measure;

    public RecycleBinScanner()
        : this(RecycleBin.Measure)
    {
    }

    internal RecycleBinScanner(Func<(long Bytes, long Items)> measure) => _measure = measure;

    public string Activity => "Geri Dönüşüm Kutusu ölçülüyor";

    public IEnumerable<Finding> Scan(ScanContext context, CancellationToken cancellation)
    {
        (long bytes, long items) = _measure();
        if (bytes < MinimumBytes)
        {
            yield break;
        }

        yield return new Finding
        {
            Key = "kutu",
            Category = FindingCategory.RecycleBin,
            Title = "Geri Dönüşüm Kutusu",
            About = "Sildiğin dosyaların, geri almak istersen diye beklediği yer.",
            Reason = $"Daha önce sildiğin {Format.Number(items)} öğe burada duruyor ve yer kaplamaya devam ediyor.",
            Effect = "Kutu boşalır ve kapladığı yer açılır.",
            Warning = "Boşaltınca bu dosyalar geri getirilemez.",
            Risk = RiskLevel.Review,
            Targets = [new RecycleBinTarget(bytes, (int)Math.Min(items, int.MaxValue))],
        };
    }
}
