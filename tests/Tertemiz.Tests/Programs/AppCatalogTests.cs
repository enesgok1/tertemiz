using Microsoft.Win32;
using Tertemiz.Core.Inventory;
using Tertemiz.Core.Programs;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Programs;

public sealed class AppCatalogTests : IDisposable
{
    private readonly Sandbox _pc = new();

    public void Dispose() => _pc.Dispose();

    private string Files(string path) => Path.Combine(_pc.Paths.ProgramFiles, path);

    private string StartMenu(string name) => Path.Combine(_pc.Paths.StartMenu, "Programs", name + ".lnk");

    /// <summary>Kaldırıcısı olan kurulu program; kaldırıcı verilmezse program klasöründeki varsayılır.</summary>
    private static InstalledProgram Program(string name, string? folder = null, string? uninstall = null, string? icon = null, long size = 0) =>
        Scans.Program(name, folder, uninstall ?? (folder is null ? @"C:\Yok\unins.exe" : Path.Combine(folder, "unins.exe")), icon) with
        {
            EstimatedSize = size,
        };

    private InstalledGame Game(string name, string folder, string? appId, DateTime? lastPlayed = null) =>
        new(name, folder, appId) { Manifest = Path.Combine(_pc.Root, name + ".acf"), LastPlayed = lastPlayed };

    private AppList Read(
        IReadOnlyList<InstalledProgram> programs, IReadOnlyList<InstalledGame>? games = null, RunHistory? history = null, bool isOverpowered = false) =>
        new AppCatalog(_pc.Paths, _pc.Guard, isOverpowered).Build(programs, games ?? [], history ?? RunHistory.Read(_pc.Paths, Sandbox.Now));

    private InstalledApp ReadOne(InstalledProgram program) => Assert.Single(Read([program]).Apps);

    [Fact]
    public void Boyut_klasördeki_dosyalardan_ölçülür()
    {
        string folder = Files("Oynatıcı");
        string file = Sandbox.File(Path.Combine(folder, "oynatici.exe"), size: 700);
        Sandbox.File(Path.Combine(folder, "eklentiler", "ses.dll"), size: 300);
        Sandbox.HardLink(Path.Combine(folder, "ikinci-ad.exe"), file);

        InstalledApp app = ReadOne(Program("Oynatıcı", folder, size: 50));

        Assert.Equal(1000, app.Size);
        Assert.False(app.IsSizeEstimated);
        Assert.Equal(folder, app.Folder);
    }

    [Fact]
    public void Klasörü_bilinmeyen_programda_bildirilen_boyut_yaklaşık_diye_yazılır_o_da_yoksa_bilinmez()
    {
        IReadOnlyList<InstalledApp> apps = Read([Program("Sürücü", size: 5000), Program("Araç")]).Apps;

        Assert.Equal((5000, true), (apps[0].Size, apps[0].IsSizeEstimated));
        Assert.Equal((null, false), (apps[1].Size, apps[1].IsSizeEstimated));
    }

    [Fact]
    public void Klasörde_programın_küçük_bir_parçası_duruyorsa_bildirilen_boyut_yazılır()
    {
        string folder = Files("Ekran Kartı");
        Sandbox.File(Path.Combine(folder, "ayar.exe"), size: 100);

        InstalledApp app = ReadOne(Program("Ekran Kartı", folder, size: 9000));

        Assert.Equal((9000, true), (app.Size, app.IsSizeEstimated));
    }

    [Fact]
    public void İçinde_kurulu_oyun_başlatıcının_boyutuna_katılmaz()
    {
        string steam = Files("Steam"), game = Path.Combine(steam, "steamapps", "common", "Oyun");
        Sandbox.File(Path.Combine(steam, "steam.exe"), size: 100);
        Sandbox.File(Path.Combine(game, "oyun.exe"), size: 900);

        IReadOnlyList<InstalledApp> apps = Read([Program("Steam", steam)], [Game("Oyun", game, "42")]).Apps;

        Assert.Equal(100, apps[0].Size);
        Assert.Equal((900, AppKind.Game), (apps[1].Size, apps[1].Kind));
        Assert.Equal(new SteamRemoval("42", Path.Combine(_pc.Root, "Oyun.acf")), apps[1].Removal);
    }

