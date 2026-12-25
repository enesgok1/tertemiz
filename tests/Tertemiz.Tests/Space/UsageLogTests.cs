using Tertemiz.Core.Platform;
using Tertemiz.Core.Space;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Space;

public sealed class UsageLogTests : IDisposable
{
    private static readonly DateOnly s_today = new(2026, 12, 24);

    private readonly Sandbox _sandbox = new();
    private readonly UsageLog _log;

    public UsageLogTests() => _log = new UsageLog(_sandbox.Paths);

    public void Dispose() => _sandbox.Dispose();

    private static DriveUsage Drive(long used, string name = "C:", long total = 1000) => new(name, "Test", total, total - used);

    [Fact]
    public void Kayit_yoksa_degisim_bilinmez()
    {
        Assert.Null(_log.FindChange(Drive(100), s_today));

        _log.Record([Drive(100)], s_today);

        Assert.Null(_log.FindChange(Drive(150), s_today));
    }

    [Fact]
    public void Degisim_en_az_otuz_gun_onceki_kayda_gore_soylenir()
    {
        _log.Record([Drive(100)], s_today.AddDays(-50));
        _log.Record([Drive(200)], s_today.AddDays(-31));
        _log.Record([Drive(500)], s_today.AddDays(-2));

        Assert.Equal(new UsageChange(31, 400), _log.FindChange(Drive(600), s_today));
    }

    [Fact]
    public void Kayit_yeniyse_en_eskisine_gore_soylenir()
    {
        _log.Record([Drive(700)], s_today.AddDays(-5));
        _log.Record([Drive(500)], s_today.AddDays(-2));

        Assert.Equal(new UsageChange(5, -100), _log.FindChange(Drive(600), s_today));
    }

    [Fact]
    public void Gunun_ilk_kaydi_degismez()
    {
        _log.Record([Drive(100)], s_today.AddDays(-1));
        _log.Record([Drive(900), Drive(50, "D:")], s_today.AddDays(-1));

        Assert.Equal(new UsageChange(1, 20), _log.FindChange(Drive(120), s_today));
        Assert.Equal(new UsageChange(1, 0), _log.FindChange(Drive(50, "D:"), s_today));
    }

    [Fact]
    public void Baska_diskin_kaydiyla_karsilastirilmaz()
    {
        _log.Record([Drive(100)], s_today.AddDays(-5));

        Assert.Null(_log.FindChange(Drive(100, "D:"), s_today));
        Assert.Null(_log.FindChange(Drive(100, total: 2000), s_today));
    }

    [Fact]
    public void Cok_eski_ve_gelecekte_kalan_kayitlar_atilir()
    {
        _log.Record([Drive(100)], s_today.AddDays(-300));
        _log.Record([Drive(100)], s_today.AddDays(40));
        _log.Record([Drive(100)], s_today);

        string text = File.ReadAllText(Path.Combine(_sandbox.Paths.AppHome, "doluluk.json"));
        Assert.Contains("2026-12-24", text);
        Assert.Equal(1, text.Split("Day").Length - 1);
    }
}
