using Microsoft.Win32;
using Tertemiz.Core.Inventory;
using Tertemiz.Core.Programs;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Programs;

public sealed class AppRemovalTests : IDisposable
{
    private readonly Sandbox _pc = new();
    private readonly TestRegistry _registry = new();

    public void Dispose()
    {
        _registry.Dispose();
        _pc.Dispose();
    }

    private static InstalledProgram Program(string? uninstall, string key = @"Software\X\Program", bool isMsi = false) =>
        Scans.Program("Program", uninstall: uninstall) with { KeyPath = key, IsWindowsInstaller = isMsi };

    [Fact]
    public void Programın_kendi_kaldırıcısı_parametreleriyle_bulunur()
    {
        string remover = Sandbox.File(Path.Combine(_pc.Paths.ProgramFiles, "Program Adı", "unins000.exe"));

        RegisteredRemoval quoted = RegisteredRemoval.For(Program($"\"{remover}\" /SILENT /x=\"a b\""), _pc.Paths);
        RegisteredRemoval plain = RegisteredRemoval.For(Program(remover + " --uninstall"), _pc.Paths);

        Assert.Equal((remover, "/SILENT /x=\"a b\""), (quoted.Program, quoted.Arguments));
        Assert.Equal((remover, "--uninstall"), (plain.Program, plain.Arguments));
    }

    [Fact]
    public void Msi_programında_onar_penceresi_yerine_doğrudan_kaldırma_açılır()
    {
        const string Product = "{8F7B6A5C-1111-2222-3333-444455556666}";

        RegisteredRemoval removal = RegisteredRemoval.For(
            Program($"MsiExec.exe /I{Product}", @"Software\Uninstall\" + Product, isMsi: true), _pc.Paths);

        Assert.Equal(Path.Combine(_pc.Paths.Windows, "System32", "msiexec.exe"), removal.Program);
        Assert.Equal("/x " + Product, removal.Arguments, ignoreCase: true);
    }

    [Theory]
    [InlineData(@"C:\Yok\kaldir.exe /S")]
    [InlineData("winget uninstall --product-code x")]
    [InlineData(null)]
    public void Kaldırıcısı_bulunamayan_program_Windowsun_listesine_bırakılır(string? command) =>
        Assert.Equal(UninstallStart.WindowsList, RegisteredRemoval.For(Program(command), _pc.Paths).Start(_pc.Paths, isOverpowered: false));

    [Theory]
    [InlineData(RegistryHive.LocalMachine, @"Program Files\X\unins.exe", true)]
    [InlineData(RegistryHive.LocalMachine, @"ProgramData\Package Cache\{1}\setup.exe", true)]
    [InlineData(RegistryHive.LocalMachine, @"ProgramData\X\unins.exe", false)]
    [InlineData(RegistryHive.LocalMachine, @"Oyunlar\X\unins.exe", false)]
    [InlineData(RegistryHive.CurrentUser, @"Program Files\X\unins.exe", false)]
    public void Yönetici_izniyle_yalnızca_yöneticinin_değiştirebildiği_kaldırıcı_açılır(RegistryHive hive, string program, bool isOpened)
    {
        string remover = Path.Combine(_pc.Root, program);
        var removal = new RegisteredRemoval(remover, "/S", hive, RegistryView.Registry64, @"Software\X");
        var own = new UninstallStart(UninstallRoute.Uninstaller, remover, "/S");

        Assert.Equal(own, removal.Start(_pc.Paths, isOverpowered: false));
        Assert.Equal(isOpened ? own : UninstallStart.WindowsList, removal.Start(_pc.Paths, isOverpowered: true));
    }

    [Fact]
    public void Oyun_mağazası_yönetici_izniyle_açılmaz()
    {
        var steam = new SteamRemoval("620", @"C:\x.acf");
        var epic = new EpicRemoval(@"C:\x.item");

        Assert.Equal(new UninstallStart(UninstallRoute.Steam, "steam://uninstall/620"), steam.Start(_pc.Paths, isOverpowered: false));
        Assert.Equal(UninstallStart.WindowsList, steam.Start(_pc.Paths, isOverpowered: true));
        Assert.Equal(UninstallStart.WindowsList, (steam with { AppId = "620/../../run/5" }).Start(_pc.Paths, isOverpowered: false));
        Assert.Equal("com.epicgames.launcher://store/library", epic.Start(_pc.Paths, isOverpowered: false).Target);
        Assert.Equal(new UninstallStart(UninstallRoute.Epic, null), epic.Start(_pc.Paths, isOverpowered: true));
    }

    [Fact]
    public void Kaydı_silinen_program_kaldırılmış_sayılır()
    {
        _registry.Set("Duran", "DisplayName", "x");

        Assert.False(Removal("Duran").IsGone());
        Assert.True(Removal("Silinen").IsGone());

        RegisteredRemoval Removal(string key) =>
            new(null, "", RegistryHive.CurrentUser, RegistryView.Registry64, _registry.Path + @"\" + key);
    }

    [Fact]
    public void Oyun_kayıt_dosyası_silinince_kaldırılmış_sayılır_diski_yoksa_bilinmez()
    {
        string manifest = Sandbox.File(Path.Combine(_pc.Root, "appmanifest_1.acf"));

        Assert.False(new SteamRemoval("1", manifest).IsGone());
        Assert.True(new EpicRemoval(manifest + ".yok").IsGone());
        Assert.Null(new SteamRemoval("1", @"\\sunucu\steam\appmanifest_1.acf").IsGone());
    }
}
