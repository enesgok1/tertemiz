using Tertemiz.Core.Files;
using Tertemiz.Core.Inventory;
using Tertemiz.Core.Model;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Files;

public sealed class DuplicateFinderTests : IDisposable
{
    private const int Size = 1024 * 1024 + 300;

    private readonly Sandbox _pc = new();

    public void Dispose() => _pc.Dispose();

    private DuplicateFinder Finder() => new(_pc.Paths, new FileScope(_pc.Paths, _pc.Guard, new InventorySources()));

    private IReadOnlyList<DuplicateGroup> Find(params string[] folders) =>
        Finder().Find(folders.Length > 0 ? folders : DuplicateFinder.DefaultFolders(_pc.Paths));

    /// <summary>Tohumu aynı olan dosyaların içeriği de aynıdır.</summary>
    private static string Write(string folder, string name, int seed = 1, int size = Size, double ageDays = 10)
    {
        byte[] content = new byte[size];
        new Random(seed).NextBytes(content);
        return Write(folder, name, content, ageDays);
    }

    private static string Write(string folder, string name, byte[] content, double ageDays = 10)
    {
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, name);
        File.WriteAllBytes(path, content);
        Sandbox.Age(path, ageDays);
        return path;
    }

    private static IEnumerable<string> Names(DuplicateGroup group) => group.Files.Select(file => Path.GetFileName(file.Stamp.Path));

    [Fact]
    public void Aynı_içerikli_dosyalar_bir_grupta_toplanır()
    {
        Write(_pc.Paths.Documents, "rapor.pdf");
        Write(_pc.Paths.Downloads, "rapor (1).pdf");
        Write(_pc.Paths.Pictures, "başka.png", seed: 2);

        DuplicateGroup group = Assert.Single(Find());

        Assert.Equal(["rapor.pdf", "rapor (1).pdf"], Names(group));
        Assert.Equal(Size, group.WastedBytes);
    }

    [Fact]
    public void Yalnızca_ortası_farklı_olan_dosyalar_kopya_sayılmaz()
    {
        byte[] content = new byte[Size];
        new Random(1).NextBytes(content);
        Write(_pc.Paths.Videos, "a.mp4", content);
        content[Size / 2] ^= 1;
        Write(_pc.Paths.Videos, "b.mp4", content);

        Assert.Empty(Find());
    }

    [Fact]
    public void Küçük_kopyalar_gösterilmez()
    {
        Write(_pc.Paths.Documents, "a.txt", size: 1000);
        Write(_pc.Paths.Documents, "b.txt", size: 1000);

        Assert.Empty(Find());
    }

    [Fact]
    public void Kullanıcının_seçtiği_en_küçük_boyuta_uyulur()
    {
        Write(_pc.Paths.Documents, "a.bin");
        Write(_pc.Paths.Documents, "b.bin");

        Assert.Empty(Finder().Find([_pc.Paths.Documents], minimumBytes: 2 * Size));
    }

    [Fact]
    public void Aynı_dosyanın_ikinci_adı_kopya_sayılmaz()
    {
        string film = Write(_pc.Paths.Videos, "film.mp4");
        Sandbox.HardLink(Path.Combine(_pc.Paths.Documents, "film.mp4"), film);

        Assert.Empty(Find());
    }

    [Fact]
    public void İç_içe_verilen_klasörler_dosyayı_kendisinin_kopyası_yapmaz()
    {
        Write(Path.Combine(_pc.Paths.Documents, "iş"), "rapor.pdf");

        Assert.Empty(Find(_pc.Paths.Documents, Path.Combine(_pc.Paths.Documents, "iş"), _pc.Paths.Documents.ToUpperInvariant()));
    }

    [Fact]
    public void Program_verisindeki_kopyalar_aranmaz()
    {
        Write(Path.Combine(_pc.Paths.LocalAppData, "Program"), "veri.bin");
        Write(Path.Combine(_pc.Paths.RoamingAppData, "Program"), "veri.bin");

        Assert.Empty(Find(_pc.Paths.UserProfile));
    }

    [Fact]
    public void Saklanacak_kopya_düzenli_klasördeki_özgün_addır()
    {
        Write(_pc.Paths.Downloads, "tatil.mp4", ageDays: 90);
        Write(_pc.Paths.Desktop, "tatil.mp4", ageDays: 80);
        Write(_pc.Paths.Videos, "tatil - Kopya.mp4", ageDays: 70);
        Write(_pc.Paths.Videos, "tatil.mp4", ageDays: 5);

        DuplicateGroup group = Assert.Single(Find());

        Assert.Equal(Path.Combine(_pc.Paths.Videos, "tatil.mp4"), group.Files[0].Stamp.Path);
        Assert.Equal(3, group.Extras.Count);
        Assert.DoesNotContain(group.Files[0], group.Extras);
    }

    [Theory]
    [InlineData("film (1).mp4", true)]
    [InlineData("film - Kopya.mp4", true)]
    [InlineData("film - Kopya (2).mp4", true)]
    [InlineData("film_copy.mp4", true)]
    [InlineData("Film (2019).mp4", false)]
    [InlineData("Fotokopya.mp4", false)]
    public void Kopya_olduğu_adından_anlaşılan_dosya_fazlalık_sayılır(string name, bool extra)
    {
        // İkisi de aynı klasörde; adında iz olmayan daha yeni olduğu için eşitlikte sona kalırdı.
        Write(_pc.Paths.Videos, name, ageDays: 50);
        Write(_pc.Paths.Videos, "özgün.mp4", ageDays: 5);

        DuplicateGroup group = Assert.Single(Find());

        Assert.Equal(extra ? "özgün.mp4" : name, Names(group).First());
    }

    [Fact]
    public void Projedeki_kopya_kendiliğinden_seçilmez()
    {
        string project = Path.Combine(_pc.Paths.Documents, "site");
        Sandbox.TextFile(Path.Combine(project, "package.json"), "{}");
        Write(Path.Combine(project, "public"), "kapak.png");
        Write(_pc.Paths.Pictures, "kapak.png");
        Write(_pc.Paths.Downloads, "kapak.png");

        DuplicateGroup group = Assert.Single(Find());

        DuplicateFile extra = Assert.Single(group.Extras);
        Assert.Equal(Path.Combine(_pc.Paths.Downloads, "kapak.png"), extra.Stamp.Path);
        Assert.True(group.Files[^1].InProject);
    }

    [Theory]
    [InlineData("oyun.exe", "motor.dll")]
    [InlineData("oyun.exe", "veri.pck")]
    [InlineData("Uygulama.sln", null)]
    public void Kurulumsuz_programın_içindeki_kopyalar_kendiliğinden_seçilmez(string file, string? companion)
    {
        string game = Path.Combine(_pc.Paths.Desktop, "Oyun");
        Sandbox.File(Path.Combine(game, file));
        if (companion is not null)
        {
            Sandbox.File(Path.Combine(game, companion));
        }

        Write(Path.Combine(game, "mark"), "190_0.tga");
        Write(Path.Combine(game, "mark"), "190_1.tga");

        DuplicateGroup group = Assert.Single(Find());

        Assert.All(group.Files, copy => Assert.True(copy.InProject));
        Assert.Empty(group.Extras);
    }

    [Fact]
    public void İndirilenlerde_duran_program_dosyaları_oradaki_kopyaları_korumaz()
    {
        Sandbox.File(Path.Combine(_pc.Paths.Downloads, "setup.exe"));
        Sandbox.File(Path.Combine(_pc.Paths.Downloads, "eksik.dll"));
        Write(_pc.Paths.Downloads, "film.mp4");
        Write(_pc.Paths.Downloads, "film (1).mp4");

        DuplicateFile extra = Assert.Single(Assert.Single(Find()).Extras);

        Assert.Equal("film (1).mp4", Path.GetFileName(extra.Stamp.Path));
    }

    [Fact]
    public void Silinecek_her_kopya_geride_kalanları_da_taşır()
    {
        Write(_pc.Paths.Documents, "rapor.pdf");
        Write(_pc.Paths.Downloads, "rapor.pdf");
        DuplicateGroup group = Assert.Single(Find());

        Finding finding = Assert.Single(group.ToFindings(group.Extras));

        PathsTarget target = Assert.IsType<PathsTarget>(Assert.Single(finding.Targets));
        Assert.Equal(RemovalMethod.RecycleBin, target.Method);
        Assert.Equal(Path.Combine(_pc.Paths.Downloads, "rapor.pdf"), Assert.Single(target.Items).Path);
        Assert.Equal(Path.Combine(_pc.Paths.Documents, "rapor.pdf"), Assert.Single(target.SurvivingCopies).Path);
    }

    [Fact]
    public void Bütün_kopyalar_birden_seçilemez()
    {
        Write(_pc.Paths.Documents, "rapor.pdf");
        Write(_pc.Paths.Downloads, "rapor.pdf");
        DuplicateGroup group = Assert.Single(Find());

        Assert.Throws<ArgumentException>(() => group.ToFindings([.. group.Files]));
    }

    [Fact]
    public void En_çok_yer_kazandıran_grup_başta_gelir()
    {
        Write(_pc.Paths.Documents, "a1.bin", seed: 1);
        Write(_pc.Paths.Documents, "a2.bin", seed: 1);
        Write(_pc.Paths.Documents, "b1.bin", seed: 2, size: Size * 2);
        Write(_pc.Paths.Documents, "b2.bin", seed: 2, size: Size * 2);

        Assert.Equal([Size * 2, Size], Find().Select(group => group.WastedBytes));
    }
}
