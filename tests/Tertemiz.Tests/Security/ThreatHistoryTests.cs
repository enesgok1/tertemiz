using System.Globalization;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Security;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Security;

public sealed class ThreatHistoryTests : IDisposable
{
    private readonly Sandbox _pc = new();

    public void Dispose() => _pc.Dispose();

    [Theory]
    [InlineData(0, ThreatOutcome.Unfinished)]
    [InlineData(1, ThreatOutcome.Unfinished)]
    [InlineData(2, ThreatOutcome.Cleaned)]
    [InlineData(3, ThreatOutcome.Quarantined)]
    [InlineData(4, ThreatOutcome.Removed)]
    [InlineData(5, ThreatOutcome.Allowed)]
    [InlineData(6, ThreatOutcome.Blocked)]
    [InlineData(102, ThreatOutcome.Unfinished)]
    [InlineData(107, ThreatOutcome.Unfinished)]
    [InlineData(null, ThreatOutcome.Unfinished)]
    public void Windows_ın_sonucu_olduğu_gibi_aktarılır(int? status, ThreatOutcome outcome)
    {
        CaughtThreat threat = Assert.Single(ThreatHistory.Combine([Threat(7, "Trojan:Win32/Deneme")], [Detection(7, "20261224152519", status)]));
        Assert.Equal(outcome, threat.Outcome);
        Assert.Equal("Trojan:Win32/Deneme", threat.Name);
        Assert.False(threat.IsActive);
    }

    [Fact]
    public void En_yenisi_önde_gelir_etkin_olan_yalnızca_sonuncusudur()
    {
        IReadOnlyList<CaughtThreat> threats = ThreatHistory.Combine(
            [Threat(1, "Trojan:Win32/Bir", isActive: true), Threat(2, "HackTool:Win32/Iki")],
            [Detection(1, "20261101100000"), Detection(2, "20261201100000"), Detection(1, "20261224100000")]);
        Assert.Equal(["Trojan:Win32/Bir", "HackTool:Win32/Iki", "Trojan:Win32/Bir"], threats.Select(threat => threat.Name));
        Assert.Equal([true, false, false], threats.Select(threat => threat.IsActive));
    }

    [Fact]
    public void Ayrıntısı_silinmiş_tehdit_hâlâ_etkinse_listede_kalır()
    {
        CaughtThreat threat = Assert.Single(ThreatHistory.Combine(
            [Threat(1, "Trojan:Win32/Bir", isActive: true, @"file:_C:\yok\bir.exe"), Threat(2, "Trojan:Win32/Eski")], []));
        Assert.True(threat.IsActive);
        Assert.Null(threat.Time);
        Assert.Equal([@"C:\yok\bir.exe"], threat.Files);
    }

    [Fact]
    public void Dosyalar_adressiz_ve_tekrarsız_yazılır_yerinde_duranlar_ayrılır()
    {
        string kept = Sandbox.TextFile(Path.Combine(_pc.Root, "duran.txt"), "zararsız");
        string gone = Path.Combine(_pc.Root, "giden.zip");
        CaughtThreat threat = Assert.Single(ThreatHistory.Combine(
            [Threat(1, "Trojan:Win32/Bir")],
            [
                Detection(
                    1,
                    "20261224152519",
                    3,
                    $"containerfile:_{gone}",
                    $"file:_{gone}->klasor/icerdeki.exe",
                    $"webfile:_{gone}|https://ornek.example/indir?kisi=1|pid:1,ProcessStart:2",
                    $"file:_{kept}",
                    @"regkey:_HKCU@S-1-5-21\SOFTWARE\Deneme",
                    "CmdLine:_komut"),
            ]));
        Assert.Equal([gone, kept], threat.Files);
        Assert.Equal([kept], threat.Remaining);
    }

    [Theory]
    [InlineData("Trojan:Win32/Wacatac.B!ml", "Truva atı")]
    [InlineData("TrojanDownloader:JS/Deneme", "Truva atı")]
    [InlineData("TrojanSpy:Win32/Deneme", "Casus yazılım")]
    [InlineData("PUA:Win32/Deneme", "İstenmeyen program")]
    [InlineData("PUADlManager:Win32/Deneme", "İstenmeyen program")]
    [InlineData("HackTool:Win32/Deneme", "Korsan araç (crack, hile, anahtar üretici)")]
    [InlineData("YeniTur:Win32/Deneme", "Zararlı yazılım")]
    [InlineData("", "Zararlı yazılım")]
    public void Türü_Türkçe_yazılır(string name, string kind) =>
        Assert.Equal(kind, new CaughtThreat(name, null, ThreatOutcome.Removed, false, [], []).Kind);

    /// <summary>Defender'ın kapalı olduğu bilgisayarda da hata vermez.</summary>
    [Fact]
    public void Gerçek_bilgisayarda_hatasız_okunur()
    {
        IReadOnlyList<CaughtThreat>? threats = ThreatHistory.Read();
        Assert.True(threats is null || threats.All(threat => threat.Name.Length > 0 && threat.Time is null or { Year: > 2000 }));
    }

    private static ManagementRow Threat(int id, string name, bool isActive = false, params string[] resources) => new(new Dictionary<string, object?>
    {
        ["ThreatID"] = id.ToString(CultureInfo.InvariantCulture),
        ["ThreatName"] = name,
        ["IsActive"] = isActive,
        ["Resources"] = resources,
    });

    private static ManagementRow Detection(int id, string time, int? status = 4, params string[] resources) => new(new Dictionary<string, object?>
    {
        ["ThreatID"] = id.ToString(CultureInfo.InvariantCulture),
        ["InitialDetectionTime"] = time + ".000000+000",
        ["ThreatStatusID"] = status,
        ["Resources"] = resources,
    });
}
