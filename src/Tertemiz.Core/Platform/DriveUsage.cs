namespace Tertemiz.Core.Platform;

/// <summary>Bir diskin doluluğu.</summary>
/// <param name="Name">Sürücü harfi, ör. "C:".</param>
/// <param name="Label">Kullanıcının verdiği ad; yoksa boş.</param>
public sealed record DriveUsage(string Name, string Label, long TotalBytes, long FreeBytes)
{
    public long UsedBytes => TotalBytes - FreeBytes;

    public double UsedRatio => TotalBytes == 0 ? 0 : (double)UsedBytes / TotalBytes;

    /// <summary>Sabit disklerin doluluğu. Hazır olmayan disk atlanır.</summary>
    public static IReadOnlyList<DriveUsage> ReadAll(KnownPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var drives = new List<DriveUsage>();
        foreach (string root in paths.FixedDrives)
        {
            try
            {
                var drive = new DriveInfo(root);
                drives.Add(new DriveUsage(root.TrimEnd('\\'), drive.VolumeLabel, drive.TotalSize, drive.AvailableFreeSpace));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // Kilitli (BitLocker) ya da az önce çıkarılmış disk.
            }
        }

        return drives;
    }
}
