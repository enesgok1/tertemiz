using Tertemiz.Core.Inventory;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Scanning.Leftovers;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Scanning;

public sealed class LeftoverScannerTests : IDisposable
{
    private readonly Sandbox _pc = new();

    public void Dispose() => _pc.Dispose();

    private IReadOnlyList<Finding> Scan(InventorySources? sources = null) => Scans.Run(new LeftoverScanner(), _pc, sources);

    private string Local(string path) => Path.Combine(_pc.Paths.LocalAppData, path);

    private string LocalLow(string path) => Path.Combine(_pc.Paths.LocalAppDataLow, path);

    private string Roaming(string path) => Path.Combine(_pc.Paths.RoamingAppData, path);

    [Fact]
    public void Kurulu_programı_olmayan_eski_klasör_işaretli_gelir()
    {
        Sandbox.File(Local(@"EskiOynatici\ayar.ini"), size: 500, ageDays: 200);

        Finding finding = Assert.Single(Scan());

        Assert.Equal("EskiOynatici", finding.Title);
        Assert.Equal(FindingCategory.Leftovers, finding.Category);
        Assert.Equal(500, finding.Size);
        Assert.Equal(RemovalMethod.Quarantine, finding.Method);
        Assert.Equal(RiskLevel.Safe, finding.Risk);
        Assert.True(finding.Recommended);
        Assert.False(finding.RequiresAdmin);
    }

    [Theory]
    [InlineData(10, false, false)]
    [InlineData(45, true, false)]
    [InlineData(120, true, true)]
    public void Yaşına_göre_hiç_önerilmez_işaretsiz_ya_da_işaretli_gelir(double ageDays, bool found, bool recommended)
    {
        Sandbox.File(Local(@"EskiOynatici\ayar.ini"), ageDays: ageDays);

        IReadOnlyList<Finding> findings = Scan();

        Assert.Equal(found, findings.Count == 1);
        Assert.Equal(recommended, findings.Any(finding => finding.Recommended));
    }

    [Fact]
    public void Kurulu_programın_klasörü_önerilmez()
    {
        Sandbox.File(Roaming(@"discord\ayar.json"), ageDays: 200);
        Sandbox.File(Local(@"Process Lasso\ayar.ini"), ageDays: 200);

        Assert.Empty(Scan(Scans.Installed("Discord", "Process Lasso 14.0")));
    }

    [Fact]
    public void Teknik_alt_klasörün_kurulu_bir_ada_benzemesi_kalıntıyı_gizlemez()
    {
        // Gerçek örnekler: AION2\Saved_Steam (Steam kurulu), TeamSpeak 3\QtWebEngine, "Code Cache" (VS Code kurulu).
        Sandbox.File(Local(@"AION2\Saved_Steam\ayar.ini"), ageDays: 200);
        Sandbox.File(Local(@"TeamSpeak 3\QtWebEngine\ayar.ini"), ageDays: 200);
        Sandbox.File(Local(@"Eski Hub\Code Cache\ayar.ini"), ageDays: 200);

        IReadOnlyList<Finding> findings = Scan(Scans.Installed("Steam", "Code", "QtWebEngineProcess"));

        Assert.Equal(["AION2", "Eski Hub", "TeamSpeak 3"], findings.Select(finding => finding.Title).Order());
    }

    [Fact]
    public void Üreticinin_bir_ürünü_kuruluysa_üretici_klasörü_önerilmez()
    {
        Sandbox.File(Local(@"Valve Corp\Steam\ayar.ini"), ageDays: 200);

        Assert.Empty(Scan(Scans.Installed("Steam")));
    }

