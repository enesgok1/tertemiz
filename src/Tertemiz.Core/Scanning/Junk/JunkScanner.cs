using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;

namespace Tertemiz.Core.Scanning.Junk;

/// <summary>Bilinen gereksiz dosya kaynaklarını ölçer.</summary>
public sealed class JunkScanner : IScanner
{
    /// <summary>Bundan küçük kaynaklar listeyi kalabalıklaştırmasın diye gösterilmez.</summary>
    private const long MinimumBytes = 1024 * 1024;

    public string Activity => "Gereksiz dosyalar ölçülüyor";

    public IEnumerable<Finding> Scan(ScanContext context, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(context);
        KnownPaths paths = context.Paths;
        IEnumerable<JunkRule> rules =
        [
            .. WindowsJunk.Rules(paths),
            .. BrowserJunk.Rules(paths),
            .. AppJunk.Rules(paths, context.Inventory),
            .. DeveloperJunk.Rules(paths),
        ];

        return rules.AsParallel().AsOrdered().WithCancellation(cancellation)
            .Select(rule => Evaluate(rule, context, cancellation))
            .OfType<Finding>()
            .ToList();
    }

    private static Finding? Evaluate(JunkRule rule, ScanContext context, CancellationToken cancellation)
    {
        var active = new List<MeasuredSweep>();
        DateTime? newest = null;
        foreach (FolderSweep sweep in rule.Sweeps)
        {
            FolderMeasure measure = sweep.Measure(context.NowUtc, cancellation);
            if (measure.Files == 0)
            {
                continue;
            }

            active.Add(new MeasuredSweep(sweep, measure.Bytes, measure.Files));
            newest = newest is null || measure.Newest > newest ? measure.Newest : newest;
        }

        var target = new SweepTarget(active) { BlockingProcesses = rule.BlockingProcesses };
        if (target.Size < MinimumBytes)
        {
            return null;
        }

        string? running = rule.BlockingProcesses.FirstOrDefault(context.Inventory.Sources.Processes.IsRunning);
        return new Finding
        {
            Key = "cop:" + rule.Id,
            Category = rule.Category,
            Title = rule.Title,
            Reason = rule.Reason,
            Location = LocationText.Describe([.. active.Select(measured => measured.Sweep.Root)]),
            LastActivity = newest,
            Risk = rule.Risk,
            Warning = running is null ? rule.Warning : "Program şu an açık. Temizlemeden önce kapat.",
            Recommended = rule.Recommended,
            RequiresAdmin = rule.RequiresAdmin,
            Targets = [target],
        };
    }
}
