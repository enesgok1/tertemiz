using Microsoft.Win32;
using Tertemiz.Core.Inventory;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Scanning.Broken;
using Tertemiz.Core.Startup;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Scanning;

public sealed class BrokenEntriesScannerTests : IDisposable
{
    private readonly Sandbox _pc = new();

    public void Dispose() => _pc.Dispose();

    private IReadOnlyList<Finding> Scan(InventorySources? sources = null) => Scans.Run(new BrokenEntriesScanner(), _pc, sources);

    private string Desktop(string name) => Path.Combine(_pc.Paths.Desktop, name);

    private string Missing(string name = "yok.exe") => Path.Combine(_pc.Paths.ProgramFiles, "Silinmis", name);

    private string Existing(string name = "var.exe") => Sandbox.File(Path.Combine(_pc.Paths.ProgramFiles, "Duran", name));

    [Fact]
    public void Hedefi_silinmiş_kısayol_önerilir_çalışan_kısayol_önerilmez()
    {
        string broken = Sandbox.BrokenShortcut(Desktop("Bozuk.lnk"), Missing());
        Sandbox.Shortcut(Desktop("Çalışan.lnk"), Existing());

        Finding finding = Assert.Single(Scan());

        Assert.Equal("Bozuk", finding.Title);
        Assert.Equal(FindingCategory.BrokenEntries, finding.Category);
        Assert.Contains("yok.exe", finding.Reason, StringComparison.Ordinal);
        Assert.Equal(broken, finding.OpenablePath);
        Assert.Equal(RemovalMethod.Quarantine, finding.Method);
        Assert.True(finding.Recommended);
        Assert.False(finding.RequiresAdmin);
    }

    [Fact]
    public void Ortak_masaüstü_ve_başlat_menüsündeki_kısayollar_yönetici_ister()
    {
        Sandbox.BrokenShortcut(Path.Combine(_pc.Paths.PublicDesktop, "Ortak.lnk"), Missing());
        Sandbox.BrokenShortcut(Path.Combine(_pc.Paths.CommonStartMenu, "Programs", "Klasör", "Menü.lnk"), Missing());
        Sandbox.BrokenShortcut(Path.Combine(_pc.Paths.StartMenu, "Programs", "Kendi.lnk"), Missing());

        IReadOnlyList<Finding> findings = Scan();

        Assert.Equal(["Menü", "Ortak"], findings.Where(finding => finding.RequiresAdmin).Select(finding => finding.Title).Order());
        Assert.Equal("Kendi", Assert.Single(findings, finding => !finding.RequiresAdmin).Title);
    }

    [Fact]
    public void Dosya_öteki_Program_Files_klasöründeyse_kısayol_bozuk_sayılmaz()
    {
        Sandbox.File(Path.Combine(_pc.Paths.ProgramFilesX86, "Eski", "eski.exe"));
        Sandbox.BrokenShortcut(Desktop("Eski.lnk"), Path.Combine(_pc.Paths.ProgramFiles, "Eski", "eski.exe"));

        Assert.Empty(Scan());
    }

    [Fact]
    public void Windows_bileşenini_gösteren_kısayol_önerilmez()
    {
        Sandbox.BrokenShortcut(Desktop("Hesap Makinesi.lnk"), Path.Combine(_pc.Paths.Windows, "System32", "calc.exe"));

        Assert.Empty(Scan());
    }

    [Fact]
    public void Takılı_olmayan_diskteki_program_silinmiş_sayılmaz()
    {
        char free = Enumerable.Range('E', 'Z' - 'E' + 1).Select(letter => (char)letter)
            .First(letter => DriveInfo.GetDrives().All(drive => drive.Name[0] != letter));

        Assert.Empty(Scan(new InventorySources
        {
            Tasks = [new ScheduledTask(@"\Yedekle", $@"{free}:\yedek.exe", null, Enabled: true, StartsAtLogon: false, Author: null)],
            Programs = [Scans.Program("Harici", folder: $@"{free}:\Harici", uninstall: Missing())],
        }));
    }

    [Fact]
    public void Yalnız_yöneticinin_görebildiği_program_silinmiş_sayılmaz()
    {
        string program = Existing("hizmet.exe");
        using IDisposable hidden = Sandbox.Hide(Path.GetDirectoryName(program)!);
        var run = new RegistryStartupLocation(RegistryHive.CurrentUser, RegistryView.Registry64, @"Software\Deneme\Run", @"Software\Deneme\Approved");

        Assert.Empty(Scan(new InventorySources
        {
            Services = [new WindowsService("kapali", "Kapalı Hizmet", program, IsDriver: false)],
            Tasks = [new ScheduledTask(@"\Kapalı", program, null, Enabled: true, StartsAtLogon: false, Author: null)],
            Startup = [new StartupEntry { Id = "k", Name = "Kapalı", Source = StartupSource.Registry, ExecutablePath = program, Enabled = true, Location = run }],
            Programs = [Scans.Program("Kapalı", uninstall: program)],
        }));
    }

    [Theory]
    [InlineData("620", false)]
    [InlineData("730", true)]
    [InlineData("13370000000000000000", false)]
    public void Steam_kısayolu_yalnızca_oyun_kaldırılmışsa_önerilir(string appId, bool found)
    {
        Sandbox.TextFile(Desktop("Oyun.url"), $"[InternetShortcut]\r\nIconIndex=0\r\nURL=steam://rungameid/{appId}\r\n");

        IReadOnlyList<Finding> findings = Scan(SteamWith("620"));

        Assert.Equal(found, findings.Count == 1);
    }

