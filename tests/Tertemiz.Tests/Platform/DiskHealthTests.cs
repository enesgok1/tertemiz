using Tertemiz.Core.Platform;

namespace Tertemiz.Tests.Platform;

public sealed class DiskHealthTests
{
    private static ManagementRow Row(params (string Name, object? Value)[] values) =>
        new(values.ToDictionary(value => value.Name, value => value.Value, StringComparer.OrdinalIgnoreCase));

    private static DiskHealth Judge(int health, int media = 4, bool dying = false, long? wear = 0) => Assert.Single(DiskHealth.Judge(
        [Row(("DeviceId", "1"), ("FriendlyName", "Deneme SSD "), ("MediaType", media), ("HealthStatus", health))],
        [
            Row(("DiskNumber", 1), ("DriveLetter", 0)),
            Row(("DiskNumber", 1), ("DriveLetter", (int)'E')),
            Row(("DiskNumber", 1), ("DriveLetter", (int)'C')),
            Row(("DiskNumber", 0), ("DriveLetter", (int)'D')),
        ],
        [Row(("Index", 1), ("PNPDeviceID", @"SCSI\DISK\5&A")), Row(("Index", 0), ("PNPDeviceID", @"SCSI\DISK\5&B"))],
        [Row(("InstanceName", @"scsi\disk\5&a_0"), ("PredictFailure", dying)), Row(("InstanceName", @"SCSI\DISK\5&B_0"), ("PredictFailure", true))],
        _ => wear));

    [Fact]
    public void Disk_adi_ve_surucu_harfleri_eslesir()
    {
        DiskHealth disk = Judge(0);

        Assert.Equal("Deneme SSD", disk.Model);
        Assert.Equal(["C:", "E:"], disk.Drives);
    }

    [Theory]
    [InlineData(0, 4, false, 0L, DiskCondition.Good)]
    [InlineData(0, 4, false, 89L, DiskCondition.Good)]
    [InlineData(0, 4, false, 90L, DiskCondition.WornOut)]
    [InlineData(0, 3, false, 100L, DiskCondition.Good)]
    [InlineData(0, 4, false, null, DiskCondition.Good)]
    [InlineData(1, 4, false, 0L, DiskCondition.Failing)]
    [InlineData(2, 4, false, 0L, DiskCondition.Failing)]
    [InlineData(0, 3, true, 0L, DiskCondition.Failing)]
    [InlineData(5, 4, false, 0L, DiskCondition.Unknown)]
    [InlineData(5, 4, true, 0L, DiskCondition.Failing)]
    public void Durum_belirtilere_gore_soylenir(int health, int media, bool dying, long? wear, DiskCondition expected) =>
        Assert.Equal(expected, Judge(health, media, dying, wear).Condition);

    /// <summary>Gerçek bilgisayarda yalnızca okunur: sistem diski bulunmalı, sorgu Windows'ça kabul edilmeli.</summary>
    [Fact]
    public void Bu_bilgisayarin_sistem_diski_bulunur()
    {
        Assert.Contains(DiskHealth.ReadAll(), disk => disk.Drives.Contains(Path.GetPathRoot(Environment.SystemDirectory)![..2]));

        const string Scope = @"Root\Microsoft\Windows\Storage";
        string id = WindowsManagement.Query(Scope, "SELECT * FROM MSFT_PhysicalDisk")![0].Text("ObjectId")!;
        Assert.NotEmpty(WindowsManagement.Query(Scope, DiskHealth.AssociatedWith(id, "MSFT_StorageSubSystem"))!);
    }
}
