using Microsoft.Win32.SafeHandles;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Text;

namespace Tertemiz.Core.Safety;

/// <summary>Bir silme işleminin dökümü.</summary>
public sealed record DeletionSummary
{
    /// <summary>Kullanıcı durdurduğu için hiç başlanmamış iş.</summary>
    internal static DeletionSummary Stopped { get; } = new() { Refusal = "Durdurduğun için kalanına dokunulmadı." };

    /// <summary>Diskte gerçekten boşalan yer. Başka bir klasörde de adı olan (hard link) dosyalar yer açmaz, sayılmaz.</summary>
    public long FreedBytes { get; init; }

    public int Deleted { get; init; }

    /// <summary>Başka bir program açık tuttuğu için bırakılan dosyalar.</summary>
    public int InUse { get; init; }

    /// <summary>Windows izin vermediği için bırakılan dosyalar.</summary>
    public int Denied { get; init; }

    /// <summary>İşlem baştan yapılmadıysa (koruma kuralı, değişmiş dosya) nedeni.</summary>
    public string? Refusal { get; init; }

    public int Skipped => InUse + Denied;

    /// <summary>Kullanıcıya söylenecek: ne kaldı, neden. Hiçbir şey kalmadıysa null.</summary>
    public string? Problem
    {
        get
        {
            string?[] reasons =
            [
                Refusal,
                InUse == 0 ? null : $"{Format.Number(InUse)} öğe şu an kullanımda olduğu için kaldı.",
                Denied == 0 ? null : $"{Format.Number(Denied)} öğe için Windows izin vermedi.",
            ];
            string text = string.Join(' ', reasons.OfType<string>());
            return text.Length == 0 ? null : text;
        }
    }

    /// <summary>Birden çok parçası olan bir işin toplamı.</summary>
    public DeletionSummary Add(DeletionSummary other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return new DeletionSummary
        {
            FreedBytes = FreedBytes + other.FreedBytes,
            Deleted = Deleted + other.Deleted,
            InUse = InUse + other.InUse,
            Denied = Denied + other.Denied,
            Refusal = Refusal ?? other.Refusal,
        };
    }
}

/// <summary>Kalıcı silme. Her silme önce <see cref="PathGuard"/>'dan, sonra tutamaç üzerinden konum doğrulamasından geçer.</summary>
public sealed class SafeDeleter(PathGuard guard)
{
    /// <summary>Bu derinliğe kadar alt klasörler aynı anda silinir; daha derinde kazancı kalmaz.</summary>
    private const int ParallelDepth = 4;

    private static readonly int Workers = Math.Clamp(Environment.ProcessorCount / 2, 2, 8);

    /// <summary>Birden çok adı olan dosyaların adları sırayla silinir; nedeni <see cref="DeleteName"/> içinde.</summary>
    private static readonly Lock SharedFiles = new();

    /// <summary>Klasörün kendisini bırakıp tarife uyan içeriğini siler.</summary>
    /// <param name="onFreed">Her silinen dosyada boşalan bayt ile çağrılır (birden çok iş parçacığından).</param>
    /// <param name="cancellation">Durdurulunca hata verilmez; o ana kadar silinenler döner.</param>
    public DeletionSummary Sweep(
        FolderSweep sweep, DateTime nowUtc, Action<long>? onFreed = null, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(sweep);

        if (cancellation.IsCancellationRequested)
        {
            return DeletionSummary.Stopped;
        }

        if (File.Exists(sweep.Root))
        {
            DeletionSummary single = sweep.SingleFile(sweep.CutoffUtc(nowUtc)) is { } file
                ? DeleteFile(file.FullName, file.DirectoryName!)
                : new DeletionSummary();
            onFreed?.Invoke(single.FreedBytes);
            return single;
        }

        if (!Directory.Exists(sweep.Root))
        {
            return new DeletionSummary();
        }

        if (guard.CanSweep(sweep.Root) is { Allowed: false } verdict)
        {
            return new DeletionSummary { Refusal = verdict.Reason };
        }

        // Klasörün kendisi bir bağlantıysa gerçek yeri de aynı kurallardan geçmeli: Temp, Belgeler'e bağlanmış olabilir.
        if (FileHandle.ResolveFinalPath(sweep.Root) is not { } finalRoot)
        {
            return new DeletionSummary { Denied = 1 };
        }

        if (guard.CanSweepReal(sweep.Root, finalRoot) is { Allowed: false } finalVerdict)
        {
            return new DeletionSummary { Refusal = finalVerdict.Reason };
        }

        var counter = new Counter(onFreed);
        try
        {
            SweepFolder(finalRoot, new SweepRun(sweep, sweep.CutoffUtc(nowUtc), finalRoot, counter, cancellation), depth: 0);
            return counter.ToSummary();
        }
        catch (OperationCanceledException)
        {
            return counter.ToSummary().Add(DeletionSummary.Stopped);
        }
    }