    [Fact]
    public void Oyunun_adı_yalnızca_derindeki_program_dosyasından_anlaşılsa_da_kayıtları_önerilmez()
    {
        // Gerçek örnek: No Man's Sky kayıtlarını HelloGames\NMS'e yazar, bu ad yalnızca Binaries\NMS.exe'de geçer.
        string game = Path.Combine(_pc.Paths.ProgramFiles, "No Man's Sky");
        Sandbox.File(Path.Combine(game, @"Binaries\NMS.exe"));
        Sandbox.File(Roaming(@"HelloGames\NMS\ayar.ini"), ageDays: 200);

        Assert.Empty(Scan(new InventorySources { Programs = [Scans.Program("No Man's Sky", game)] }));
    }

    [Fact]
    public void Oyun_motorunun_ortak_klasöründe_yalnızca_kaldırılmış_oyunun_kayıtları_uyarıyla_önerilir()
    {
        // Godot, RenPy ve LÖVE oyunları kayıtlarını motorun adını taşıyan tek klasörde, oyun oyun tutar.
        Sandbox.File(Roaming(@"Godot\app_userdata\Buckshot Roulette\ilerleme.shell"), ageDays: 200);
        Sandbox.File(Roaming(@"Godot\app_userdata\Eski Zindan\ilerleme.dat"), ageDays: 200);

        Finding finding = Assert.Single(Scan(Scans.Installed("Buckshot Roulette")));

        Assert.Equal("Eski Zindan", finding.Title);
        Assert.False(finding.Recommended);
        Assert.Contains("oyun kaydı", finding.Warning, StringComparison.Ordinal);
    }

    [Fact]
    public void Derindeki_yardımcı_programa_yalnızca_benzeyen_kalıntı_gizlenmez()
    {
        string program = Path.Combine(_pc.Paths.ProgramFiles, "Resim Defteri");
        Sandbox.File(Path.Combine(program, @"araclar\bin\node.exe"));
        Sandbox.File(Local(@"NodeOynatici\ayar.ini"), ageDays: 200);

        Finding finding = Assert.Single(Scan(new InventorySources { Programs = [Scans.Program("Resim Defteri", program)] }));

        Assert.Equal("NodeOynatici", finding.Title);
    }

    [Fact]
    public void Windowsun_kendi_klasörüne_benzeyen_ad_kalıntıyı_gizlemez()
    {
        // Gerçek örnek: "Movavi Video Suite" bitişik yazılınca içinde "videos" geçiyor.
        Directory.CreateDirectory(Path.Combine(_pc.Paths.UserProfile, "Videos"));
        Sandbox.File(Roaming(@"Movavi Video Suite\ayar.ini"), ageDays: 200);

        Assert.Equal("Movavi Video Suite", Assert.Single(Scan()).Title);
    }

