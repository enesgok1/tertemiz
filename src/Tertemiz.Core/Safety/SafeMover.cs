using Microsoft.Win32.SafeHandles;
using Tertemiz.Core.Platform;

namespace Tertemiz.Core.Safety;

/// <summary>Taşımanın sonucu.</summary>
internal enum MoveOutcome
{
    Moved,

    /// <summary>Taşınacak şey artık yerinde değil.</summary>
    Missing,
    InUse,
    Denied,
    NoSpace,

    /// <summary>Hedefte aynı adda bir şey var; üzerine yazılmaz.</summary>
    TargetExists,

    /// <summary>İçinde klasör bağlantısı var; bağlantılar başka diske taşınamaz.</summary>
    HasLinks,

    /// <summary>Yol, izin verilen klasörün dışına çıkıyor.</summary>
    Outside,

    /// <summary>Yol üzerindeki bir bağlantı, dokunulmaması gereken bir yeri gösteriyor.</summary>
    Redirected,
}

/// <summary>
/// Dosya ya da klasörü bütün olarak taşır. Aynı diskte yalnızca adı değişir; başka diske kopyalanır,
/// kopya doğrulandıktan sonra aslı silinir. Hiçbir durumda var olan bir dosyanın üzerine yazmaz.
/// </summary>
internal static class SafeMover
{
    /// <summary>Kopyadan sonra diskte kalması gereken boş yer; Windows dolu diskte teklemesin.</summary>
    private const long SpareBytes = 512L * 1024 * 1024;

    /// <param name="sourceRoot">Kaynağın içinde olması gereken klasör; bağlantı oyunuyla dışına çıkılamaz.</param>
    /// <param name="guard">Kaynağın gerçek yeri için son koruma kararı. Karantinadan geri alırken gerekmez.</param>
    public static MoveOutcome Move(
        string source, string sourceRoot, string destination, PathGuard? guard = null, CancellationToken cancellation = default)
    {
        if (FileHandle.ResolveFinalPath(sourceRoot) is not { } finalRoot)
        {
            return Path.Exists(sourceRoot) ? MoveOutcome.Denied : MoveOutcome.Missing;
        }

        string? finalPath;
        bool isFolder = Directory.Exists(source);
        using (SafeFileHandle? handle = FileHandle.OpenForRemoval(source, exclusive: !isFolder, out int error))
        {
            if (handle is null)
            {
                return Translate(error);
            }

            finalPath = FileHandle.GetFinalPath(handle);
            if (finalPath is null || finalPath.Length <= finalRoot.Length || !PathGuard.IsSameOrInside(finalPath, finalRoot))
            {
                return MoveOutcome.Outside;
            }

            if (guard?.CanRemoveReal(source, finalPath, finalRoot) is { Allowed: false })
            {
                return MoveOutcome.Redirected;
            }

            error = FileHandle.Rename(handle, destination);
            if (error != Win32.ERROR_NOT_SAME_DEVICE)
            {
                return Translate(error);
            }
        }

        return MoveByCopy(finalPath, finalRoot, destination, cancellation);
    }

    /// <summary>Başka diske taşır: kopyala, boyutları karşılaştır, sonra aslını sil. Yollar bağlantısı çözülmüş gerçek yollardır.</summary>
    internal static MoveOutcome MoveByCopy(string source, string sourceRoot, string destination, CancellationToken cancellation = default)
    {
        // Aşağıda yarım kalan kopya silinir; hedefte önceden duran bir şey kopya sanılmasın.
        if (Path.Exists(destination))
        {
            return MoveOutcome.TargetExists;
        }

        bool isFolder = Directory.Exists(source);
        List<WalkEntry> entries = isFolder ? [.. DirectoryWalker.Walk(source)] : [];
        if (entries.Exists(entry => entry.IsLink) || (File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0)
        {
            return MoveOutcome.HasLinks;
        }

        long bytes = isFolder ? entries.Sum(entry => entry.Length) : new FileInfo(source).Length;
        if (new DriveInfo(Path.GetPathRoot(destination)!).AvailableFreeSpace < bytes + SpareBytes)
        {
            return MoveOutcome.NoSpace;
        }

        try
        {
            if (isFolder)
            {
                Directory.CreateDirectory(destination);
                foreach (WalkEntry entry in entries)
                {
                    cancellation.ThrowIfCancellationRequested();
                    string target = Path.Combine(destination, Path.GetRelativePath(source, entry.Path));
                    if (entry.IsDirectory)
                    {
                        Directory.CreateDirectory(target);
                    }
                    else
                    {
                        Copy(entry.Path, target);
                    }
                }
            }
            else
            {
                Copy(source, destination);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            Remove(destination, Path.GetDirectoryName(destination)!, isFolder);
            if (error is OperationCanceledException)
            {
                throw;
            }

            return error is UnauthorizedAccessException ? MoveOutcome.Denied : MoveOutcome.InUse;
        }

        // Aslı hiç silinemediyse kopyası da kalmasın: aynı şey iki yerde yer kaplardı.
        if (Remove(source, sourceRoot, isFolder) is { Deleted: 0, Problem: not null })
        {
            Remove(destination, Path.GetDirectoryName(destination)!, isFolder);
            return MoveOutcome.InUse;
        }

        return MoveOutcome.Moved;
    }

    /// <summary>Kullanıcıya gösterilecek neden. Taşındıysa ya da zaten yoksa null.</summary>
    public static string? Explain(MoveOutcome outcome) => outcome switch
    {
        MoveOutcome.InUse => "Bir program şu an kullanıyor. Programı kapatıp tekrar dene.",
        MoveOutcome.Denied => "Windows izin vermedi ya da bir program kullanıyor.",
        MoveOutcome.NoSpace => "Diskte taşımaya yetecek boş yer yok.",
        MoveOutcome.TargetExists => "Aynı adda başka bir şey var.",
        MoveOutcome.HasLinks => "İçinde klasör bağlantısı olduğu için başka diske taşınamadı.",
        MoveOutcome.Outside => "Dosya, taranan klasörün dışında.",
        MoveOutcome.Redirected => "Klasör başka bir yere bağlanmış, güvenlik için dokunulmadı.",
        _ => null,
    };

    private static void Copy(string source, string target)
    {
        File.Copy(source, target);
        try
        {
            File.SetCreationTimeUtc(target, File.GetCreationTimeUtc(source));
        }
        catch (ArgumentOutOfRangeException)
        {
            // Aslının tarihi bozuk (9999'dan sonrası); kopya kendi tarihiyle kalır.
        }

        if (new FileInfo(source).Length != new FileInfo(target).Length)
        {
            throw new IOException("Dosya kopyalanırken değişti.");
        }
    }

    private static DeletionSummary Remove(string path, string root, bool isFolder) =>
        isFolder ? SafeDeleter.DeleteTree(path, root) : SafeDeleter.DeleteSingle(path, root);

    private static MoveOutcome Translate(int error) => error switch
    {
        Win32.ERROR_SUCCESS => MoveOutcome.Moved,
        Win32.ERROR_FILE_NOT_FOUND or Win32.ERROR_PATH_NOT_FOUND => MoveOutcome.Missing,
        Win32.ERROR_SHARING_VIOLATION or Win32.ERROR_LOCK_VIOLATION or Win32.ERROR_USER_MAPPED_FILE => MoveOutcome.InUse,
        Win32.ERROR_ALREADY_EXISTS => MoveOutcome.TargetExists,
        _ => MoveOutcome.Denied,
    };
}
