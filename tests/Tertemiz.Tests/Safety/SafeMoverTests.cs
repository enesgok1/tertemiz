using Tertemiz.Core.Safety;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Safety;

public sealed class SafeMoverTests : IDisposable
{
    private readonly Sandbox _pc = new();

    public void Dispose() => _pc.Dispose();

    private string Root => Path.Combine(_pc.Paths.LocalAppData, "Program");

    private string Source(params string[] parts) => Path.Combine([Root, .. parts]);

    private string Destination => Path.Combine(Sandbox.Folder(Path.Combine(_pc.Root, "hedef")), "1");

    /// <summary>Aynı diskte ad değiştirerek ve başka diske taşır gibi kopyalayarak.</summary>
    private MoveOutcome Move(string source, bool byCopy, CancellationToken cancellation = default) => byCopy
        ? SafeMover.MoveByCopy(source, Root, Destination, cancellation)
        : SafeMover.Move(source, Root, Destination, _pc.Guard, cancellation);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Dosya_içeriği_ve_tarihleriyle_taşınır(bool byCopy)
    {
        string file = Sandbox.TextFile(Source("ayar.json"), "içerik", ageDays: 40);

        Assert.Equal(MoveOutcome.Moved, Move(file, byCopy));

        Assert.False(File.Exists(file));
        Assert.Equal("içerik", File.ReadAllText(Destination));
        Assert.Equal(Sandbox.Now.AddDays(-40), File.GetLastWriteTimeUtc(Destination), TimeSpan.FromSeconds(2));
        Assert.Equal(Sandbox.Now.AddDays(-40), File.GetCreationTimeUtc(Destination), TimeSpan.FromSeconds(2));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Klasör_içindeki_her_şeyle_taşınır(bool byCopy)
    {
        Sandbox.TextFile(Source("Araç", "a.txt"), "a");
        Sandbox.TextFile(Source("Araç", "alt", "daha alt", "b.txt"), "b");
        Sandbox.Folder(Source("Araç", "boş"));
        File.SetAttributes(Source("Araç", "a.txt"), FileAttributes.ReadOnly);

        Assert.Equal(MoveOutcome.Moved, Move(Source("Araç"), byCopy));

        Assert.False(Directory.Exists(Source("Araç")));
        Assert.Equal("a", File.ReadAllText(Path.Combine(Destination, "a.txt")));
        Assert.Equal("b", File.ReadAllText(Path.Combine(Destination, "alt", "daha alt", "b.txt")));
        Assert.True(Directory.Exists(Path.Combine(Destination, "boş")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Hedefte_aynı_adda_dosya_varsa_ikisine_de_dokunulmaz(bool byCopy)
    {
        string file = Sandbox.TextFile(Source("ayar.json"), "yeni");
        Sandbox.TextFile(Destination, "eskiden beri duran");

        Assert.Equal(MoveOutcome.TargetExists, Move(file, byCopy));

        Assert.Equal("yeni", File.ReadAllText(file));
        Assert.Equal("eskiden beri duran", File.ReadAllText(Destination));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Hedefte_aynı_adda_klasör_varsa_ikisine_de_dokunulmaz(bool byCopy)
    {
        Sandbox.TextFile(Source("Araç", "a.txt"), "yeni");
        string existing = Sandbox.TextFile(Path.Combine(Destination, "a.txt"), "eskiden beri duran");

        Assert.Equal(MoveOutcome.TargetExists, Move(Source("Araç"), byCopy));

        Assert.Equal("yeni", File.ReadAllText(Source("Araç", "a.txt")));
        Assert.Equal("eskiden beri duran", File.ReadAllText(existing));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Açık_dosya_yerinde_kalır_kopyası_da_kalmaz(bool byCopy)
    {
        string file = Sandbox.TextFile(Source("açık.db"), "veri");
        using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.Equal(MoveOutcome.InUse, Move(file, byCopy));
        }

        Assert.Equal("veri", File.ReadAllText(file));
        Assert.False(Path.Exists(Destination));
    }

    [Fact]
    public void İçinde_açık_dosya_olan_klasör_yerinde_kalır()
    {
        string file = Sandbox.TextFile(Source("Araç", "açık.db"), "veri");
        Sandbox.TextFile(Source("Araç", "öteki.txt"), "öteki");
        using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Equal(MoveOutcome.Denied, Move(Source("Araç"), byCopy: false));
            Assert.Equal(MoveOutcome.InUse, Move(Source("Araç"), byCopy: true));
        }

        Assert.Equal("veri", File.ReadAllText(file));
        Assert.Equal("öteki", File.ReadAllText(Source("Araç", "öteki.txt")));
        Assert.False(Path.Exists(Destination));
    }

    [Fact]
    public void Yol_üzerindeki_bağlantıdan_dışarı_çıkan_dosya_taşınmaz()
    {
        string precious = Sandbox.File(Path.Combine(_pc.Paths.Documents, "tez.docx"));
        Sandbox.Junction(Source("geçiş"), _pc.Paths.Documents);

        Assert.Equal(MoveOutcome.Outside, Move(Source("geçiş", "tez.docx"), byCopy: false));

        Assert.True(File.Exists(precious));
    }

    [Fact]
    public void Bağlantının_kendisi_taşınır_gösterdiği_klasör_kalır()
    {
        string precious = Sandbox.File(Path.Combine(_pc.Paths.Documents, "tez.docx"));
        Sandbox.Junction(Source("bağlantı"), _pc.Paths.Documents);

        Assert.Equal(MoveOutcome.Moved, Move(Source("bağlantı"), byCopy: false));

        Assert.False(Directory.Exists(Source("bağlantı")));
        Assert.True(File.Exists(precious));
    }

    [Fact]
    public void İçinde_bağlantı_olan_klasör_başka_diske_kopyalanmaz()
    {
        string precious = Sandbox.File(Path.Combine(_pc.Paths.Documents, "tez.docx"));
        Sandbox.File(Source("Araç", "a.txt"));
        Sandbox.Junction(Source("Araç", "bağlantı"), _pc.Paths.Documents);

        Assert.Equal(MoveOutcome.HasLinks, Move(Source("Araç"), byCopy: true));

        Assert.True(File.Exists(Source("Araç", "a.txt")));
        Assert.True(File.Exists(precious));
        Assert.False(Path.Exists(Destination));
    }

    [Fact]
    public void Durdurulan_kopyalamadan_yarım_kopya_kalmaz()
    {
        Sandbox.File(Source("Araç", "a.txt"));
        using var stop = new CancellationTokenSource();
        stop.Cancel();

        Assert.Throws<OperationCanceledException>(() => Move(Source("Araç"), byCopy: true, stop.Token));

        Assert.True(File.Exists(Source("Araç", "a.txt")));
        Assert.False(Path.Exists(Destination));
    }

    [Fact]
    public void Çoktan_silinmiş_dosya_için_sorun_bildirilmez()
    {
        Sandbox.Folder(Root);

        MoveOutcome outcome = Move(Source("yok.txt"), byCopy: false);

        Assert.Equal(MoveOutcome.Missing, outcome);
        Assert.Null(SafeMover.Explain(outcome));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Tarihi_bozuk_dosya_da_taşınır(bool byCopy)
    {
        string file = Sandbox.BreakDates(Sandbox.TextFile(Source("ayar.json"), "içerik"));

        Assert.Equal(MoveOutcome.Moved, Move(file, byCopy));

        Assert.False(File.Exists(file));
        Assert.Equal("içerik", File.ReadAllText(Destination));
    }

    [Theory]
    [InlineData("a.txt")]
    [InlineData("alt")]
    public void Aslı_silinemezse_kopyası_da_kalmaz(string name)
    {
        string file = Sandbox.TextFile(Source("a.txt"), "a");
        string nested = Sandbox.TextFile(Source("alt", "b.txt"), "b");
        string elsewhere = Sandbox.Folder(Path.Combine(_pc.Root, "başka"));

        // İzin verilen klasörün dışında kaldığı için aslının silinmesi reddedilir.
        Assert.NotEqual(MoveOutcome.Moved, SafeMover.MoveByCopy(Source(name), elsewhere, Destination));

        Assert.True(File.Exists(file));
        Assert.True(File.Exists(nested));
        Assert.False(Path.Exists(Destination));
    }
}
