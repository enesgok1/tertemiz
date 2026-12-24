using Tertemiz.Core.Files;
using Tertemiz.Core.Inventory;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Files;

public sealed class FileScopeTests : IDisposable
{
    private readonly Sandbox _pc = new();

    public void Dispose() => _pc.Dispose();

    private FileScope Scope(InventorySources? sources = null) => new(_pc.Paths, _pc.Guard, sources ?? new InventorySources());

    private string InRoot(string path) => Path.Combine(_pc.Root, path);

    [Theory]
    [InlineData("Windows")]
    [InlineData("Program Files")]
    [InlineData("Program Files (x86)")]
    [InlineData("$Recycle.Bin")]
    [InlineData("System Volume Information")]
    [InlineData("Windows.old")]
    [InlineData("Riot Games")]
    [InlineData(@"SteamLibrary\steamapps")]
    [InlineData(@"Projelerim\site\node_modules")]
    [InlineData(@"Projelerim\site\.git")]
    [InlineData(@"Users\baskasi")]
    public void Windows_oyun_ve_proje_parçalarına_girilmez(string folder) => Assert.False(Scope().CanEnter(InRoot(folder)));

    [Theory]
    [InlineData("Videolarım")]
    [InlineData("SteamLibrary")]
    [InlineData(@"Belgelerim\Recovery")]
    [InlineData(@"Users\deneme")]
    [InlineData(@"Users\deneme\Documents")]
    [InlineData(@"Users\Public")]
    public void Kişisel_klasörlere_girilir(string folder) => Assert.True(Scope().CanEnter(InRoot(folder)));

    [Fact]
    public void Kurulu_programın_ve_oyunun_klasörüne_girilmez()
    {
        FileScope scope = Scope(new InventorySources
        {
            Programs = [Scans.Program("Kurgu Programı", InRoot(@"Programlar\Kurgu\"))],
            Games = [new InstalledGame("Yarış", InRoot(@"Oyunlar\Yaris"), null)],
        });

        Assert.False(scope.CanEnter(InRoot(@"Programlar\Kurgu")));
        Assert.False(scope.CanEnter(InRoot(@"Oyunlar\Yaris")));
        Assert.True(scope.CanEnter(InRoot("Programlar")));
    }

    [Fact]
    public void Kurulum_yeri_olarak_kişisel_klasör_yazan_program_o_klasörü_aramadan_çıkarmaz()
    {
        FileScope scope = Scope(new InventorySources
        {
            Programs =
            [
                Scans.Program("Diske kurulan", _pc.Root),
                Scans.Program("Kullanıcıya kurulan", _pc.Paths.UserProfile),
                Scans.Program("İndirilenlerden çalışan", _pc.Paths.Downloads),
            ],
        });

        Assert.True(scope.CanEnter(_pc.Paths.UserProfile));
        Assert.True(scope.CanEnter(_pc.Paths.Downloads));
    }

    [Theory]
    [InlineData(@"Users\deneme\AppData\Local\Docker\ext4.vhdx")]
    [InlineData(@"Users\deneme\.ollama\models\blob")]
    [InlineData(@"ProgramData\Bir Program\veri.db")]
    [InlineData("hiberfil.sys")]
    [InlineData("pagefile.sys")]
    [InlineData(@"Windows\büyük.bin")]
    public void Program_verisi_ve_sistem_dosyası_silmeye_sunulmaz(string file) => Assert.NotNull(Scope().KeepReason(InRoot(file)));

    [Theory]
    [InlineData(@"Users\deneme\Videos\tatil.mp4")]
    [InlineData(@"Users\deneme\Downloads\kurulum.iso")]
    [InlineData(@"Arşiv\yedek.zip")]
    public void Kişisel_dosya_silmeye_sunulur(string file) => Assert.Null(Scope().KeepReason(InRoot(file)));

    [Theory]
    [InlineData(@"Users\deneme\Documents", true)]
    [InlineData(@"Arşiv\2024", true)]
    [InlineData(@"Users\deneme\AppData\Local", false)]
    [InlineData(@"Windows\System32", false)]
    [InlineData(@"Program Files\Bir Program\veri", false)]
    [InlineData(@"SteamLibrary\steamapps\common", false)]
    public void Elle_seçilen_klasör_de_aynı_kurallara_uyar(string folder, bool allowed) =>
        Assert.Equal(allowed, Scope().CanSearch(InRoot(folder)));

    [Fact]
    public void Ağ_klasöründe_arama_yapılmaz() => Assert.False(Scope().CanSearch(@"\\sunucu\paylasim"));
}
