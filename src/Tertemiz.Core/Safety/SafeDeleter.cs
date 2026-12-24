using Microsoft.Win32.SafeHandles;
using Tertemiz.Core.Platform;

namespace Tertemiz.Core.Safety;

/// <summary>Bir silme işleminin dökümü.</summary>
public sealed record DeletionSummary
{
    public long FreedBytes { get; init; }

    public int Deleted { get; init; }

    /// <summary>Başka bir program açık tuttuğu için bırakılan dosyalar.</summary>
    public int InUse { get; init; }

    /// <summary>Windows izin vermediği için bırakılan dosyalar.</summary>
    public int Denied { get; init; }

    /// <summary>Koruma kuralı işlemi baştan durdurduysa nedeni.</summary>
    public string? Refusal { get; init; }

    public int Skipped => InUse + Denied;
}

/// <summary>Kalıcı silme. Her silme önce <see cref="PathGuard"/>'dan, sonra tutamaç üzerinden konum doğrulamasından geçer.</summary>
public sealed class SafeDeleter(PathGuard guard)
{
    /// <summary>Klasörün kendisini bırakıp tarife uyan içeriğini siler.</summary>
    public DeletionSummary Sweep(FolderSweep sweep, DateTime nowUtc, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(sweep);

        // Tarif tek bir dosyayı da gösterebilir (ör. C:\Windows\MEMORY.DMP).
        if (File.Exists(sweep.Root))
        {
            return DeleteFile(sweep.Root, Path.GetDirectoryName(sweep.Root)!);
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

        if (guard.CanSweep(finalRoot) is { Allowed: false } finalVerdict)
        {
            return new DeletionSummary { Refusal = finalVerdict.Reason };
        }

        var counter = new Counter();
        SweepFolder(finalRoot, sweep, sweep.CutoffUtc(nowUtc), finalRoot, counter, cancellation);
        return counter.ToSummary();
    }

    /// <summary>Tek dosyayı kalıcı siler.</summary>
    public DeletionSummary DeleteFile(string path, string scopeRoot)
    {
        if (guard.CanRemove(path, scopeRoot) is { Allowed: false } verdict)
        {
            return new DeletionSummary { Refusal = verdict.Reason };
        }

        return DeleteVerified(path, scopeRoot);
    }

    /// <summary>
    /// Tertemiz'in kendi klasöründeki (karantina) bir klasörü içiyle birlikte kalıcı siler.
    /// Genel koruma bu klasörü yasakladığı için izin verilen kök burada açıkça verilir.
    /// </summary>
    internal static DeletionSummary DeleteOwnFolder(string folder, string ownRoot, CancellationToken cancellation = default)
    {
        if (PathGuard.Normalize(folder) is not { } target
            || PathGuard.Normalize(ownRoot) is not { } root
            || target.Length <= root.Length
            || !PathGuard.IsSameOrInside(target, root))
        {
            return new DeletionSummary { Refusal = "Klasör karantinanın dışında." };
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
        SweepFolder(finalTarget, new FolderSweep(finalTarget), DateTime.MaxValue, finalRoot, counter, cancellation);
        RemoveEntry(finalTarget, isDirectory: true, length: 0, finalRoot, counter);
        return counter.ToSummary();
    }

    private static DeletionSummary DeleteVerified(string path, string scopeRoot)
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
        RemoveEntry(path, isDirectory: false, length, finalRoot, counter);
        return counter.ToSummary();
    }

    private static void SweepFolder(
        string folder, FolderSweep sweep, DateTime cutoffUtc, string finalRoot, Counter counter, CancellationToken cancellation)
    {
        // Liste baştan alınır: silerken gezilen klasörde giriş atlanmasın.
        foreach (WalkEntry entry in Snapshot(folder))
        {
            cancellation.ThrowIfCancellationRequested();

            if (entry.IsDirectory)
            {
                if (!entry.IsLink && sweep.Recurse)
                {
                    SweepFolder(entry.Path, sweep, cutoffUtc, finalRoot, counter, cancellation);
                }

                // Bağlantının içine girilmez; yalnızca bağlantının kendisi kaldırılır, gösterdiği klasör yerinde kalır.
                if (sweep.RemovesFolders && entry.NewestUtc < cutoffUtc && (entry.IsLink || IsEmpty(entry.Path)))
                {
                    RemoveEntry(entry.Path, isDirectory: true, length: 0, finalRoot, counter);
                }
            }
            else if (sweep.Matches(entry.Name, entry.NewestUtc, entry.Attributes, cutoffUtc))
            {
                RemoveEntry(entry.Path, isDirectory: false, entry.Length, finalRoot, counter);
            }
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

    private static void RemoveEntry(string path, bool isDirectory, long length, string finalRoot, Counter counter)
    {
        using SafeFileHandle? handle = FileHandle.OpenForRemoval(path, exclusive: !isDirectory, out int error);
        if (handle is not null)
        {
            // Son kontrol: açılan şey gerçekten izin verilen klasörün içinde mi?
            string? finalPath = FileHandle.GetFinalPath(handle);
            if (finalPath is null || finalPath.Length <= finalRoot.Length || !PathGuard.IsSameOrInside(finalPath, finalRoot))
            {
                counter.Denied++;
                return;
            }

            error = FileHandle.Delete(handle);
        }

        switch (error)
        {
            case Win32.ERROR_SUCCESS:
                counter.FreedBytes += length;
                counter.Deleted += isDirectory ? 0 : 1;
                break;
            case Win32.ERROR_FILE_NOT_FOUND or Win32.ERROR_PATH_NOT_FOUND:
                break;
            case Win32.ERROR_SHARING_VIOLATION or Win32.ERROR_LOCK_VIOLATION or Win32.ERROR_USER_MAPPED_FILE:
                counter.InUse++;
                break;
            case Win32.ERROR_DIR_NOT_EMPTY:
                break;
            default:
                // Boş klasörün kaldırılamaması kullanıcıyı ilgilendirmez, dosya kalmışsa sayılır.
                counter.Denied += isDirectory ? 0 : 1;
                break;
        }
    }

    private sealed class Counter
    {
        public long FreedBytes;
        public int Deleted;
        public int InUse;
        public int Denied;

        public DeletionSummary ToSummary() =>
            new() { FreedBytes = FreedBytes, Deleted = Deleted, InUse = InUse, Denied = Denied };
    }
}
