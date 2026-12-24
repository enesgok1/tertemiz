using Tertemiz.Core.Files;
using Tertemiz.Core.Inventory;
using Tertemiz.Core.Model;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Files;

public sealed class LargeFileFinderTests : IDisposable
{
    private readonly Sandbox _pc = new();

    public void Dispose() => _pc.Dispose();

    private IReadOnlyList<LargeFile> Find(long minimum = 1000, InventorySources? sources = null) =>
        new LargeFileFinder(_pc.Paths, new FileScope(_pc.Paths, _pc.Guard, sources ?? new InventorySources())).Find(minimum);

    [Fact]
    public void Eşiğin_üstündekiler_büyükten_küçüğe_gelir()
    {
        Sandbox.File(Path.Combine(_pc.Paths.Videos, "tatil.mp4"), 5000);
        Sandbox.File(Path.Combine(_pc.Root, "Arşiv", "yedek.zip"), 9000);
        Sandbox.File(Path.Combine(_pc.Paths.Documents, "not.txt"), 999);

        IReadOnlyList<LargeFile> files = Find();

        Assert.Equal(["yedek.zip", "tatil.mp4"], files.Select(file => Path.GetFileName(file.Path)));
        Assert.Equal([9000, 5000], files.Select(file => file.Size));
        Assert.Equal([FileKind.Archive, FileKind.Video], files.Select(file => file.Kind));
        Assert.All(files, file => Assert.Null(file.KeepReason));
    }

    [Fact]
    public void Program_ve_oyun_klasörleri_listeyi_doldurmaz()
    {
        Sandbox.File(Path.Combine(_pc.Paths.ProgramFiles, "Oyun", "veri.pak"), 5000);
        Sandbox.File(Path.Combine(_pc.Root, "SteamLibrary", "steamapps", "common", "Oyun", "veri.pak"), 5000);
        Sandbox.File(Path.Combine(_pc.Paths.Windows, "büyük.bin"), 5000);

        Assert.Empty(Find());
    }

    [Fact]
    public void Program_verisi_nedeniyle_birlikte_gösterilir()
    {
        Sandbox.File(Path.Combine(_pc.Paths.LocalAppData, "Docker", "ext4.vhdx"), 5000);

        LargeFile file = Assert.Single(Find());

        Assert.Equal(FileKind.VirtualDisk, file.Kind);
        Assert.Contains("programın verisi", file.KeepReason, StringComparison.Ordinal);
    }

    [Fact]
    public void Bağlantı_yüzünden_aynı_dosya_iki_kez_gelmez()
    {
        Sandbox.File(Path.Combine(_pc.Paths.Videos, "tatil.mp4"), 5000);
        Sandbox.Junction(Path.Combine(_pc.Paths.Documents, "Videolarım"), _pc.Paths.Videos);

        Assert.Single(Find());
    }

    [Fact]
    public void Seçilen_dosya_kutuya_gider_ve_taramadaki_haliyle_karşılaştırılır()
    {
        string path = Sandbox.File(Path.Combine(_pc.Paths.Videos, "tatil.mp4"), 5000, ageDays: 40);

        Finding finding = Assert.Single(Find()).ToFinding();

        Assert.Equal(RemovalMethod.RecycleBin, finding.Method);
        Assert.False(finding.Recommended);
        Assert.Equal(5000, finding.Size);
        ScopedPath item = Assert.Single(Assert.IsType<PathsTarget>(Assert.Single(finding.Targets)).Items);
        Assert.True(item.Stamp!.IsUnchanged());

        File.AppendAllText(path, "yeni");
        Assert.False(item.Stamp.IsUnchanged());
    }

    [Fact]
    public void İptal_edilince_durur()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        var finder = new LargeFileFinder(_pc.Paths, new FileScope(_pc.Paths, _pc.Guard, new InventorySources()));

        Assert.ThrowsAny<OperationCanceledException>(() => finder.Find(1000, cancellation: source.Token));
    }

    [Fact]
    public void Tarihi_bozuk_dosya_da_bulunur_ve_taramadaki_haliyle_karşılaştırılır()
    {
        string file = Sandbox.BreakDates(Sandbox.File(Path.Combine(_pc.Paths.Videos, "tatil.mp4"), 5000));

        Assert.Equal(file, Assert.Single(Find()).Path);
        FileStamp stamp = FileStamp.Read(file)!;
        Assert.True(stamp.IsUnchanged());

        File.AppendAllText(file, "x");
        Assert.False(stamp.IsUnchanged());
    }
}
