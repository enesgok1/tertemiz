using Microsoft.Win32;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Safety;

public sealed class RegistryGuardTests
{
    private const string Run = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string Uninstall = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    private static bool Allows(CleanupTarget target) => RegistryGuard.Windows.CanRemove(target).Allowed;

    private static RegistryValueTarget Value(string key, string name) => new(RegistryHive.CurrentUser, RegistryView.Registry64, key, name);

    private static RegistryKeyTarget Key(string path, RegistryHive hive = RegistryHive.CurrentUser) => new(hive, RegistryView.Registry64, path);

    [Fact]
    public void Uygulamanın_önerdiği_kayıtlar_silinebilir()
    {
        Assert.True(Allows(Value(Run, "Eski Program")));
        Assert.True(Allows(Key(Uninstall + @"\{0000-1111}")));
        Assert.True(Allows(Key(Uninstall + @"\Eski Program", RegistryHive.LocalMachine)));
        Assert.True(Allows(Key(@"Software\Cheat Engine")));
        Assert.True(Allows(new ScheduledTaskTarget(@"\Eski\Güncelleyici")));
        Assert.True(Allows(new ServiceTarget("CEDRIVER73")));
    }

    [Fact]
    public void Başka_hiçbir_kayda_dokunulamaz()
    {
        Assert.False(Allows(Value(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon", "Shell")));
        Assert.False(Allows(Value(Run, "")));
        Assert.False(Allows(Key(Run)));
        Assert.False(Allows(Key(Uninstall)));
        Assert.False(Allows(Key(Uninstall + "\\")));
        Assert.False(Allows(Key(Uninstall + @"\Program\Alt")));
        Assert.False(Allows(Key(@"Software")));
        Assert.False(Allows(Key(@"Software\Cheat Engine", RegistryHive.LocalMachine)));
        Assert.False(Allows(Key(@"Software\Microsoft")));
    }

    [Fact]
    public void Windowsun_görevleri_ve_oyun_koruma_hizmetleri_korunur()
    {
        Assert.False(Allows(new ScheduledTaskTarget(@"\Microsoft\Windows\Defrag\ScheduledDefrag")));
        Assert.False(Allows(new ScheduledTaskTarget("\\")));
        Assert.False(Allows(new ServiceTarget("EasyAntiCheat_EOS")));
        Assert.False(Allows(new ServiceTarget("vgk")));
        Assert.False(Allows(new ServiceTarget("BEService")));
        Assert.False(Allows(new ServiceTarget(@"a\Parameters")));
        Assert.False(Allows(new ServiceTarget(" ")));
    }

    [Theory]
    [InlineData("Dhcp")]
    [InlineData("WinDefend")]
    [InlineData("Tcpip")]
    [InlineData("disk")]
    public void Windowsun_çalışan_hizmet_ve_sürücüleri_korunur(string name) => Assert.False(Allows(new ServiceTarget(name)));

    [Fact]
    public void Hizmet_ancak_programı_yoksa_ya_da_onunla_birlikte_gidiyorsa_silinir()
    {
        using var pc = new Sandbox();
        string program = Sandbox.File(Path.Combine(pc.Paths.ProgramFiles, "Program", "hizmet.exe"));
        string missing = Path.Combine(pc.Paths.ProgramFiles, "Program", "silinmiş.exe");
        bool Allowed(string? executable, params string[] removedTogether) =>
            new RegistryGuard([], Uninstall, new HashSet<string>(), name => new WindowsService(name, name, executable, IsDriver: false))
                .CanRemove(new ServiceTarget("Deneme"), removedTogether).Allowed;

        Assert.True(Allowed(missing));
        Assert.True(Allowed(program, Path.GetDirectoryName(program)!));
        Assert.False(Allowed(program));
        Assert.False(Allowed(program, Path.Combine(pc.Paths.ProgramFiles, "Başka Program")));
        Assert.False(Allowed(null));
    }

    [Fact]
    public void Dosya_hedefleri_bu_kapıdan_geçmez()
    {
        Assert.False(Allows(new PathsTarget([], RemovalMethod.Quarantine)));
        Assert.False(Allows(new SweepTarget([])));
    }
}
