using System.Diagnostics;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;
using Tertemiz.Core.Text;

namespace Tertemiz.Core.Cleaning;

/// <summary>
/// Onaylanan planı uygular. Tarama ile onay arasında zaman geçtiği için her şeye silmeden hemen önce yeniden bakılır:
/// dosya değişmiş mi, geride kopyası kalıyor mu, program açık mı, konum korunuyor mu.
/// </summary>
public sealed class CleanupEngine
{
    private readonly PathGuard _guard;
    private readonly QuarantineStore _quarantine;
    private readonly SafeDeleter _deleter;
    private readonly Func<RunningProcesses> _running;
    private readonly Func<bool> _emptyBin;
    private readonly Func<string, int> _sendToBin;

    public CleanupEngine(PathGuard guard, QuarantineStore quarantine)
        : this(guard, quarantine, RunningProcesses.Capture, RecycleBin.Empty, RecycleBin.Send)
    {
    }

    /// <summary>Testler çalışan programları ve Geri Dönüşüm Kutusu'nu taklit eder.</summary>
    internal CleanupEngine(
        PathGuard guard, QuarantineStore quarantine, Func<RunningProcesses> running, Func<bool> emptyBin, Func<string, int> sendToBin)
    {
        _guard = guard;
        _quarantine = quarantine;
        _deleter = new SafeDeleter(guard);
        _running = running;
        _emptyBin = emptyBin;
        _sendToBin = sendToBin;
    }

    /// <param name="cancellation">Durdurulunca o an silinen dosya bitirilir, kalanlara dokunulmaz.</param>
    public Task<CleanupReport> RunAsync(
        CleanupPlan plan, IProgress<CleanupProgress>? progress = null, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return Task.Run(() => Run(plan, progress, cancellation), CancellationToken.None);
    }

    internal CleanupReport Run(CleanupPlan plan, IProgress<CleanupProgress>? progress = null, CancellationToken cancellation = default)
    {
        var clock = Stopwatch.StartNew();
        var outcomes = new List<CleanupOutcome>();
        var meter = new Meter(progress, plan.Items.Count);
        foreach (Finding finding in plan.Items)
        {
            if (cancellation.IsCancellationRequested)
            {
                break;
            }

            meter.Begin(finding.Title, outcomes.Count);
            outcomes.Add(Clean(finding, meter, cancellation));
        }

        // Durdurma isteği her şey bittikten sonra geldiyse yarıda kalan bir şey yoktur.
        bool wasStopped = cancellation.IsCancellationRequested
            && (outcomes.Count < plan.Items.Count || outcomes[^1].Status != CleanupStatus.Done);
        return new CleanupReport(outcomes, wasStopped, clock.Elapsed, DateTime.Now);
    }

    /// <summary>Boşalan yeri sayar ve ekrana en çok saniyede on kez haber verir: her dosyada yenilemek silmeyi yavaşlatırdı.</summary>
    private sealed class Meter(IProgress<CleanupProgress>? progress, int total)
    {
        private readonly Stopwatch _sinceReport = Stopwatch.StartNew();
        private string _title = "";
        private int _completed;
        private long _freed;
        private long _freedBefore;

        /// <summary>Şu anki bulguda boşalan yer.</summary>
        public long FreedByCurrent => Interlocked.Read(ref _freed) - _freedBefore;

        public void Begin(string title, int completed)
        {
            _title = title;
            _completed = completed;
            _freedBefore = Interlocked.Read(ref _freed);
            Report();
        }

        /// <summary>Birden çok iş parçacığından çağrılır.</summary>
        public void Add(long bytes)
        {
            Interlocked.Add(ref _freed, bytes);
            if (_sinceReport.ElapsedMilliseconds >= 100)
            {
                Report();
            }
        }

        private void Report()
        {
            _sinceReport.Restart();
            progress?.Report(new CleanupProgress(_title, _completed, total, Interlocked.Read(ref _freed)));
        }
    }

    private CleanupOutcome Clean(Finding finding, Meter meter, CancellationToken cancellation)
    {
        bool toQuarantine = finding.Method == RemovalMethod.Quarantine;
        try
        {
            return Describe(finding, toQuarantine
                ? _quarantine.Take(finding, DateTime.UtcNow, cancellation)
                : finding.Targets.Aggregate(
                    new DeletionSummary(), (total, target) => total.Add(Remove(target, meter.Add, cancellation))));
        }
        catch (Exception error) when (toQuarantine && error is IOException or UnauthorizedAccessException)
        {
            return new CleanupOutcome(
                finding, CleanupStatus.Failed, 0, "Karantinaya yazılamadı. Diskte boş yer olduğundan emin olup tekrar dene.");
        }
#pragma warning disable CA1031 // Bir bulgunun beklenmeyen hatası ötekilerin temizlenmesini durdurmasın; kullanıcı hangisinin kaldığını görür.
        catch (Exception error)
#pragma warning restore CA1031
        {
            Trace.TraceError($"{finding.Key}: {error}");
            return new CleanupOutcome(
                finding, CleanupStatus.Failed, meter.FreedByCurrent, "Beklenmeyen bir sorun çıktı, kalanına dokunulmadı.");
        }
    }

