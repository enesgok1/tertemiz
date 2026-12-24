using System.Diagnostics;
using Tertemiz.Core.Inventory;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;

namespace Tertemiz.Core.Scanning;

/// <summary>Tarama sürerken ekranda gösterilen durum.</summary>
/// <param name="Activity">Şu an yapılan iş.</param>
/// <param name="Completed">Biten bölüm sayısı.</param>
public sealed record ScanProgress(string Activity, int Completed, int Total, long FoundBytes, int FoundCount)
{
    public double Ratio => Total == 0 ? 0 : (double)Completed / Total;
}

/// <summary>Biten taramanın sonucu.</summary>
/// <param name="FailedActivities">Hata yüzünden tamamlanamayan bölümler; kullanıcıya açıkça söylenir.</param>
public sealed record ScanResult(
    IReadOnlyList<Finding> Findings, IReadOnlyList<string> FailedActivities, TimeSpan Duration, DateTime CompletedAt);

/// <summary>Bütün tarayıcıları çalıştırıp sonuçları birleştirir. Hiçbir dosyayı değiştirmez.</summary>
public sealed class ScanEngine(KnownPaths paths, PathGuard guard, IReadOnlyList<IScanner> scanners)
{
    /// <summary>Diski boğmadan hız kazandıran eşzamanlı bölüm sayısı.</summary>
    private const int Parallelism = 4;

    /// <summary>Kurulu programların okunması da bir bölüm sayılır.</summary>
    private int StepCount => scanners.Count + 1;

    public Task<ScanResult> RunAsync(
        ScanOptions options, IProgress<ScanProgress>? progress = null, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        return Task.Run(
            () =>
            {
                progress?.Report(new ScanProgress("Kurulu programlar okunuyor", 0, StepCount, 0, 0));
                InventorySources sources = InventorySources.Read(paths, cancellation);
                var inventory = new SystemInventory(paths, sources, options.Removed?.Folder, cancellation);
                return Run(new ScanContext(paths, inventory, DateTime.UtcNow, options), progress, cancellation);
            },
            cancellation);
    }

    internal ScanResult Run(ScanContext context, IProgress<ScanProgress>? progress = null, CancellationToken cancellation = default)
    {
        var clock = Stopwatch.StartNew();
        var found = new List<Finding>();
        var failed = new List<string>();
        var active = new List<string>();
        int completed = 1;
        var gate = new Lock();

        void Report()
        {
            string activity = active.Count > 0 ? active[0] : "Sonuçlar hazırlanıyor";
            progress?.Report(new ScanProgress(activity, completed, StepCount, found.Sum(finding => finding.Size), found.Count));
        }

        Parallel.ForEach(
            scanners,
            new ParallelOptions { MaxDegreeOfParallelism = Parallelism, CancellationToken = cancellation },
            scanner =>
            {
                lock (gate)
                {
                    active.Add(scanner.Activity);
                    Report();
                }

                List<Finding> results = [];
                bool succeeded = false;
                try
                {
                    results = [.. scanner.Scan(context, cancellation)];
                    succeeded = true;
                }
#pragma warning disable CA1031 // Bir bölümün beklenmeyen hatası öteki bölümlerin sonucunu götürmesin; hangi bölümün eksik kaldığı kullanıcıya söylenir.
                catch (Exception error) when (!cancellation.IsCancellationRequested)
#pragma warning restore CA1031
                {
                    Trace.TraceError($"{scanner.Activity}: {error}");
                }

                lock (gate)
                {
                    active.Remove(scanner.Activity);
                    found.AddRange(results);
                    completed++;
                    if (!succeeded)
                    {
                        failed.Add(scanner.Activity);
                    }

                    Report();
                }
            });

        IEnumerable<Finding> allowed = found
            .Where(finding => !context.Options.IgnoredKeys.Contains(finding.Key))
            .Where(IsAllowed)
            .DistinctBy(finding => finding.Key);
        return new ScanResult(
            FindingMerger.Merge(allowed, context.NowUtc, cancellation), failed, clock.Elapsed, DateTime.Now);
    }

    /// <summary>Koruma kuralının reddedeceği bir şey kullanıcıya hiç önerilmez.</summary>
    private bool IsAllowed(Finding finding) => finding.Targets.All(target => target switch
    {
        SweepTarget sweeps => sweeps.Sweeps.All(measured => IsSweepAllowed(measured.Sweep.Root)),
        PathsTarget items => items.Items.All(item => guard.CanRemove(item.Path, item.ScopeRoot).Allowed),
        RecycleBinTarget => true,
        _ => RegistryGuard.Windows.CanRemove(target).Allowed,
    });

    private bool IsSweepAllowed(string root) =>
        guard.CanSweep(root).Allowed
        // Tek dosyalık tarif (MEMORY.DMP) klasör gibi süpürülmez, dosya olarak silinir.
        || (File.Exists(root) && guard.CanRemove(root, Path.GetDirectoryName(root)!).Allowed);
}
