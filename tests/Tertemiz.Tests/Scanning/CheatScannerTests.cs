using System.IO.Compression;
using Microsoft.Win32;
using Tertemiz.Core.Inventory;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Scanning.Cheats;
using Tertemiz.Core.Startup;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Scanning;

public sealed class CheatScannerTests : IDisposable
{
    private readonly Sandbox _pc = new();

    public void Dispose() => _pc.Dispose();

    private IReadOnlyList<Finding> Scan(InventorySources? sources = null, string? settingsKey = null) =>
        Scans.Run(new CheatScanner(key => key == settingsKey), _pc, sources);

    private static IEnumerable<string> FilesOf(Finding finding) =>
        finding.Targets.OfType<PathsTarget>().SelectMany(target => target.Items).Select(item => item.Path);

    /// <summary>Küçük ama geçerli bir program başlığı; bölüm adı paketleyiciyi ele verir.</summary>
    private static void Program(string path, string section)
    {
        byte[] content = new byte[1024];
        "MZ"u8.CopyTo(content);
        BitConverter.TryWriteBytes(content.AsSpan(0x3C), 0x80);
        "PE\0\0"u8.CopyTo(content.AsSpan(0x80));
        BitConverter.TryWriteBytes(content.AsSpan(0x86), (ushort)1);
        BitConverter.TryWriteBytes(content.AsSpan(0x94), (ushort)0);
        System.Text.Encoding.ASCII.GetBytes(section).CopyTo(content, 0x98);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content);
    }

    [Fact]
    public void Temiz_bilgisayarda_hiçbir_şey_bulunmaz()
    {
        Sandbox.File(Path.Combine(_pc.Paths.Desktop, "notlar.txt"));
        Sandbox.File(Path.Combine(_pc.Paths.Downloads, "ChromeSetup.exe"));
        Sandbox.File(Path.Combine(_pc.Paths.LocalAppData, "Discord", "Update.exe"));

        Assert.Empty(Scan());
    }

    [Fact]
    public void Aynı_aracın_farklı_yerlerdeki_izleri_tek_satırda_toplanır()
    {
        string folder = Path.Combine(_pc.Paths.LocalAppData, "Aimware");
        string archive = Path.Combine(_pc.Paths.Downloads, "aimware_loader.rar");
        Sandbox.File(Path.Combine(folder, "settings.bin"), 300);
        Sandbox.File(archive, 200);

        Finding finding = Assert.Single(Scan());

        Assert.Equal("Aimware", finding.Title);
        Assert.Equal("Kesin", finding.Label);
        Assert.Equal(RiskLevel.Safe, finding.Risk);
        Assert.True(finding.Recommended);
        Assert.Equal(500, finding.Size);
        Assert.Equal(RemovalMethod.Quarantine, finding.Method);
        Assert.Equal([folder, archive], FilesOf(finding));
    }

    [Fact]
    public void Bir_bölümü_okunamayan_hile_klasörü_işaretli_gelmez()
    {
        string folder = Path.Combine(_pc.Paths.LocalAppData, "Aimware");
        Sandbox.File(Path.Combine(folder, "settings.bin"));
        using IDisposable hidden = Sandbox.Hide(Sandbox.Folder(Path.Combine(folder, "kapalı")));

        Finding finding = Assert.Single(Scan());

        Assert.False(finding.Recommended);
        Assert.Contains("okunamadı", finding.Warning, StringComparison.Ordinal);
    }

    [Fact]
    public void Tek_kişilik_oyun_aracı_işaretli_gelmez()
    {
        Sandbox.File(Path.Combine(_pc.Paths.Downloads, "CheatEngine75.exe"));
        Sandbox.File(Path.Combine(_pc.Paths.Documents, "My Cheat Tables", "oyun.CT"));

        Finding finding = Assert.Single(Scan());

        Assert.Equal("Cheat Engine", finding.Title);
        Assert.Null(finding.Label);
        Assert.Equal(RiskLevel.Review, finding.Risk);
        Assert.False(finding.Recommended);
    }

    [Fact]
    public void Çalışan_aracın_uyarısı_vardır_ve_işaretli_gelmez()
    {
        string program = Sandbox.File(Path.Combine(_pc.Paths.Desktop, "Osiris", "Extreme Injector.exe"));

        Finding finding = Assert.Single(Scan(new InventorySources { Processes = new RunningProcesses(["Extreme Injector"], [program]) }));

        Assert.False(finding.Recommended);
        Assert.Contains("çalışıyor", finding.Warning, StringComparison.Ordinal);
    }

    [Fact]
    public void Kurulu_aracın_kaydı_da_gider_ama_işaretli_gelmez()
    {
        string folder = Path.Combine(_pc.Paths.ProgramFiles, "EngineOwning");
        Sandbox.File(Path.Combine(folder, "unins000.exe"));
        InstalledProgram program = Scans.Program("EngineOwning", folder);

        Finding finding = Assert.Single(Scan(new InventorySources { Programs = [program] }));

        Assert.False(finding.Recommended);
        Assert.True(finding.RequiresAdmin);
        Assert.Contains("kurulu", finding.Warning, StringComparison.Ordinal);
        Assert.Contains(new RegistryKeyTarget(program.Hive, program.View, program.KeyPath), finding.Targets);
    }

    [Fact]
    public void Aracın_hizmeti_görevi_açılış_kaydı_ve_kısayolu_birlikte_gider()
    {
        string program = Sandbox.File(Path.Combine(_pc.Paths.LocalAppData, "Nixware", "nixware.exe"));
        string shortcut = Sandbox.Shortcut(Path.Combine(_pc.Paths.Desktop, "Oyun.lnk"), program);
        var location = new RegistryStartupLocation(RegistryHive.CurrentUser, RegistryView.Registry64, StartupManager.RunKey, "onay");
        var sources = new InventorySources
        {
            Services = [new WindowsService("nxsvc", "nxsvc", Path.Combine(_pc.Paths.LocalAppData, "Nixware", "nx.sys"), IsDriver: true)],
            Tasks = [new ScheduledTask(@"\Nx", program, null, Enabled: true, StartsAtLogon: true, Author: null)],
            Startup =
            [
                new StartupEntry { Id = "1", Name = "Nx", Source = StartupSource.Registry, Enabled = true, ExecutablePath = program, Location = location },
            ],
        };

        Finding finding = Assert.Single(Scan(sources));

        Assert.True(finding.RequiresAdmin);
        Assert.Contains(shortcut, FilesOf(finding));
        // Dosyalar taşınmadan önce hizmet, görev ve açılış kaydı kaldırılır.
        Assert.Equal(
            [typeof(ServiceTarget), typeof(ScheduledTaskTarget), typeof(RegistryValueTarget), typeof(PathsTarget)],
            finding.Targets.Select(target => target.GetType()));
    }

    [Fact]
    public void Dosyası_silinmiş_aracın_sürücü_kaydı_ve_ayar_anahtarı_bulunur()
    {
        Finding finding = Assert.Single(Scan(
            new InventorySources { Services = [new WindowsService("CEDRIVER73", "CEDRIVER73", null, IsDriver: true)] },
            settingsKey: @"Software\Cheat Engine"));

        Assert.Equal("Cheat Engine", finding.Title);
        Assert.Equal([typeof(ServiceTarget), typeof(RegistryKeyTarget)], finding.Targets.Select(target => target.GetType()));
        Assert.Equal("Windows hizmeti: CEDRIVER73", finding.Location);
        Assert.Null(finding.LastActivity);
    }

    [Fact]
    public void Genel_bir_ad_ancak_çalışan_dosya_varsa_muhtemel_sayılır()
    {
        Sandbox.File(Path.Combine(_pc.Paths.LocalAppData, "Solara", "Solara.exe"));
        Sandbox.File(Path.Combine(_pc.Paths.Documents, "Fluxus", "ödev.docx"));

        Finding finding = Assert.Single(Scan());

        Assert.Equal("Solara", finding.Title);
        Assert.Equal("Muhtemel", finding.Label);
        Assert.False(finding.Recommended);
    }

    [Fact]
    public void Stand_klasörü_yalnızca_hilenin_alt_klasörü_varsa_bulunur()
    {
        Sandbox.File(Path.Combine(_pc.Paths.Documents, "Stand", "fuar.exe"));
        Assert.Empty(Scan());

        Sandbox.File(Path.Combine(_pc.Paths.RoamingAppData, "Stand", "Lua Scripts", "a.lua"));
        Assert.Equal(Path.Combine(_pc.Paths.RoamingAppData, "Stand"), Assert.Single(FilesOf(Assert.Single(Scan()))));
    }

    [Fact]
    public void Şifreli_nişan_ayarları_olan_klasör_bulunur()
    {
        string folder = Path.Combine(_pc.Paths.LocalAppData, "OrbitPremium");
        foreach (string preset in (string[])["Sert", "Orta", "Cok Yumusak"])
        {
            Sandbox.TextFile(Path.Combine(folder, preset + ".json"), "q8Zt-gizli-Yx2");
        }

        Finding finding = Assert.Single(Scan());

        Assert.Equal("OrbitPremium", finding.Title);
        Assert.Equal("Muhtemel", finding.Label);
        Assert.False(finding.Recommended);
        Assert.Contains("Sert", finding.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Ses_ya_da_ışık_programının_açık_ayarları_hile_sayılmaz()
    {
        foreach (string preset in (string[])["Soft", "Hard", "Smooth"])
        {
            Sandbox.TextFile(Path.Combine(_pc.Paths.LocalAppData, "IsikProgrami", "presets", preset + ".json"), "{ \"a\": 1 }");
        }

        Sandbox.TextFile(Path.Combine(_pc.Paths.LocalAppData, "IsikProgrami", "license.txt"), "MIT");

        Assert.Empty(Scan());
    }

    [Fact]
    public void Rastgele_adlı_yükleyici_klasörü_şüpheli_diye_gösterilir()
    {
        string folder = Path.Combine(_pc.Paths.LocalAppData, "ab3974edfd9b1116485ba884340b96f5");
        Sandbox.File(Path.Combine(folder, "Credentials.dat"));
        // Aynı biçimde adı olan ama giriş bilgisi taşımayan önbellek klasörü masumdur.
        Sandbox.File(Path.Combine(_pc.Paths.LocalAppData, "0a1b2c3d4e5f60718293a4b5c6d7e8f9", "cache.bin"));

        Finding finding = Assert.Single(Scan());

        Assert.Equal("Şüpheli", finding.Label);
        Assert.Equal(folder, finding.OpenablePath);
        Assert.False(finding.Recommended);
    }

    [Fact]
    public void Disk_kökündeki_enjeksiyon_kayıtları_tek_satırda_gösterilir()
    {
        Sandbox.File(Path.Combine(_pc.Paths.SystemDrive, "veh_all_calls.txt"));
        Sandbox.File(Path.Combine(_pc.Paths.SystemDrive, "diag_2_veh_registered.txt"));
        Sandbox.File(Path.Combine(_pc.Paths.SystemDrive, "AMD_RyzenMaster.log"));

        Finding finding = Assert.Single(Scan());

        Assert.Equal(2, FilesOf(finding).Count());
        Assert.Equal("Şüpheli", finding.Label);
        Assert.Contains("veh_all_calls.txt", finding.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Arşivin_içindeki_hile_açılmadan_bulunur()
    {
        string archive = Path.Combine(_pc.Paths.Downloads, "yeni.zip");
        using (ZipArchive zip = ZipFile.Open(archive, ZipArchiveMode.Create))
        {
            zip.CreateEntry("bin/kdmapper.exe");
        }

        string harmless = Path.Combine(_pc.Paths.Downloads, "fotograf.zip");
        using (ZipArchive zip = ZipFile.Open(harmless, ZipArchiveMode.Create))
        {
            zip.CreateEntry("aimbot.jpg");
        }

        Finding finding = Assert.Single(Scan());

        Assert.Equal(archive, Assert.Single(FilesOf(finding)));
        Assert.Contains("kdmapper.exe", finding.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Bozuk_arşiv_taramayı_durdurmaz()
    {
        Sandbox.File(Path.Combine(_pc.Paths.Downloads, "bozuk.zip"));
        Sandbox.File(Path.Combine(_pc.Paths.Downloads, "aimware.zip"));

        Assert.Equal("Aimware", Assert.Single(Scan()).Title);
    }

    [Fact]
    public void Adı_rastgele_ve_paketlenmiş_imzasız_program_şüphelidir()
    {
        Program(Path.Combine(_pc.Paths.Desktop, "XkJd92mNqP.exe"), ".vmp0");
        Program(Path.Combine(_pc.Paths.Desktop, "Kd82mXq91Z.exe"), ".text");
        Program(Path.Combine(_pc.Paths.Desktop, "kurulum.exe"), ".vmp0");

        Finding finding = Assert.Single(Scan());

        Assert.Equal("XkJd92mNqP.exe", finding.Title);
        Assert.Equal("Şüpheli", finding.Label);
    }

    [Fact]
    public void Hile_tablosu_içeriğinden_tanınır()
    {
        Sandbox.TextFile(Path.Combine(_pc.Paths.Downloads, "oyun.CT"), "<?xml version=\"1.0\"?><CheatTable CheatEngineTableVersion=\"45\">");
        Sandbox.TextFile(Path.Combine(_pc.Paths.Downloads, "rontgen.ct"), "başka bir program");

        Assert.Equal(Path.Combine(_pc.Paths.Downloads, "oyun.CT"), Assert.Single(FilesOf(Assert.Single(Scan()))));
    }

    [Fact]
    public void İmzalı_program_adı_benziyor_diye_önerilmez()
    {
        // Windows'un imzalı bir dosyasının kopyası.
        string signed = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet", "dotnet.exe");
        string copy = Path.Combine(_pc.Paths.Downloads, "Fortnite Loader.exe");
        Directory.CreateDirectory(_pc.Paths.Downloads);
        File.Copy(signed, copy);
        Sandbox.File(Path.Combine(_pc.Paths.Downloads, "Fortnite External Loader.exe"));

        Assert.Equal("Fortnite External Loader.exe", Assert.Single(Scan()).Title);
    }

    [Fact]
    public void Minecraft_hileleri_oyunun_klasöründe_aranır()
    {
        string minecraft = Path.Combine(_pc.Paths.RoamingAppData, ".minecraft");
        Sandbox.Folder(Path.Combine(minecraft, "wurst"));
        Sandbox.File(Path.Combine(minecraft, "mods", "modmenu-7.0.1.jar"));
        Sandbox.File(Path.Combine(minecraft, "mods", "meteor-client-0.5.4.jar"));
        // Aynı ad başka yerde bir şey anlatmaz.
        Sandbox.File(Path.Combine(_pc.Paths.Documents, "Wurst", "tarif.exe"));

        Assert.Equal(["Meteor Client", "Wurst"], Scan().Select(finding => finding.Title).Order());
    }

    [Fact]
    public void Counter_Strike_klasöründeki_hile_ayarları_muhtemel_diye_gösterilir()
    {
        string game = Path.Combine(_pc.Paths.SystemDrive, "SteamLibrary", "steamapps", "common", "Counter-Strike Global Offensive");
        Sandbox.File(Path.Combine(game, "nl", "ayar.cfg"));
        Sandbox.File(Path.Combine(game, "csgo", "pak01.vpk"));

        Finding finding = Assert.Single(Scan(new InventorySources { Games = [new InstalledGame("Counter-Strike 2", game, "730")] }));

        Assert.Equal("Neverlose", finding.Title);
        Assert.Equal("Muhtemel", finding.Label);
    }

    [Fact]
    public void Kurulu_oyunun_ve_projelerin_içine_girilmez()
    {
        string game = Path.Combine(_pc.Paths.Desktop, "Oyunum");
        Sandbox.File(Path.Combine(game, "mods", "aimbot.dll"));
        Sandbox.Folder(Path.Combine(_pc.Paths.Desktop, "Projem", ".git"));
        Sandbox.File(Path.Combine(_pc.Paths.Desktop, "Projem", "src", "wallhack.lua"));
        Sandbox.File(Path.Combine(_pc.Paths.Desktop, "Site", "node_modules", "cheat", "injector.exe"));

        Assert.Empty(Scan(new InventorySources { Games = [new InstalledGame("Oyunum", game, null)] }));
    }

    [Fact]
    public void Oyun_koruma_yazılımının_klasörleri_önerilmez()
    {
        Sandbox.File(Path.Combine(_pc.Paths.ProgramFilesX86, "EasyAntiCheat", "EasyAntiCheat.exe"));
        Sandbox.File(Path.Combine(_pc.Paths.RoamingAppData, "EasyAntiCheat", "loader.log"));
        Sandbox.File(Path.Combine(_pc.Paths.ProgramFiles, "FACEIT AC", "faceit.exe"));
        Sandbox.File(Path.Combine(_pc.Paths.LocalAppData, "BattlEye", "BEService.exe"));

        Assert.Empty(Scan());
    }
}