    [Fact]
    public void Steam_yoksa_ya_da_kitaplık_diski_takılı_değilse_oyun_kısayolu_önerilmez()
    {
        Sandbox.TextFile(Desktop("Oyun.url"), "[InternetShortcut]\r\nURL=steam://rungameid/730\r\n");

        Assert.Empty(Scan());
        Assert.Empty(Scan(SteamWith("620") with { SteamLibraryMissing = true }));
    }

    private InventorySources SteamWith(string appId) => new()
    {
        SteamLibraries = [Path.Combine(_pc.Paths.ProgramFilesX86, "Steam")],
        Games = [new InstalledGame("Kurulu Oyun", Path.Combine(_pc.Paths.ProgramFilesX86, "Steam", "oyun"), appId)],
    };

    [Fact]
    public void Sıradan_internet_kısayoluna_dokunulmaz()
    {
        Sandbox.TextFile(Desktop("Site.url"), "[InternetShortcut]\r\nURL=https://ornek.com/\r\n");

        Assert.Empty(Scan(SteamWith("620")));
    }

    [Fact]
    public void Dosyası_silinmiş_açılış_kaydı_önerilir()
    {
        var location = new RegistryStartupLocation(RegistryHive.CurrentUser, RegistryView.Registry64, @"Software\Deneme\Run", @"Software\Deneme\Approved");
        StartupEntry Entry(string name, string path) => new()
        {
            Id = "x:" + name,
            Name = name,
            Source = StartupSource.Registry,
            ExecutablePath = path,
            Enabled = true,
            Location = location,
        };

        Finding finding = Assert.Single(Scan(new InventorySources { Startup = [Entry("Silinmiş", Missing()), Entry("Duran", Existing())] }));

        Assert.Equal("Silinmiş", finding.Title);
        Assert.Equal(new RegistryValueTarget(location.Hive, location.View, location.RunKey, "Silinmiş"), Assert.Single(finding.Targets));
        Assert.True(finding.Recommended);
    }

    [Fact]
    public void Çözülemeyen_komut_bozuk_sayılmaz()
    {
        var sources = new InventorySources
        {
            Startup = [new StartupEntry { Id = "a", Name = "Mağaza uygulaması", Source = StartupSource.Registry, Command = "shell:AppsFolder" }],
            Tasks = [new ScheduledTask(@"\Bilinmeyen", "powershell", "-File x.ps1", Enabled: true, StartsAtLogon: false, Author: null)],
        };

        Assert.Empty(Scan(sources));
    }

    [Fact]
    public void Dosyası_silinmiş_zamanlanmış_görev_önerilir()
    {
        ScheduledTask Task(string name, string command, string? arguments = null) => new(@"\" + name, command, arguments, true, false, null);

        IReadOnlyList<Finding> findings = Scan(new InventorySources
        {
            Tasks =
            [
                Task("Silinmiş", Missing()),
                Task("Duran", Existing()),
                Task("Kitaplık", "rundll32.exe", $"{Missing("yok.dll")},Baslat"),
                Task("EasyAntiCheat Denetimi", Missing()),
            ],
        });

        Assert.Equal(["Kitaplık", "Silinmiş"], findings.Select(finding => finding.Title).Order());
        Assert.All(findings, finding => Assert.True(finding.RequiresAdmin));
        Assert.Contains(findings, finding => finding.Targets[0] == new ScheduledTaskTarget(@"\Silinmiş"));
    }

    [Fact]
    public void Kendisi_silinmiş_programın_kaldırma_kaydı_önerilir()
    {
        string folder = Path.Combine(_pc.Paths.ProgramFiles, "Silinmis");
        InstalledProgram gone = Scans.Program("Silinmiş", folder, $"\"{Missing("kaldir.exe")}\" /S", Missing("simge.ico"));

        Finding finding = Assert.Single(Scan(new InventorySources { Programs = [gone] }));

        Assert.Equal("Silinmiş", finding.Title);
        Assert.Equal(new RegistryKeyTarget(gone.Hive, gone.View, gone.KeyPath), Assert.Single(finding.Targets));
        Assert.False(finding.RequiresAdmin);
    }

    [Fact]
    public void Bir_parçası_duran_programın_kaydına_dokunulmaz()
    {
        string folder = Path.GetDirectoryName(Existing())!;

        Assert.Empty(Scan(new InventorySources
        {
            Programs =
            [
                Scans.Program("Klasörü duruyor", folder, Missing()),
                Scans.Program("Simgesi duruyor", null, Missing(), Existing("simge.ico")),
                Scans.Program("Kaldırma komutu yok"),
                Scans.Program("MSI", null, Missing()) with { IsWindowsInstaller = true },
                Scans.Program("Gizli bileşen", null, Missing()) with { IsHidden = true },
            ],
        }));
    }

    [Fact]
    public void Dosyası_silinmiş_hizmet_işaretsiz_önerilir()
    {
        Finding finding = Assert.Single(Scan(new InventorySources
        {
            Services =
            [
                new WindowsService("eskisurucu", "Eski Sürücü", Missing("eski.sys"), IsDriver: true),
                new WindowsService("duran", "Duran Hizmet", Existing(), IsDriver: false),
                new WindowsService("pencere", "Windows Hizmeti", Path.Combine(_pc.Paths.Windows, "System32", "yok.sys"), IsDriver: true),
                new WindowsService("vgc", "Riot Vanguard", Missing("vgc.exe"), IsDriver: false),
                new WindowsService("BEService", "BattlEye Service", Missing("BEService.exe"), IsDriver: false),
            ],
        }));

        Assert.Equal("Eski Sürücü", finding.Title);
        Assert.Equal("Sürücü kaydı", finding.Label);
        Assert.False(finding.Recommended);
        Assert.True(finding.RequiresAdmin);
        Assert.Equal(new ServiceTarget("eskisurucu"), Assert.Single(finding.Targets));
    }
}
