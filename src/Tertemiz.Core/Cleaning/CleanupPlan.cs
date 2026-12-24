using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;

namespace Tertemiz.Core.Cleaning;

/// <summary>
/// Seçilenlerin nasıl silineceği. Onay ekranı bu planı gösterir, motor aynı planı uygular: kullanıcının
/// onayladığından başka bir şey yapılmaz.
/// </summary>
public sealed class CleanupPlan
{
    private CleanupPlan(IReadOnlyList<Finding> items, IReadOnlyList<Finding> needsAdmin, IReadOnlyList<Finding> tooBigForBin)
    {
        Items = items;
        NeedsAdmin = needsAdmin;
        TooBigForBin = tooBigForBin;
    }

    /// <summary>Uygulanacaklar, uygulanma sırasıyla.</summary>
    public IReadOnlyList<Finding> Items { get; }

    /// <summary>Yönetici izni gerektirdiği için bu çalıştırmada atlanacaklar.</summary>
    public IReadOnlyList<Finding> NeedsAdmin { get; }

    /// <summary><see cref="Items"/> içinden, Geri Dönüşüm Kutusu'na sığmadığı için kalıcı silinecek kişisel dosyalar.</summary>
    public IReadOnlyList<Finding> TooBigForBin { get; }

    public IReadOnlyList<Finding> For(RemovalMethod method) => [.. Items.Where(item => item.Method == method)];

    public static CleanupPlan Create(IEnumerable<Finding> selected, bool isElevated) =>
        Create(selected, isElevated, RecycleBin.CheckFit);

    internal static CleanupPlan Create(
        IEnumerable<Finding> selected, bool isElevated, Func<string, long, RecycleBinFit> checkFit)
    {
        ILookup<bool, Finding> byAccess = selected.ToLookup(finding => isElevated || !finding.RequiresAdmin);
        var tooBig = new List<Finding>();
        var binned = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        var items = new List<Finding>();

        // Kutu önce boşaltılır; yoksa bu temizlikte kutuya giden dosyalar da hemen ardından kalıcı silinirdi.
        // Kutuya küçük dosyalar önce girer: sığmayan çıkacaksa en az sayıda dosya kalıcı silinsin.
        foreach (Finding finding in byAccess[true]
            .OrderBy(finding => !finding.Targets.Any(target => target is RecycleBinTarget))
            .ThenBy(finding => finding.Method == RemovalMethod.RecycleBin ? finding.Size : 0))
        {
            if (finding.Method != RemovalMethod.RecycleBin || Fits(finding, binned, checkFit))
            {
                items.Add(finding);
                continue;
            }

            Finding permanent = finding with
            {
                Targets = [.. finding.Targets.Select(target => target is PathsTarget paths ? paths with { Destination = RemovalMethod.Permanent } : target)],
            };
            tooBig.Add(permanent);
            items.Add(permanent);
        }

        return new CleanupPlan(items, [.. byAccess[false]], tooBig);
    }

    /// <summary>
    /// Kutu dolunca Windows en eski dosyaları sormadan kalıcı siler. Bu yüzden her disk için bu temizlikte kutuya
    /// gidenlerin toplamına bakılır; "geri alabilirsin" denilen dosya gerçekten geri alınabilsin.
    /// </summary>
    private static bool Fits(Finding finding, Dictionary<string, long> binned, Func<string, long, RecycleBinFit> checkFit)
    {
        ScopedPath[] files = [.. finding.Targets.OfType<PathsTarget>().SelectMany(target => target.Items)];
        var totals = new Dictionary<string, long>(binned, StringComparer.OrdinalIgnoreCase);
        foreach (ScopedPath file in files)
        {
            string drive = Path.GetPathRoot(file.Path) ?? "";
            totals[drive] = totals.GetValueOrDefault(drive) + file.Bytes;
            if (checkFit(file.Path, totals[drive]) != RecycleBinFit.Fits)
            {
                return false;
            }
        }

        foreach ((string drive, long total) in totals)
        {
            binned[drive] = total;
        }

        return true;
    }
}