    /// <summary>Tek dosyayı kalıcı siler.</summary>
    public DeletionSummary DeleteFile(string path, string scopeRoot)
    {
        if (guard.CanRemove(path, scopeRoot) is { Allowed: false } verdict)
        {
            return new DeletionSummary { Refusal = verdict.Reason };
        }

        return DeleteSingle(path, scopeRoot, guard);
    }

    /// <summary>
    /// Klasörü içiyle birlikte kalıcı siler. Koruma kuralına bakmaz: yalnızca karantinadaki klasörler ve
    /// başka diske kopyalanmış bir klasörün aslı için kullanılır.
    /// </summary>
    /// <param name="ownRoot">Silinenin içinde olması gereken klasör; dışına çıkılamaz.</param>
    internal static DeletionSummary DeleteTree(string folder, string ownRoot, CancellationToken cancellation = default)
    {
        if (PathGuard.Normalize(folder) is not { } target
            || PathGuard.Normalize(ownRoot) is not { } root
            || target.Length <= root.Length
            || !PathGuard.IsSameOrInside(target, root))
        {
            return new DeletionSummary { Refusal = "Klasör, izin verilen yerin dışında." };
        }

        if (!Directory.Exists(target))
        {
            return new DeletionSummary();
        }

        if (FileHandle.ResolveFinalPath(root) is not { } finalRoot)
        {
            return new DeletionSummary { Denied = 1 };
        }

        string relative = Path.GetRelativePath(root, target);
        string finalTarget = Path.Combine(finalRoot, relative);
        var counter = new Counter();
        SweepFolder(
            finalTarget, new SweepRun(new FolderSweep(finalTarget), DateTime.MaxValue, finalRoot, counter, cancellation), depth: 0);
        RemoveEntry(finalTarget, isDirectory: true, length: 0, finalRoot, counter);
        return counter.ToSummary();
    }

    /// <summary>Tek dosyayı siler; gerçek yerinin kökün içinde kaldığı her durumda doğrulanır.</summary>
    /// <param name="guard">Dosyanın gerçek yeri için son koruma kararı. Başka diske kopyalanmış dosyanın aslı silinirken gerekmez.</param>
    internal static DeletionSummary DeleteSingle(string path, string scopeRoot, PathGuard? guard = null)
    {
        long length;
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists)
            {
                return new DeletionSummary();
            }