    [Fact]
    public void Aynı_klasörü_gösteren_iki_kayıt_klasörü_iki_kez_saydırmaz()
    {
        string folder = Files("Ofis");
        Sandbox.File(Path.Combine(folder, "yazi.exe"), size: 800);
        Sandbox.Shortcut(StartMenu("Ofis"), Path.Combine(folder, "yazi.exe"));

        IReadOnlyList<InstalledApp> apps = Read([Program("Ofis dil paketi", folder), Program("Ofis", folder)]).Apps;

        Assert.Null(apps[0].Size);
        Assert.Equal(800, apps[1].Size);
    }

    [Fact]
    public void Ortak_klasörü_gösteren_program_bütün_klasörü_sahiplenmez()
    {
        Sandbox.File(Files(@"Baska\baska.exe"), size: 900);
        Sandbox.File(Path.Combine(_pc.Paths.Windows, "arac.exe"), size: 900);

        IReadOnlyList<InstalledApp> apps =
            Read([Program("Araç A", _pc.Paths.ProgramFiles), Program("Araç B", _pc.Paths.Windows), Program("Araç C", _pc.Root)]).Apps;

        Assert.All(apps, app => Assert.Null(app.Folder));
        Assert.All(apps, app => Assert.Null(app.Size));
    }

    [Fact]
    public void Klasörünü_bildirmeyen_programın_yeri_simge_kaldırıcı_ad_ya_da_kısayoldan_bulunur()
    {
        string studio = Files("yayin-studyosu"), node = Files("nodejs"), hidden = Path.Combine(_pc.Paths.LocalAppData, "gizliyer");
        string icon = Sandbox.File(Path.Combine(studio, "bin", "64bit", "studyo.exe"));
        string remover = Sandbox.File(Path.Combine(studio, "uninstall.exe"));
        Sandbox.File(Path.Combine(node, "node.exe"));
        Sandbox.Shortcut(StartMenu("Sohbet"), Sandbox.File(Path.Combine(hidden, "sohbet.exe")));

        IReadOnlyList<InstalledApp> apps = Read(
            [Program("Yayın", uninstall: remover, icon: icon), Program("Node.js"), Program("Sohbet")]).Apps;

        Assert.Equal([studio, node, hidden], apps.Select(app => app.Folder));
    }

    [Fact]
    public void Kurulum_deposundaki_kaldırıcı_programın_klasörü_sanılmaz()
    {
        string setup = Sandbox.File(Path.Combine(_pc.Paths.ProgramData, "Package Cache", "{1}", "setup.exe"));

        Assert.Null(ReadOne(Program("Çalışma Zamanı", uninstall: $"\"{setup}\" /uninstall", icon: setup)).Folder);
    }

    [Fact]
    public void Kısayolu_olan_program_olmayan_yardımcı_parçadır()
    {
        string player = Files("Oynatıcı"), runtime = Files("Kitaplık");
        Sandbox.Shortcut(StartMenu("Müzik Çalar"), Sandbox.File(Path.Combine(player, "calar.exe")));
        Sandbox.File(Path.Combine(runtime, "kitaplik.exe"));
        Sandbox.Shortcut(StartMenu("Kitaplığı kaldır"), Sandbox.File(Path.Combine(runtime, "unins.exe")));

        IReadOnlyList<InstalledApp> apps = Read([Program("Oynatıcı", player), Program("Kitaplık", runtime)]).Apps;

        Assert.Equal([AppKind.Program, AppKind.Component], apps.Select(app => app.Kind));
        Assert.Equal(["calar"], apps[0].ProgramNames);
    }

