using Tertemiz.Core.Model;
using Tertemiz.Core.Safety;

namespace Tertemiz.Core.Scanning;

/// <summary>
/// Farklı taramaların aynı şeyi iki kez önermesini ve iki kez saymasını önler. Öncelik ekrandaki sıradadır:
/// hile olarak bulunan klasör ayrıca "eski kalıntı", onun hizmeti ayrıca "bozuk kayıt" diye gösterilmez.
/// </summary>
internal static class FindingMerger
{
    public static List<Finding> Merge(IEnumerable<Finding> findings, DateTime nowUtc, CancellationToken cancellation = default)
    {
        List<Finding> ordered = [.. findings.OrderBy(finding => finding.Category).ThenByDescending(finding => finding.Size)];
        var claimed = new List<ScopedPath>();
        var records = new HashSet<CleanupTarget>();
        var pathsMerged = new List<Finding>();
        foreach (Finding finding in ordered)
        {
            Finding? rest = WithTargets(finding, target => target switch
            {
                PathsTarget paths => Trim(paths, claimed),
                SweepTarget => target,
                _ => records.Add(target) ? target : null,
            });
            if (rest is { } trimmed)
            {
                pathsMerged.Add(trimmed);
                claimed.AddRange(trimmed.Targets.OfType<PathsTarget>().SelectMany(target => target.Items));
            }
        }

        // Tarifler en sonda: bir kalıntı klasörünün içindeki günlük klasörü yalnızca kalıntının boyutunda sayılsın.
        var merged = new List<Finding>();
        foreach (Finding finding in pathsMerged)
        {
            cancellation.ThrowIfCancellationRequested();
            if (WithTargets(finding, target => target is SweepTarget sweeps ? Trim(sweeps, claimed, nowUtc) : target) is { } trimmed)
            {
                merged.Add(trimmed);
            }
        }

        return merged;
    }

    /// <summary>Hedefleri dönüştürür. Hiç hedef kalmadıysa bulgu düşer (null).</summary>
    private static Finding? WithTargets(Finding finding, Func<CleanupTarget, CleanupTarget?> transform)
    {
        List<CleanupTarget> targets = [.. finding.Targets.Select(transform).OfType<CleanupTarget>()];
        return targets.Count == 0 ? null : finding with { Targets = targets };
    }

    private static PathsTarget? Trim(PathsTarget target, List<ScopedPath> claimed)
    {
        var items = new List<ScopedPath>();
        foreach (ScopedPath item in target.Items)
        {
            if (claimed.Exists(owner => PathGuard.IsSameOrInside(item.Path, owner.Path)))
            {
                continue;
            }

            long inside = claimed.Where(owner => PathGuard.IsSameOrInside(owner.Path, item.Path)).Sum(owner => owner.Bytes);
            items.Add(inside == 0 ? item : item with { Bytes = Math.Max(0, item.Bytes - inside) });
        }

        return items.Count == 0 ? null : target with { Items = items };
    }

    private static SweepTarget? Trim(SweepTarget target, List<ScopedPath> claimed, DateTime nowUtc)
    {
        var sweeps = new List<MeasuredSweep>();
        foreach (MeasuredSweep measured in target.Sweeps)
        {
            string root = measured.Sweep.Root;
            if (claimed.Exists(owner => PathGuard.IsSameOrInside(root, owner.Path)))
            {
                continue;
            }

            MeasuredSweep rest = measured;
            foreach (ScopedPath owner in claimed.Where(owner => PathGuard.IsSameOrInside(owner.Path, root)))
            {
                FolderMeasure overlap = (measured.Sweep with { Root = owner.Path }).Measure(nowUtc);
                rest = rest with { Bytes = Math.Max(0, rest.Bytes - overlap.Bytes), Files = Math.Max(0, rest.Files - overlap.Files) };
            }

            if (rest.Files > 0)
            {
                sweeps.Add(rest);
            }
        }

        return sweeps.Count == 0 ? null : target with { Sweeps = sweeps };
    }
}
