using Microsoft.Win32;
using Tertemiz.Core.Inventory;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Inventory;

public sealed class InstalledProgramsTests : IDisposable
{
    private readonly TestRegistry _registry = new();

    public void Dispose() => _registry.Dispose();

    private List<InstalledProgram> Read() => InstalledPrograms.Read(RegistryHive.CurrentUser, RegistryView.Registry64, _registry.Path);

    [Fact]
    public void Kurulum_kaydı_temizlenerek_okunur()
    {
        _registry.Set("Program", "DisplayName", " Örnek Program ");
        _registry.Set("Program", "Publisher", "Örnek AŞ");
        _registry.Set("Program", "InstallLocation", "\"C:\\Program Files\\Örnek\\\"");
        _registry.Set("Program", "DisplayIcon", @"C:\Program Files\Örnek\ornek.exe,0");
        _registry.Set("Program", "UninstallString", "\"C:\\Program Files\\Örnek\\kaldir.exe\" /S");

        InstalledProgram program = Assert.Single(Read());

        Assert.Equal("Örnek Program", program.Name);
        Assert.Equal(@"C:\Program Files\Örnek", program.InstallLocation);
        Assert.Equal(@"C:\Program Files\Örnek\ornek.exe", program.IconPath);
        Assert.Equal(@"C:\Program Files\Örnek\kaldir.exe", program.UninstallerPath);
        Assert.Equal(_registry.Path + @"\Program", program.KeyPath);
        Assert.False(program.IsWindowsInstaller);
        Assert.False(program.IsHidden);
    }

    [Fact]
    public void Bildirilen_boyut_bayta_çevrilir_kaldırılamayan_program_işaretlenir()
    {
        _registry.Set("Program", "DisplayName", "Büyük Program");
        _registry.Set("Program", "EstimatedSize", unchecked((int)3_000_000_000));
        _registry.Set("Kalici", "DisplayName", "Kalıcı Program");
        _registry.Set("Kalici", "NoRemove", 1);

        Dictionary<string, InstalledProgram> programs = Read().ToDictionary(program => program.Name);

        Assert.Equal(3_000_000_000L * 1024, programs["Büyük Program"].EstimatedSize);
        Assert.False(programs["Büyük Program"].IsPermanent);
        Assert.Equal(0, programs["Kalıcı Program"].EstimatedSize);
        Assert.True(programs["Kalıcı Program"].IsPermanent);
    }

    [Fact]
    public void Eğik_çizgiyle_yazılmış_klasör_Windowsun_yazımına_çevrilir()
    {
        _registry.Set("Oyun", "DisplayName", "Oyun");
        _registry.Set("Oyun", "InstallLocation", "D:/Oyunlar/Oyun/");

        Assert.Equal(@"D:\Oyunlar\Oyun", Assert.Single(Read()).InstallLocation);
    }

    [Fact]
    public void Msi_kurulumu_ve_gizli_bileşen_ayırt_edilir_adsız_kayıt_atlanır()
    {
        _registry.Set("Msi", "DisplayName", "Msi Program");
        _registry.Set("Msi", "UninstallString", "MsiExec.exe /X{0000}");
        _registry.Set("Gizli", "DisplayName", "Yardımcı bileşen");
        _registry.Set("Gizli", "SystemComponent", 1);
        _registry.Set("Adsiz", "Publisher", "x");

        Dictionary<string, InstalledProgram> programs = Read().ToDictionary(program => program.Name);

        Assert.Equal(2, programs.Count);
        Assert.True(programs["Msi Program"].IsWindowsInstaller);
        Assert.True(programs["Yardımcı bileşen"].IsHidden);
    }
}