    [Fact]
    public void Kısayol_klasörüne_değil_adına_göre_sahibine_verilir()
    {
        // Gerçek örnek: OneDrive ile onun "Fotoğraflar" uygulaması aynı klasörde durur.
        string shared = Files("Bulut"), version = Path.Combine(shared, "26.1");
        Sandbox.File(Path.Combine(version, "kurulum.exe"));
        Sandbox.Shortcut(StartMenu("OneDrive"), Sandbox.File(Path.Combine(shared, "OneDrive.exe")));

        IReadOnlyList<InstalledApp> apps = Read([Program("Fotoğraflar", shared), Program("Microsoft OneDrive", version)]).Apps;

        Assert.Equal([AppKind.Component, AppKind.Program], apps.Select(app => app.Kind));
    }

    [Fact]
    public void Adı_başka_programa_da_benzeyen_kısayol_durduğu_klasörün_programınındır()
    {
        // Gerçek örnek: "FACEIT AC" kısayolu FACEIT'in değil, FACEIT Anti-Cheat'indir.
        string client = Files("FACEIT"), shield = Files("FACEIT AC");
        Sandbox.Shortcut(StartMenu("FACEIT"), Sandbox.File(Path.Combine(client, "faceit.exe")));
        Sandbox.Shortcut(StartMenu("FACEIT AC"), Sandbox.File(Path.Combine(shield, "client.exe")));

        IReadOnlyList<InstalledApp> apps = Read([Program("FACEIT", client), Program("FACEIT Anti-Cheat", shield)]).Apps;

        Assert.All(apps, app => Assert.Equal(AppKind.Program, app.Kind));
        Assert.Equal(["client"], apps[1].ProgramNames);
    }

    [Fact]
    public void Adında_ayırt_edici_sözcük_olmayan_program_onunla_başlayan_kısayoldan_tanınır()
    {
        // Gerçek örnek: "AMD Software"in kısayolu başka klasördedir ve adı "AMD Software: Adrenalin Edition"dır. O klasör
        // listede görünmeyen bir parçaya kayıtlıdır.
        string parts = Files(@"AMD\CIM");
        string hidden = Files(@"AMD\CNext");
        Sandbox.Shortcut(StartMenu("AMD Software - Adrenalin Edition"), Sandbox.File(Path.Combine(hidden, "radeon.exe")));

        InstalledApp app = Assert.Single(
            Read([Program("AMD Settings", hidden) with { IsHidden = true }, Program("AMD Software", parts)]).Apps);

        Assert.Equal(AppKind.Program, app.Kind);
    }

    [Fact]
    public void Tarayıcıdan_kurulan_uygulama_tarayıcının_klasörünü_almaz()
    {
        string browser = Files("Tarayıcı");
        Sandbox.Shortcut(StartMenu("Müzik"), Sandbox.File(Path.Combine(browser, "proxy.exe"), size: 500), "--app-id=1");

        IReadOnlyList<InstalledApp> apps = Read([Program("Tarayıcı", browser), Program("Müzik")]).Apps;

        Assert.Equal(500, apps[0].Size);
        Assert.Equal((AppKind.Program, null), (apps[1].Kind, apps[1].Folder));
        Assert.Empty(apps[1].ProgramNames);
    }

    [Fact]
    public void Gizli_kaldırılamayan_ve_kaldırıcısız_kayıtlar_listelenmez()
    {
        InstalledProgram hidden = Program("Gizli") with { IsHidden = true };
        InstalledProgram permanent = Program("Kalıcı") with { IsPermanent = true };
        InstalledProgram bare = Program("Kaldırıcısız") with { UninstallCommand = null };

        Assert.Empty(Read([hidden, permanent, bare]).Apps);
    }

    [Fact]
    public void Steam_oyunu_iki_kez_listelenmez_ortak_dosyaları_oyun_sayılmaz()
    {
        string game = Sandbox.Folder(Files(@"Steam\steamapps\common\Oyun")), shared = Sandbox.Folder(Files(@"Steam\steamapps\common\Ortak"));
        InstalledProgram registered = Program("Oyun", game) with { KeyPath = @"SOFTWARE\Uninstall\Steam App 42" };
        InstalledProgram unplugged = Program("Öteki diskteki oyun") with { KeyPath = @"SOFTWARE\Uninstall\Steam App 43" };

        IReadOnlyList<InstalledApp> apps =
            Read([registered, unplugged], [Game("Oyun", game, "42"), Game("Steamworks Ortak", shared, "228980")]).Apps;

        Assert.Equal(["Öteki diskteki oyun", "Oyun"], apps.Select(app => app.Name));
    }

