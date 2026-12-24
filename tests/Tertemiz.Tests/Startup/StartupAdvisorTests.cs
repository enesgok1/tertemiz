using Tertemiz.Core.Platform;
using Tertemiz.Core.Startup;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Startup;

public sealed class StartupAdvisorTests : IDisposable
{
    private readonly Sandbox _pc = new();
    private readonly StartupAdvisor _advisor;

    public StartupAdvisorTests() => _advisor = new StartupAdvisor(_pc.Paths);

    public void Dispose() => _pc.Dispose();

    [Theory]
    [InlineData("MicrosoftEdgeUpdateTaskMachineCore{87C2B909-EFF0-490A-BEA7-28C097C577FE}", "MicrosoftEdgeUpdateTaskMachineCore")]
    [InlineData("OneDrive Startup Task-S-1-5-21-642999-196630-250433-1002", "OneDrive Startup Task")]
    [InlineData("GoogleUpdaterTaskSystem160.0.8193.0{E6AEC22A-0402-44C2-A031-69D01EB109B2}", "GoogleUpdaterTaskSystem")]
    [InlineData("Steam", "Steam")]
    [InlineData("{87C2B909-EFF0-490A-BEA7-28C097C577FE}", "{87C2B909-EFF0-490A-BEA7-28C097C577FE}")]
    public void Ad_icindeki_kimlikler_gosterilmez(string raw, string shown) => Assert.Equal(shown, StartupAdvisor.Clean(raw));

    [Fact]
    public void Bilinen_program_adi_ve_onerisiyle_gosterilir()
    {
        StartupInfo info = Describe("Steam", @"Steam\steam.exe");

        Assert.Equal("Steam", info.Name);
        Assert.Equal(StartupAdvice.CanDisable, info.Advice);
    }

    [Fact]
    public void Hile_korumasi_acik_kalsin_denir() =>
        Assert.Equal(StartupAdvice.Keep, Describe("Riot Vanguard", @"Riot Vanguard\vgtray.exe").Advice);

    [Fact]
    public void Baska_programla_baslatilan_asil_programa_bakilir()
    {
        string updater = Sandbox.File(Path.Combine(_pc.Paths.LocalAppData, @"Discord\Update.exe"));

        StartupInfo info = _advisor.Describe(Entry("Discord", updater, $"\"{updater}\" --processStart Discord.exe"));

        Assert.Equal("Discord", info.Name);
        Assert.Equal(StartupAdvice.CanDisable, info.Advice);
    }

    [Fact]
    public void Bilinmeyen_program_icin_oneri_uydurulmaz()
    {
        StartupInfo info = Describe("Bilinmeyen", @"Bilinmeyen\bilinmeyen.exe");

        Assert.Equal(StartupAdvice.YourCall, info.Advice);
        Assert.DoesNotContain("İmzasız", info.Explanation, StringComparison.Ordinal);
    }

    [Fact]
    public void Kullanici_klasorundeki_imzasiz_programda_uyarilir()
    {
        string program = Sandbox.File(Path.Combine(_pc.Paths.RoamingAppData, @"x7f\svc.exe"));

        Assert.Contains("İmzasız", _advisor.Describe(Entry("svc", program)).Explanation, StringComparison.Ordinal);
    }

    [Fact]
    public void Programi_silinmis_kayit_belirtilir()
    {
        StartupInfo info = _advisor.Describe(Entry("Eski", Path.Combine(_pc.Paths.ProgramFiles, @"Eski\eski.exe")));

        Assert.True(info.IsMissing);
        Assert.Equal(StartupAdvice.CanDisable, info.Advice);
    }

    [Fact]
    public void Bellek_ayni_klasordeki_yardimcilarla_birlikte_sayilir()
    {
        string steam = Path.Combine(_pc.Paths.ProgramFilesX86, @"Steam\steam.exe");
        ProgramUsage[] usage =
        [
            Usage(steam, 100),
            Usage(Path.Combine(_pc.Paths.ProgramFilesX86, @"Steam\bin\cef\steamwebhelper.exe"), 50),
            Usage(Path.Combine(_pc.Paths.ProgramFilesX86, @"SteamOneri\oneri.exe"), 900),
        ];

        Assert.Equal(150, _advisor.MemoryOf(Entry("Steam", steam), usage));
    }

    [Fact]
    public void Windows_klasorundeki_programda_yalnizca_kendisi_sayilir()
    {
        string tray = Path.Combine(_pc.Paths.Windows, @"System32\SecurityHealthSystray.exe");
        ProgramUsage[] usage = [Usage(tray, 10), Usage(Path.Combine(_pc.Paths.Windows, @"System32\svchost.exe"), 900)];

        Assert.Equal(10, _advisor.MemoryOf(Entry("SecurityHealth", tray), usage));
    }

    private StartupInfo Describe(string name, string programInProgramFiles) =>
        _advisor.Describe(Entry(name, Sandbox.File(Path.Combine(_pc.Paths.ProgramFiles, programInProgramFiles))));

    private static StartupEntry Entry(string name, string program, string? command = null) => new()
    {
        Id = name,
        Name = name,
        Source = StartupSource.Registry,
        ExecutablePath = program,
        Command = command ?? program,
    };

    private static ProgramUsage Usage(string path, long memory) => new(Path.GetFileName(path), path, memory, 0, IsWindows: false);
}
