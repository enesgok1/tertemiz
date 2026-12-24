using Microsoft.Win32;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Startup;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Startup;

public sealed class StartupManagerTests : IDisposable
{
    private readonly Sandbox _pc = new();
    private readonly TestRegistry _registry = new();
    private readonly StartupManager _manager;

    public StartupManagerTests()
    {
        var location = new RegistryStartupLocation(
            RegistryHive.CurrentUser, RegistryView.Registry64, _registry.Path + @"\Run", _registry.Path + @"\Approved");
        _manager = new StartupManager(_pc.Paths, [location], _registry.Path + @"\ApprovedFolder");
    }

    public void Dispose()
    {
        _pc.Dispose();
        _registry.Dispose();
    }

    private StartupEntry Single() => Assert.Single(_manager.List([]));

    [Fact]
    public void Kayıt_defterindeki_başlangıç_programı_kapatılıp_geri_açılır()
    {
        _registry.Set("Run", "Örnek", "\"C:\\Yok\\ornek.exe\" --gizli");
        StartupEntry entry = Single();
        Assert.True(entry.Enabled);
        Assert.Equal(@"C:\Yok\ornek.exe", entry.ExecutablePath);

        Assert.True(_manager.SetEnabled(entry, enabled: false));
        Assert.False(Single().Enabled);
        // Kayıt silinmez: Görev Yöneticisi'nden de geri açılabilsin.
        Assert.NotNull(_registry.Get("Run", "Örnek"));

        Assert.True(_manager.SetEnabled(entry, enabled: true));
        Assert.True(Single().Enabled);
    }

    [Fact]
    public void Görev_Yöneticisinin_kapattığı_girdi_kapalı_görünür()
    {
        _registry.Set("Run", "Örnek", @"C:\Yok\ornek.exe");
        _registry.Set("Approved", "Örnek", new byte[] { 3, 0, 0, 0, 1, 2, 3, 4, 5, 6, 7, 8 });

        Assert.False(Single().Enabled);
    }

    [Fact]
    public void Başlangıç_klasöründeki_kısayol_listelenir_ve_kapatılır()
    {
        string target = Sandbox.File(Path.Combine(_pc.Root, "Araç", "arac.exe"));
        string link = Sandbox.Shortcut(Path.Combine(_pc.Paths.Startup, "Araç.lnk"), target, "-x");
        Sandbox.TextFile(Path.Combine(_pc.Paths.Startup, "desktop.ini"), "[x]");

        StartupEntry entry = Single();
        Assert.Equal("Araç", entry.Name);
        Assert.Equal(target, entry.ExecutablePath);

        Assert.True(_manager.SetEnabled(entry, enabled: false));
        Assert.False(Single().Enabled);
        Assert.True(File.Exists(link));
    }

    [Fact]
    public void Yalnızca_açılışta_çalışan_görevler_listelenir()
    {
        IReadOnlyList<StartupEntry> entries = _manager.List(
        [
            new ScheduledTask(@"\Acilis", @"C:\a.exe", "-b", Enabled: true, StartsAtLogon: true, Author: null),
            new ScheduledTask(@"\Haftalik", @"C:\b.exe", null, Enabled: true, StartsAtLogon: false, Author: null),
        ]);

        StartupEntry entry = Assert.Single(entries);
        Assert.Equal("Acilis", entry.Name);
        Assert.Equal(@"C:\a.exe -b", entry.Command);
        Assert.True(entry.RequiresAdmin);
    }
}
