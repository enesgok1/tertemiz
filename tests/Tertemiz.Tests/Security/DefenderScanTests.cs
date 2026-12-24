using Tertemiz.Core.Security;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Security;

public sealed class DefenderScanTests : IDisposable
{
    private readonly Sandbox _pc = new();

    public void Dispose() => _pc.Dispose();

    [Fact]
    public void Temiz_sonuc_temiz_gosterilir() =>
        Assert.Equal(DefenderVerdict.Clean, DefenderScan.Judge(0, "Scan finished.\r\nScanning C:\\x found no threats.\r\n").Verdict);

    [Fact]
    public void Bulunan_tehdidin_adi_okunur()
    {
        const string Output = """
            Scan starting...
            Scan finished.
            Scanning C:\x found 2 threats.

            <===========================LIST OF DETECTED THREATS==========================>
            ----------------------------- Threat information ------------------------------
            Threat                  : HackTool:Win32/Ornek
            Resources               : 2 total
                file                : C:\x\a.exe
                file                : C:\x\b.exe
            -------------------------------------------------------------------------------
            Threat                  : Trojan:Win64/Ornek!MTB
            """;

        DefenderResult result = DefenderScan.Judge(2, Output);

        Assert.Equal(DefenderVerdict.Threat, result.Verdict);
        Assert.Equal(["HackTool:Win32/Ornek", "Trojan:Win64/Ornek!MTB"], result.Threats);
    }

    [Fact]
    public void Tarama_hatasi_tehdit_diye_gosterilmez() =>
        Assert.Equal(DefenderVerdict.Failed, DefenderScan.Judge(2, "CmdTool: Failed with hr = 0x80508023.").Verdict);

    [Fact]
    public void En_yeni_defender_surumu_secilir()
    {
        string platform = Path.Combine(_pc.Paths.ProgramData, @"Microsoft\Windows Defender\Platform");
        Sandbox.File(Path.Combine(platform, @"4.18.9.1-0\MpCmdRun.exe"));
        Sandbox.File(Path.Combine(platform, @"4.18.25110.5-0\MpCmdRun.exe"));

        Assert.EndsWith(@"4.18.25110.5-0\MpCmdRun.exe", new DefenderScan(_pc.Paths).FindScanner(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Defender_kurulu_degilse_taranamadi_denir() =>
        Assert.Equal(DefenderVerdict.Failed, (await new DefenderScan(_pc.Paths).RunAsync(_pc.Root, CancellationToken.None)).Verdict);
}