    [Fact]
    public void Epic_oyunu_Windowsun_listesindeyse_oradaki_kaldırıcısı_kullanılır()
    {
        string listed = Sandbox.Folder(Files(@"Epic\Listede")), old = Sandbox.Folder(Files(@"Epic\Eski"));

        IReadOnlyList<InstalledApp> apps = Read(
            [Program("Listede", listed)], [Game("Listede", listed, null), Game("Eski", old, null), Game("Silinmiş", Files(@"Epic\Yok"), null)]).Apps;

        Assert.Equal(["Listede", "Eski"], apps.Select(app => app.Name));
        Assert.IsType<RegisteredRemoval>(apps[0].Removal);
        Assert.IsType<EpicRemoval>(apps[1].Removal);
    }

    [Fact]
    public void Tertemize_yönetici_izni_verilmişse_herkesin_değiştirebildiği_kaldırıcı_açılmaz()
    {
        string remover = Sandbox.File(Path.Combine(_pc.Paths.LocalAppData, "Programs", "Sohbet", "unins.exe"));
        InstalledProgram program = Program("Sohbet", Path.GetDirectoryName(remover));

        Assert.Equal(new UninstallStart(UninstallRoute.Uninstaller, remover), Assert.Single(Read([program]).Apps).Uninstall);
        Assert.Equal(UninstallStart.WindowsList, Assert.Single(Read([program], isOverpowered: true).Apps).Uninstall);
    }

    [Fact]
    public void Son_çalışma_Steam_ve_Windows_kayıtlarının_yenisidir()
    {
        string folder = Files("Oyun"), unknown = Files("Araç");
        string game = Sandbox.File(Path.Combine(folder, "bin", "oyun.exe"));
        Sandbox.File(Path.Combine(unknown, "arac.exe"));
        DateTime played = Sandbox.Now.AddDays(-30).ToLocalTime(), run = Sandbox.Now.AddDays(-2);
        string record = $"OYUN.EXE-{RunHistory.Code((@"\Device\X" + game[2..]).ToUpperInvariant()):X8}.pf";
        var history = new RunHistory([(record, run)], Sandbox.Now, _ => @"\Device\X");

        AppList list = Read([Program("Araç", unknown)], [Game("Oyun", folder, "42", played)], history);

        Assert.True(list.KnowsRuns);
        Assert.Null(list.Apps[0].LastRun);
        Assert.Equal(run.ToLocalTime(), list.Apps[1].LastRun);
        Assert.Equal(played, Read([], [Game("Oyun", folder, "42", played)]).Apps[0].LastRun);
    }

    [Fact]
    public void Oyunun_iç_adları_kalıntı_araması_için_toplanır()
    {
        string folder = Files("Oyun");
        Sandbox.File(Path.Combine(folder, "OyunBaslat.exe"));
        Sandbox.TextFile(Path.Combine(folder, "OyunBaslat_Data", "app.info"), "Yapımcı\nGerçek Ad\n");

        Assert.Equal(["OyunBaslat", "Gerçek Ad"], Read([], [Game("Oyun", folder, "42")]).Apps[0].ProgramNames);
    }

    [Fact]
    public void Okunamayan_klasörün_boyutu_kesinmiş_gibi_yazılmaz()
    {
        string folder = Files("Oynatıcı"), secret = Path.Combine(folder, "gizli");
        Sandbox.File(Path.Combine(folder, "oynatici.exe"), size: 400);
        Sandbox.File(Path.Combine(secret, "veri.bin"), size: 400);
        using IDisposable hidden = Sandbox.Hide(secret);

        InstalledApp app = ReadOne(Program("Oynatıcı", folder));

        Assert.Equal((400, true), (app.Size, app.IsSizeEstimated));
    }
}