    private DeletionSummary Remove(CleanupTarget target, Action<long> onFreed, CancellationToken cancellation) => target switch
    {
        SweepTarget sweeps => Sweep(sweeps, onFreed, cancellation),
        RecycleBinTarget bin => EmptyBin(bin, onFreed),
        PathsTarget files => files.Items.Aggregate(
            new DeletionSummary(), (total, file) => total.Add(RemoveFile(file, files, onFreed, cancellation))),
        _ => throw new ArgumentException("Bu hedef yalnızca karantinaya alınabilir.", nameof(target)),
    };

    private DeletionSummary Sweep(SweepTarget target, Action<long> onFreed, CancellationToken cancellation)
    {
        if (target.BlockingProcesses.Count > 0)
        {
            RunningProcesses running = _running();
            if (target.BlockingProcesses.Any(running.IsRunning))
            {
                return new DeletionSummary { Refusal = "Program açık olduğu için atlandı. Kapatıp yeniden temizleyebilirsin." };
            }
        }

        return target.Sweeps.Aggregate(
            new DeletionSummary(),
            (total, measured) => total.Add(_deleter.Sweep(measured.Sweep, DateTime.UtcNow, onFreed, cancellation)));
    }

    private DeletionSummary EmptyBin(RecycleBinTarget target, Action<long> onFreed)
    {
        if (!_emptyBin())
        {
            return new DeletionSummary { Refusal = "Windows kutuyu boşaltamadı. Masaüstündeki Geri Dönüşüm Kutusu'ndan deneyebilirsin." };
        }

        onFreed(target.Bytes);
        return new DeletionSummary { FreedBytes = target.Bytes, Deleted = target.Items };
    }

    /// <summary>Kişisel bir dosyayı kutuya gönderir ya da (kutuya sığmadığı onaylandıysa) kalıcı siler.</summary>
    private DeletionSummary RemoveFile(ScopedPath file, PathsTarget target, Action<long> onFreed, CancellationToken cancellation)
    {
        if (cancellation.IsCancellationRequested)
        {
            return DeletionSummary.Stopped;
        }

        if (!Path.Exists(file.Path))
        {
            return new DeletionSummary();
        }

        string? problem = file.Stamp is { } stamp && !stamp.IsUnchanged() ? "Dosya taramadan sonra değişmiş, dokunulmadı."
            : target.SurvivingCopies.Count > 0 && !target.SurvivingCopies.Any(copy => copy.IsUnchanged()) ? "Geride başka kopyası kalmadığı için silinmedi."
            : null;
        if (problem is not null)
        {
            return new DeletionSummary { Refusal = problem };
        }

        if (target.Destination == RemovalMethod.Permanent)
        {
            // Kalıcı silme yalnızca tek dosya için; bütün bir klasör hiçbir zaman geri dönüşsüz silinmez.
            DeletionSummary deleted = Directory.Exists(file.Path)
                ? new DeletionSummary { Refusal = "Klasörler kalıcı silinmez." }
                : _deleter.DeleteFile(file.Path, file.ScopeRoot);
            onFreed(deleted.FreedBytes);
            return deleted;
        }

        return Recycle(file);
    }

    private DeletionSummary Recycle(ScopedPath file)
    {
        // Gerçek yol da aynı kurallardan geçer: üst klasörlerden biri bağlantı olabilir.
        string? finalPath = FileHandle.ResolveFinalPath(file.Path);
        string? finalRoot = FileHandle.ResolveFinalPath(file.ScopeRoot);
        if (finalPath is null || finalRoot is null)
        {
            return new DeletionSummary { Denied = 1 };
        }

        GuardResult verdict = _guard.CanRemove(file.Path, file.ScopeRoot);
        if (verdict.Allowed)
        {
            verdict = _guard.CanRemove(finalPath, finalRoot);
        }

        if (!verdict.Allowed)
        {
            return new DeletionSummary { Refusal = verdict.Reason };
        }

        int error = _sendToBin(file.Path);
        return error switch
        {
            Win32.ERROR_SUCCESS when !Path.Exists(file.Path) => new DeletionSummary { FreedBytes = file.Bytes, Deleted = 1 },
            Win32.ERROR_CANCELLED => new DeletionSummary { Refusal = "Vazgeçtiğin için dokunulmadı." },
            _ => new DeletionSummary { InUse = 1 },
        };
    }

    private static CleanupOutcome Describe(Finding finding, DeletionSummary summary)
    {
        var reasons = new List<string>();
        if (summary.Refusal is { } refusal)
        {
            reasons.Add(refusal);
        }

        if (summary.InUse > 0)
        {
            reasons.Add($"{Format.Number(summary.InUse)} öğe şu an kullanımda olduğu için kaldı.");
        }

        if (summary.Denied > 0)
        {
            reasons.Add($"{Format.Number(summary.Denied)} öğe için Windows izin vermedi.");
        }

        CleanupStatus status = reasons.Count == 0 ? CleanupStatus.Done
            : summary.Deleted > 0 ? CleanupStatus.Partial
            : summary.Refusal is not null || summary.InUse > 0 ? CleanupStatus.Skipped
            : CleanupStatus.Failed;
        return new CleanupOutcome(finding, status, summary.FreedBytes, reasons.Count == 0 ? null : string.Join(' ', reasons));
    }
}
