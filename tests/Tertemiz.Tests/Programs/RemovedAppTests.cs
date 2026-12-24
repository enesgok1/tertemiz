using Microsoft.Win32;
using Tertemiz.Core.Inventory;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Programs;
using Tertemiz.Core.Scanning;
using Tertemiz.Core.Scanning.Broken;
using Tertemiz.Core.Scanning.Leftovers;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Programs;

public sealed class RemovedAppTests : IDisposable
{
    private readonly Sandbox _pc = new();

    public void Dispose() => _pc.Dispose();

    private static InstalledApp App(string name, string? folder = null, string? publisher = null, params string[] programs) => new()
    {
        Id = name,
        Name = name,
        Publisher = publisher,
        Kind = AppKind.Program,
        Folder = folder,
        ProgramNames = programs,
        Removal = new RegisteredRemoval(null, "", RegistryHive.CurrentUser, RegistryView.Registry64, @"Software\TertemizTest\" + name),
        Uninstall = UninstallStart.WindowsList,
    };

    private IReadOnlyList<Finding> Find(InstalledApp app, InventorySources? sources = null)
    {
        var removed = new RemovedApp(app);
        var context = new ScanContext(
            _pc.Paths,
            new SystemInventory(_pc.Paths, sources ?? new InventorySources(), app.Folder),
            Sandbox.Now.AddMinutes(1),
            new ScanOptions { LeftoverAgeDays = 0, Removed = removed });
        ScanResult result = new ScanEngine(_pc.Paths, _pc.Guard, [new LeftoverScanner(), new BrokenEntriesScanner()]).Run(context);
        Assert.Empty(result.FailedActivities);
        return removed.Select(result.Findings);
    }

    private string Local(string path) => Path.Combine(_pc.Paths.LocalAppData, path);

    [Theory]
    [InlineData("7-Zip 23.01 (x64)", "7-Zip")]
    [InlineData("OBS Studio", "obs-studio")]
    [InlineData("Python 3.12.10 (64-bit)", "Python312")]
    [InlineData("Microsoft Visual Studio Code (User)", "Code")]
    [InlineData("Discord", "discord")]
    [InlineData("Discord", "Discord-Updater")]
    [InlineData("ROB RUN", "RobRun")]
    [InlineData("Örnek Oynatıcı v2.1", "ornek_oynatici")]
    public void Programın_klasörü_farklı_yazılsa_da_tanınır(string name, string folder) =>
        Assert.True(new RemovedApp(App(name, programs: ["Code"])).OwnsName(folder));

    [Theory]
    [InlineData("Discord", "Spotify")]
    [InlineData("OBS Studio", "Studio One")]
    [InlineData("OBS Studio", "Android Studio")]
    [InlineData("Visual Studio Installer", "Installer")]
    [InlineData("Unity 6000.3", "Editor Pro")]
    [InlineData("Steam", "Epic")]
    [InlineData("Go", "Google")]
    [InlineData("Uygulama 11", "11")]
    public void Başka_programın_klasörü_kalıntı_diye_gösterilmez(string name, string folder) =>
        Assert.False(new RemovedApp(App(name, @"C:\Program Files\Unity\Editor")).OwnsName(folder));

    [Fact]
    public void Kaldırılan_programın_ayarı_ve_klasörü_bulunur_ötekilere_dokunulmaz_hiçbiri_işaretli_gelmez()
    {
        string folder = Path.Combine(_pc.Paths.ProgramFiles, "Oynatıcı");
        Sandbox.File(Path.Combine(folder, "kalan.exe"), size: 300);
        Sandbox.File(Local(@"Oynatıcı\ayar.ini"), size: 100, ageDays: 400);
        Sandbox.File(Local(@"Yapımcı\ayar.ini"), size: 50);
        Sandbox.File(Local(@"Baska Program\ayar.ini"), size: 700, ageDays: 400);

        IReadOnlyList<Finding> findings = Find(App("Oynatıcı 2.0", folder, "Yapımcı Ltd."));

        Assert.Equal(["Oynatıcı", "Yapımcı"], findings.Select(finding => finding.Title).Order());
        Assert.Equal(450, findings.Sum(finding => finding.Size));
        Assert.All(findings, finding => Assert.False(finding.Recommended));
        Assert.All(findings, finding => Assert.StartsWith("Kaldırdığın programdan kaldı.", finding.Reason, StringComparison.Ordinal));
        Assert.All(findings, finding => Assert.Null(finding.Warning));
    }

    [Fact]
    public void Yapımcının_kurulu_başka_programı_varsa_ortak_klasörü_önerilmez()
    {
        Sandbox.File(Local(@"Yapımcı\ayar.ini"));

        Assert.Empty(Find(App("Oyun A", publisher: "Yapımcı"), Scans.Installed("Oyun B", "Yapımcı Başlatıcısı")));
    }

    [Fact]
    public void Oyunun_ayarı_yapımcının_klasöründe_bulunur_başka_oyunu_varsa_dokunulmaz()
    {
        string unity = _pc.Paths.LocalAppDataLow;
        Sandbox.File(Path.Combine(unity, "Küçük Stüdyo", "Komik Oyun", "kayit.dat"));
        Sandbox.File(Path.Combine(unity, "Büyük Stüdyo", "Komik Oyun", "kayit.dat"));
        Sandbox.File(Path.Combine(unity, "Büyük Stüdyo", "Ciddi Oyun", "kayit.dat"));

        Assert.Equal("Komik Oyun (Küçük Stüdyo)", Assert.Single(Find(App("Komik Oyun"))).Title);
    }

    [Fact]
    public void Kitaplıkta_kalan_oyun_klasörü_de_bulunur()
    {
        string game = Path.Combine(_pc.Root, "Kitaplık", "common", "Komik Oyun");
        Sandbox.File(Path.Combine(game, "mod.pak"), size: 900);
        Sandbox.File(Path.Combine(_pc.Root, "Kitaplık", "common", "Ciddi Oyun", "oyun.pak"));

        Finding finding = Assert.Single(Find(App("Komik Oyun 2", game)));

        Assert.Equal((900, game), (finding.Size, finding.Location));
    }

    [Fact]
    public void Çalışmayan_kısayolu_da_gösterilir_başkasınınki_gösterilmez()
    {
        string folder = Path.Combine(_pc.Paths.ProgramFiles, "Oynatıcı");
        Sandbox.BrokenShortcut(Path.Combine(_pc.Paths.Desktop, "Müzik.lnk"), Path.Combine(folder, "calar.exe"));
        Sandbox.BrokenShortcut(Path.Combine(_pc.Paths.Desktop, "Eski Araç.lnk"), Path.Combine(_pc.Paths.ProgramFiles, "Araç", "arac.exe"));
        Directory.Delete(folder);

        Finding finding = Assert.Single(Find(App("Oynatıcı", folder)));

        Assert.Equal(FindingCategory.BrokenEntries, finding.Category);
        Assert.Contains("Müzik", finding.Title, StringComparison.Ordinal);
    }

    [Fact]
    public void Çalışan_programın_klasörü_kaldırılmış_görünse_de_önerilmez()
    {
        string program = Sandbox.File(Local(@"Oynatıcı\oynatici.exe"));
        var sources = new InventorySources { Processes = new RunningProcesses(["oynatici"], [program]) };

        Assert.Empty(Find(App("Oynatıcı", Path.GetDirectoryName(program)), sources));
    }
}
