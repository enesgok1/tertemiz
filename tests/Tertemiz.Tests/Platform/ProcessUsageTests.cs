using Tertemiz.Core.Platform;

namespace Tertemiz.Tests.Platform;

public sealed class ProcessUsageTests
{
    [Fact]
    public async Task Calisan_programlar_bellek_ve_islemci_kullanimiyla_listelenir()
    {
        IReadOnlyList<ProgramUsage> usage = await ProcessUsage.MeasureAsync(
            KnownPaths.ForThisComputer(), TimeSpan.FromMilliseconds(50), CancellationToken.None);

        ProgramUsage self = Assert.Single(usage, program => string.Equals(program.Path, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase));
        Assert.True(self.Memory > 1024 * 1024);
        Assert.False(self.IsWindows);
        Assert.Contains(usage, program => program.IsWindows);
        Assert.All(usage, program => Assert.InRange(program.Cpu, 0, 1));
        Assert.Equal(usage.OrderByDescending(program => program.Memory), usage);
    }

    [Theory]
    [InlineData(@"C:\Windows\explorer.exe", true)]
    [InlineData(@"C:\ProgramData\Microsoft\Windows Defender\Platform\4.18.1\MsMpEng.exe", true)]
    [InlineData(@"C:\Program Files\Windows Defender\MsMpEng.exe", true)]
    [InlineData(@"C:\Program Files\Microsoft VS Code\Code.exe", false)]
    [InlineData(@"C:\ProgramData\Baska\program.exe", false)]
    public void Windowsun_parcasi_olan_program_taninir(string path, bool expected)
    {
        KnownPaths paths = KnownPaths.ForThisComputer() with
        {
            Windows = @"C:\Windows",
            ProgramData = @"C:\ProgramData",
            ProgramFiles = @"C:\Program Files",
        };
        Assert.Equal(expected, ProcessUsage.IsPartOfWindows(path, paths));
    }

    [Fact]
    public async Task Olcum_iptal_edilebilir()
    {
        using var stop = new CancellationTokenSource();
        await stop.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => ProcessUsage.MeasureAsync(KnownPaths.ForThisComputer(), TimeSpan.FromMinutes(1), stop.Token));
    }
}
