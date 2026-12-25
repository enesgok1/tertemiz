namespace Tertemiz.Core.Platform;

public enum DiskCondition
{
    /// <summary>Disk ya da Windows bu bilgiyi vermiyor.</summary>
    Unknown,
    Good,

    /// <summary>SSD, üreticinin öngördüğü yazma ömrünün sonuna yaklaştı.</summary>
    WornOut,

    /// <summary>Disk ya da Windows arıza bildiriyor.</summary>
    Failing,
}

/// <summary>Bilgisayara takılı bir diskin sağlığı. Yalnızca okunur.</summary>
/// <param name="Model">ör. "Samsung SSD 980 PRO 1TB".</param>
/// <param name="Drives">Bu diskteki sürücüler, ör. "C:". Harfi olmayan diskte boş.</param>
public sealed record DiskHealth(string Model, IReadOnlyList<string> Drives, DiskCondition Condition)
{
    /// <summary>Yazma ömrünün yüzde kaçı bitince uyarılır.</summary>
    private const long WornOutPercent = 90;

    private const long SolidState = 4;

    private const string StorageScope = @"Root\Microsoft\Windows\Storage";

    /// <summary>Disklerin sağlığı. Aşınma ve arıza öngörüsünü Windows yalnızca yöneticiye söyler; genel durumu herkese.</summary>
    public static IReadOnlyList<DiskHealth> ReadAll()
    {
        IReadOnlyList<ManagementRow> disks = WindowsManagement.Query(StorageScope, "SELECT * FROM MSFT_PhysicalDisk") ?? [];
        return Judge(
            disks,
            WindowsManagement.Query(StorageScope, "SELECT DriveLetter, DiskNumber FROM MSFT_Partition") ?? [],
            WindowsManagement.Query(@"root\cimv2", "SELECT Index, PNPDeviceID FROM Win32_DiskDrive") ?? [],
            WindowsManagement.Query(@"root\WMI", "SELECT InstanceName, PredictFailure FROM MSStorageDriver_FailurePredictStatus") ?? [],
            ReadWear);
    }

    internal static IReadOnlyList<DiskHealth> Judge(
        IReadOnlyList<ManagementRow> disks,
        IReadOnlyList<ManagementRow> partitions,
        IReadOnlyList<ManagementRow> devices,
        IReadOnlyList<ManagementRow> predictions,
        Func<ManagementRow, long?> readWear)
    {
        // Arıza öngörüsündeki ad, aygıt kimliğinin sonuna "_0" eklenmiş halidir.
        HashSet<string> dying = new(
            predictions.Where(row => row.Flag("PredictFailure") == true).Select(row => row.Text("InstanceName") ?? ""),
            StringComparer.OrdinalIgnoreCase);
        return
        [
            .. disks.Select(disk =>
            {
                long? number = disk.Number("DeviceId");
                bool isDying = devices.Any(device =>
                    number is not null && device.Number("Index") == number && dying.Contains(device.Text("PNPDeviceID") + "_0"));
                string[] drives =
                [
                    .. partitions
                        .Where(partition => number is not null && partition.Number("DiskNumber") == number)
                        .Select(partition => partition.Number("DriveLetter"))
                        .OfType<long>()
                        .Where(letter => letter is >= 'A' and <= 'Z')
                        .Order()
                        .Select(letter => $"{(char)letter}:"),
                ];
                DiskCondition condition = (disk.Number("HealthStatus"), isDying) switch
                {
                    (1 or 2, _) or (_, true) => DiskCondition.Failing,
                    _ when disk.Number("MediaType") == SolidState && readWear(disk) >= WornOutPercent => DiskCondition.WornOut,
                    (0, _) => DiskCondition.Good,
                    _ => DiskCondition.Unknown,
                };
                return new DiskHealth(disk.Text("FriendlyName")?.Trim() ?? "", drives, condition);
            }),
        ];
    }

    private static long? ReadWear(ManagementRow disk)
    {
        if (!KnownPaths.IsElevated || disk.Text("ObjectId") is not { } id)
        {
            return null;
        }

        return WindowsManagement.Query(StorageScope, AssociatedWith(id, "MSFT_StorageReliabilityCounter")) is [{ } counter, ..]
            ? counter.Number("Wear")
            : null;
    }

    internal static string AssociatedWith(string objectId, string resultClass)
    {
        string escaped = objectId.Replace(@"\", @"\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);
        return $"ASSOCIATORS OF {{MSFT_PhysicalDisk.ObjectId=\"{escaped}\"}} WHERE ResultClass = {resultClass}";
    }
}