    [Theory]
    [InlineData("save.hg", true)]
    [InlineData("save2.hg", true)]
    [InlineData("SaveGame_01.dat", true)]
    [InlineData("autosave.bin", true)]
    [InlineData("save.png", false)]
    [InlineData("savings.dat", false)]
    public void Adından_oyun_kaydı_olduğu_anlaşılan_dosya_işaretsiz_gelir(string file, bool isSave)
    {
        Sandbox.File(Roaming(@"EskiOyun\" + file), ageDays: 200);

        Assert.Equal(!isSave, Assert.Single(Scan()).Recommended);
    }

    [Fact]
    public void Bir_görevin_ya_da_hizmetin_kullandığı_klasör_önerilmez()
    {
        string service = Sandbox.File(Path.Combine(_pc.Paths.ProgramData, @"Bilinmeyen Araç\hizmet.exe"), ageDays: 200);
        string task = Sandbox.File(Local(@"Gizli Yedekçi\yedek.exe"), ageDays: 200);

        Assert.Empty(Scan(new InventorySources
        {
            Services = [new WindowsService("xyz", "xyz", service, IsDriver: false)],
            Tasks = [new ScheduledTask(@"\abc", task, null, Enabled: true, StartsAtLogon: false, Author: null)],
        }));
    }

    [Fact]
    public void Masaüstünden_kısayolla_açılan_klasör_önerilmez()
    {
        string saves = Path.GetDirectoryName(Sandbox.File(Roaming(@"Eski Araç\kayıtlar\ayar.ini"), ageDays: 200))!;
        Sandbox.Shortcut(Path.Combine(_pc.Paths.Desktop, "Eskiler.lnk"), saves);

        Assert.Empty(Scan());
    }

    [Fact]
    public void Dosyaları_yalnız_yöneticiye_açık_program_da_kurulu_sayılır()
    {
        string program = Sandbox.File(Path.Combine(_pc.Paths.ProgramFiles, @"Kapalı Araç\hizmet.exe"), ageDays: 200);
        Sandbox.File(Roaming(@"Kapalı Araç\ayar.ini"), ageDays: 200);
        using IDisposable hidden = Sandbox.Hide(Path.GetDirectoryName(program)!);

        Assert.Empty(Scan(new InventorySources { Services = [new WindowsService("xyz", "xyz", program, IsDriver: false)] }));
    }

    [Fact]
    public void İçi_okunamayan_klasöre_boş_denmez()
    {
        string file = Sandbox.File(Local(@"Kapalı Kasa\veri.bin"), ageDays: 200);
        Sandbox.Age(Path.GetDirectoryName(file)!, 200);
        using IDisposable hidden = Sandbox.Hide(Path.GetDirectoryName(file)!);

        Assert.Empty(Scan());
    }

    [Fact]
    public void Bir_bölümü_okunamayan_kalıntı_uyarıyla_ve_işaretsiz_gelir()
    {
        Sandbox.File(Local(@"Eski Araç\ayar.ini"), ageDays: 200);
        string closed = Path.GetDirectoryName(Sandbox.File(Local(@"Eski Araç\kapalı\veri.bin"), ageDays: 200))!;
        using IDisposable hidden = Sandbox.Hide(closed);

        Finding finding = Assert.Single(Scan());

        Assert.False(finding.Recommended);
        Assert.Equal(RiskLevel.Caution, finding.Risk);
        Assert.Contains("okunamadı", finding.Warning, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(@"KriptoCuzdanim\wallet.dat")]
    [InlineData(@"Sifrelerim\kasa.kdbx")]
    [InlineData(@"Postalar\arsiv.pst")]
    [InlineData(@"AgAraci\keystore\UTC--2020")]
    [InlineData(@"Exodus\ayar.json")]
    [InlineData(@"Telegram Desktop\ayar.json")]
    public void Cüzdan_şifre_kasası_ve_mesajlaşma_klasörü_hiç_önerilmez(string file)
    {
        Sandbox.File(Roaming(file), ageDays: 900);

        Assert.Empty(Scan());
    }

    [Fact]
    public void Oyun_koruması_ve_oyun_kimliği_klasörleri_hiç_önerilmez()
    {
        // Program kaldırılmış olsa bile: bunları silmek ceza atlatmanın bilinen adımı, Tertemiz bunun aracı değil.
        Sandbox.File(Path.Combine(_pc.Paths.ProgramData, "Riot Vanguard", "ayar.json"), ageDays: 200);
        Sandbox.File(Path.Combine(_pc.Paths.ProgramFiles, "AntiCheatExpert", "ayar.json"), ageDays: 200);
        Sandbox.File(Local(@"FACEIT\ayar.json"), ageDays: 200);
        Sandbox.File(Local(@"DigitalEntitlements\38d8f400"), ageDays: 200);
        Sandbox.File(Roaming(@"CitizenFX\ros_id.dat"), ageDays: 200);

        Assert.Empty(Scan());
    }

    [Theory]
    [InlineData(@"BirOyun\Saves\kayit1.json", "oyun kaydı")]
    [InlineData(@"BirOyun\profil.sav", "oyun kaydı")]
    [InlineData(@"BirVeritabani\data\PG_VERSION", "veri tabanı")]
    [InlineData(@"EskiTarayici\Profiles\a\logins.json", "tarayıcı profili")]
    [InlineData(@"CizimProgrami\Projeler\ev.dwg", "belge")]
    public void Kişisel_veri_olabilecek_klasör_uyarıyla_ve_işaretsiz_gelir(string file, string expectedWarning)
    {
        Sandbox.File(Local(file), ageDays: 400);

        Finding finding = Assert.Single(Scan());

        Assert.Equal(RiskLevel.Caution, finding.Risk);
        Assert.False(finding.Recommended);
        Assert.Contains(expectedWarning, finding.Warning, StringComparison.Ordinal);
    }

    [Fact]
    public void İçinde_program_dosyası_olan_klasör_işaretsiz_gelir()
    {
        Sandbox.File(Local(@"TasinabilirArac\arac.exe"), ageDays: 400);

        Finding finding = Assert.Single(Scan());

        Assert.False(finding.Recommended);
        Assert.Equal(RiskLevel.Review, finding.Risk);
        Assert.NotNull(finding.Warning);
    }

    [Fact]
    public void Aynı_programın_dağınık_klasörleri_tek_satırda_toplanır()
    {
        Sandbox.File(Local(@"ATK-HUB\a.log"), size: 100, ageDays: 200);
        Sandbox.File(Roaming(@"ATK HUB\b.log"), size: 200, ageDays: 200);
        Sandbox.File(Local(@"atk-hub-updater\kurulum.exe"), size: 300, ageDays: 200);

        Finding finding = Assert.Single(Scan());

        Assert.Equal(600, finding.Size);
        Assert.Equal("ATK-HUB", finding.Title);
        // Güncelleyicinin sakladığı kurulum dosyası "kullanılan program" sayılmaz.
        Assert.Null(finding.Warning);
        Assert.True(finding.Recommended);
    }

    [Fact]
    public void Boş_klasörler_tek_satırda_toplanır()
    {
        Sandbox.Age(Sandbox.Folder(Roaming("BosProgram")), 200);
        Sandbox.Age(Sandbox.Folder(Roaming("BosOyun")), 200);

        Finding finding = Assert.Single(Scan());

        Assert.Equal("2 boş program klasörü", finding.Title);
        Assert.Contains("BosOyun", finding.Reason, StringComparison.Ordinal);
        Assert.Equal(0, finding.Size);
    }

    [Fact]
    public void Unity_oyunu_yapımcısıyla_değil_kendi_adıyla_görünür()
    {
        Sandbox.File(LocalLow(@"ZeekerssRBLX\Lethal Company\Player.log"), ageDays: 200);
        Sandbox.File(Local(@"NCSOFT\NccrData\a.log"), ageDays: 200);

        Assert.Equal(["Lethal Company (ZeekerssRBLX)", "NCSOFT"], Scan().Select(finding => finding.Title).Order());
    }

    [Fact]
    public void Adın_sonundaki_kimlik_gösterilmez()
    {
        Sandbox.File(Path.Combine(_pc.Paths.ProgramData, @"Eskizilla-1de4eec8-1241-4177-a864-e594e8d1fb38\a.log"), ageDays: 200);

        Finding finding = Assert.Single(Scan());

        Assert.Equal("Eskizilla", finding.Title);
        Assert.True(finding.RequiresAdmin);
    }

    [Fact]
    public void Tertemiz_kendi_klasörünü_önermez()
    {
        Sandbox.File(Path.Combine(_pc.Paths.AppHome, "ayarlar.json"), ageDays: 400);
        Sandbox.File(Path.Combine(_pc.Paths.ElevatedAppHome, "Karantina", "a.bin"), ageDays: 400);

        Assert.Empty(Scan());
    }

    [Fact]
    public void Başka_yere_bağlı_klasör_önerilmez()
    {
        string real = Path.Combine(_pc.Root, "Baska Disk", "Veriler");
        Sandbox.File(Path.Combine(real, "a.txt"), ageDays: 400);
        Sandbox.Junction(Local("TasinanProgram"), real);

        Assert.Empty(Scan());
    }
}