            length = info.Length;
        }
        catch (IOException)
        {
            return new DeletionSummary { Denied = 1 };
        }

        if (FileHandle.ResolveFinalPath(scopeRoot) is not { } finalRoot)
        {
            return new DeletionSummary { Denied = 1 };
        }

        var counter = new Counter();
        RemoveEntry(path, isDirectory: false, length, finalRoot, counter, guard);
        return counter.ToSummary();
    }

    private sealed record SweepRun(
        FolderSweep Sweep, DateTime CutoffUtc, string FinalRoot, Counter Counter, CancellationToken Cancellation);

    private static void SweepFolder(string folder, SweepRun run, int depth)
    {
        // Liste baştan alınır: silerken gezilen klasörde giriş atlanmasın.
        List<WalkEntry> entries = Snapshot(folder);
        foreach (WalkEntry file in entries.Where(entry => !entry.IsDirectory))
        {
            run.Cancellation.ThrowIfCancellationRequested();
            if (run.Sweep.Matches(file.Name, file.NewestUtc, file.Attributes, run.CutoffUtc))
            {
                RemoveEntry(file.Path, isDirectory: false, file.Length, run.FinalRoot, run.Counter);
            }
        }

        List<WalkEntry> folders = [.. entries.Where(entry => entry.IsDirectory)];
        if (depth < ParallelDepth && folders.Count > 1)
        {
            Parallel.ForEach(
                folders,
                new ParallelOptions { MaxDegreeOfParallelism = Workers, CancellationToken = run.Cancellation },
                child => SweepChild(child, run, depth + 1));
        }
        else
        {
            folders.ForEach(child => SweepChild(child, run, depth + 1));
        }
    }

    private static void SweepChild(WalkEntry folder, SweepRun run, int depth)
    {
        run.Cancellation.ThrowIfCancellationRequested();
        if (!folder.IsLink && run.Sweep.Recurse)
        {
            SweepFolder(folder.Path, run, depth);
        }

        // Bağlantının içine girilmez; yalnızca bağlantının kendisi kaldırılır, gösterdiği klasör yerinde kalır.
        if (run.Sweep.RemovesFolders && folder.NewestUtc < run.CutoffUtc && (folder.IsLink || IsEmpty(folder.Path)))
        {
            RemoveEntry(folder.Path, isDirectory: true, length: 0, run.FinalRoot, run.Counter);
        }
    }

    private static List<WalkEntry> Snapshot(string folder)
    {
        try
        {
            return [.. DirectoryWalker.List(folder)];
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static bool IsEmpty(string folder)
    {
        try
        {
            return !Directory.EnumerateFileSystemEntries(folder).Any();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static void RemoveEntry(
        string path, bool isDirectory, long length, string finalRoot, Counter counter, PathGuard? guard = null)
    {
        using SafeFileHandle? handle = FileHandle.OpenForRemoval(path, exclusive: !isDirectory, out int error);
        if (handle is not null)
        {
            // Son kontrol: açılan şey gerçekten izin verilen klasörün içinde mi?
            string? finalPath = FileHandle.GetFinalPath(handle);
            if (finalPath is null || finalPath.Length <= finalRoot.Length || !PathGuard.IsSameOrInside(finalPath, finalRoot))
            {
                counter.AddDenied();
                return;
            }

            if (guard?.CanRemoveReal(path, finalPath, finalRoot) is { Allowed: false } verdict)
            {
                counter.Refuse(verdict.Reason);
                return;
            }

            error = !isDirectory && FileHandle.HasOtherNames(handle)
                ? DeleteName(handle, ref length)
                : FileHandle.Delete(handle);
        }

        switch (error)
        {
            case Win32.ERROR_SUCCESS:
                if (!isDirectory)
                {
                    counter.AddDeleted(length);
                }

                break;
            case Win32.ERROR_FILE_NOT_FOUND or Win32.ERROR_PATH_NOT_FOUND:
                break;
            case Win32.ERROR_SHARING_VIOLATION or Win32.ERROR_LOCK_VIOLATION or Win32.ERROR_USER_MAPPED_FILE:
                counter.AddInUse();
                break;
            case Win32.ERROR_DIR_NOT_EMPTY:
                break;
            default:
                // Boş klasörün kaldırılamaması kullanıcıyı ilgilendirmez, dosya kalmışsa sayılır.
                if (!isDirectory)
                {
                    counter.AddDenied();
                }

                break;
        }
    }

    /// <summary>
    /// Birden çok adı olan dosyanın (hard link) bir adını siler. Yer ancak son adla boşalır, ötekilerde
    /// <paramref name="length"/> sıfırlanır. Windows aynı dosyanın iki adını aynı anda açtırır: sıra olmasa iki iş
    /// parçacığı da "başka adı var" görür, boşalan yer hiç sayılmazdı.
    /// </summary>
    private static int DeleteName(SafeFileHandle handle, ref long length)
    {
        lock (SharedFiles)
        {
            if (FileHandle.HasOtherNames(handle))
            {
                length = 0;
            }

            return FileHandle.Delete(handle);
        }
    }

    /// <summary>Birden çok iş parçacığı aynı anda yazar.</summary>
    private sealed class Counter(Action<long>? onFreed = null)
    {
        private long _freedBytes;
        private int _deleted;
        private int _inUse;
        private int _denied;
        private string? _refusal;

        public void AddDeleted(long bytes)
        {
            Interlocked.Add(ref _freedBytes, bytes);
            Interlocked.Increment(ref _deleted);
            onFreed?.Invoke(bytes);
        }

        public void AddInUse() => Interlocked.Increment(ref _inUse);

        public void AddDenied() => Interlocked.Increment(ref _denied);

        public void Refuse(string? reason) => _refusal = reason;

        public DeletionSummary ToSummary() =>
            new() { FreedBytes = _freedBytes, Deleted = _deleted, InUse = _inUse, Denied = _denied, Refusal = _refusal };
    }
}
