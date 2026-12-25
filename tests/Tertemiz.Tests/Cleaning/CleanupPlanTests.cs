using Tertemiz.Core.Cleaning;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;

namespace Tertemiz.Tests.Cleaning;

public sealed class CleanupPlanTests
{
    private static RecycleBinFit AlwaysFits(string path, long size) => RecycleBinFit.Fits;

    /// <summary>Her diskte yalnızca bu kadar yer olan kutu.</summary>
    private static Func<string, long, RecycleBinFit> BinOf(long capacity) =>
        (_, size) => size <= capacity ? RecycleBinFit.Fits : RecycleBinFit.TooLarge;

    private static Finding Item(string key, CleanupTarget target, bool requiresAdmin = false) => new()
    {
        Key = key,
        Category = FindingCategory.SystemJunk,
        Title = key,
        About = "",
        Reason = "",
        Effect = "",
        Risk = RiskLevel.Safe,
        RequiresAdmin = requiresAdmin,
        Targets = [target],
    };

    private static Finding Personal(string path, long bytes) =>
        Item(path, new PathsTarget([new ScopedPath(path, Path.GetPathRoot(path)!, bytes)], RemovalMethod.RecycleBin));

    private static Finding Junk(string key, long bytes, bool requiresAdmin = false) =>
        Item(key, new SweepTarget([new MeasuredSweep(new FolderSweep(@"C:\Temp\" + key), bytes, 1)]), requiresAdmin);

    [Fact]
    public void Kutu_önce_boşaltılır_dosyalar_sonra_kutuya_gider()
    {
        CleanupPlan plan = CleanupPlan.Create(
            [Personal(@"C:\film.mkv", 500), Junk("çöp", 10), Item("kutu", new RecycleBinTarget(1000, 3))], isElevated: false, AlwaysFits);

        Assert.Equal("kutu", plan.Items[0].Key);
        Assert.Equal(3, plan.Items.Count);
        Assert.Empty(plan.NeedsAdmin);
        Assert.Empty(plan.TooBigForBin);
        Assert.Equal(["kutu", "çöp"], plan.For(RemovalMethod.Permanent).Select(item => item.Key));
        Assert.Equal([@"C:\film.mkv"], plan.For(RemovalMethod.RecycleBin).Select(item => item.Key));
    }

    [Fact]
    public void Yönetici_isteyenler_yetki_yoksa_ayrılır_varsa_uygulanır()
    {
        Finding[] selected = [Junk("sistem", 100, requiresAdmin: true), Junk("kullanıcı", 10)];

        CleanupPlan normal = CleanupPlan.Create(selected, isElevated: false, AlwaysFits);
        CleanupPlan elevated = CleanupPlan.Create(selected, isElevated: true, AlwaysFits);

        Assert.Equal(["kullanıcı"], normal.Items.Select(item => item.Key));
        Assert.Equal(["sistem"], normal.NeedsAdmin.Select(item => item.Key));
        Assert.Equal(["sistem", "kullanıcı"], elevated.Items.Select(item => item.Key));
        Assert.Empty(elevated.NeedsAdmin);
    }

    [Fact]
    public void Kutuya_sığmayan_dosya_kalıcı_silinecekler_arasında_gösterilir()
    {
        CleanupPlan plan = CleanupPlan.Create(
            [Personal(@"C:\dev.iso", 900), Personal(@"C:\küçük.zip", 50)], isElevated: false, BinOf(100));

        Finding tooBig = Assert.Single(plan.TooBigForBin);
        Assert.Equal(@"C:\dev.iso", tooBig.Key);
        Assert.Equal(RemovalMethod.Permanent, tooBig.Method);
        Assert.Equal([@"C:\küçük.zip"], plan.For(RemovalMethod.RecycleBin).Select(item => item.Key));
        Assert.Equal(2, plan.Items.Count);
    }

    [Fact]
    public void Kutunun_doluluğu_disk_disk_ve_toplam_üzerinden_hesaplanır()
    {
        CleanupPlan plan = CleanupPlan.Create(
            [Personal(@"C:\c.bin", 60), Personal(@"C:\a.bin", 30), Personal(@"C:\b.bin", 40), Personal(@"D:\d.bin", 90)],
            isElevated: false,
            BinOf(100));

        // C diskinde 30 + 40 sığar, 60 daha eklenince taşar. D diskinin kutusu ayrıdır.
        Assert.Equal([@"C:\c.bin"], plan.TooBigForBin.Select(item => item.Key));
        Assert.Equal([@"C:\a.bin", @"C:\b.bin", @"D:\d.bin"], plan.For(RemovalMethod.RecycleBin).Select(item => item.Key));
    }

    [Fact]
    public void Kutusu_kapalı_diskteki_dosya_da_kalıcı_sayılır()
    {
        CleanupPlan plan = CleanupPlan.Create([Personal(@"E:\a.bin", 1)], isElevated: false, (_, _) => RecycleBinFit.Disabled);

        Assert.Single(plan.TooBigForBin);
    }
}
