using Tertemiz.Core.Programs;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Programs;

public sealed class RunHistoryTests
{
    private const string Volume = @"\Device\HarddiskVolume3";

    private static readonly DateTime Now = new(2026, 12, 24, 18, 0, 0, DateTimeKind.Utc);

    private static RunHistory Read(params (string FileName, DateTime TimeUtc)[] files) =>
        new(files, Now, drive => drive == 'C' ? Volume : null);

    private static string Record(string program, string? shownName = null, uint offset = 0) =>
        $"{shownName ?? Path.GetFileName(program).ToUpperInvariant()}-{RunHistory.Code((Volume + program[2..]).ToUpperInvariant()) + offset:X8}.pf";

    [Theory]
    [InlineData(@"\DEVICE\HARDDISKVOLUME2\WINDOWS\SYSTEM32\CMD.EXE", 0x4A81B364)]
    [InlineData(@"\DEVICE\HARDDISKVOLUME3\WINDOWS\SYSTEM32\CMD.EXE", 0x0BD30981)]
    [InlineData(@"\DEVICE\HARDDISKVOLUME3\WINDOWS\EXPLORER.EXE", 0xD5E97654)]
    public void Yolun_kodu_Windowsun_gerçekte_yazdığıyla_aynı(string path, uint code) => Assert.Equal(code, RunHistory.Code(path));

    [Fact]
    public void Aynı_adlı_iki_programdan_doğru_klasördeki_bulunur()
    {
        DateTime mine = Now.AddDays(-40), other = Now.AddHours(-1);
        RunHistory history = Read(
            (Record(@"C:\Oyunlar\Eski\launcher.exe"), mine),
            (Record(@"C:\Oyunlar\Yeni\launcher.exe"), other));

        Assert.Equal(mine.ToLocalTime(), history.LastRun([@"c:\oyunlar\eski\Launcher.exe"]));
        Assert.Equal(other.ToLocalTime(), history.LastRun([@"C:\Oyunlar\Eski\launcher.exe", @"C:\Oyunlar\Yeni\launcher.exe"]));
        Assert.Null(history.LastRun([@"C:\Oyunlar\Baska\launcher.exe"]));
    }

    [Fact]
    public void Uzun_adın_kesilmesi_ve_yardımcı_süreçlerin_eklediği_sayı_bilinir()
    {
        const string LongName = @"C:\Oyun\TheIsleClient-Win64-Shipping-Final.exe", Browser = @"C:\Tarayici\chrome.exe";
        RunHistory history = Read(
            (Record(LongName, "THEISLECLIENT-WIN64-SHIPPING-"), Now.AddDays(-2)),
            (Record(Browser, offset: 8), Now.AddDays(-1)));

        Assert.NotNull(history.LastRun([LongName]));
        Assert.NotNull(history.LastRun([Browser]));
    }

    [Fact]
    public void Windows_kayıt_tutmayı_bırakmışsa_eski_tarihler_kullanılmaz()
    {
        RunHistory history = Read((Record(@"C:\Oyun\oyun.exe"), Now.AddDays(-10)));

        Assert.False(history.IsKnown);
        Assert.Null(history.LastRun([@"C:\Oyun\oyun.exe"]));
    }

    [Fact]
    public void Tanınmayan_dosya_adı_ve_bilinmeyen_disk_hata_vermez()
    {
        RunHistory history = Read(
            ("Layout.ini", Now), ("OYUN.EXE.pf", Now), ("OYUN.EXE-XYZ.pf", Now), (Record(@"C:\Oyun\oyun.exe"), Now));

        Assert.True(history.IsKnown);
        Assert.Null(history.LastRun([@"Q:\Oyun\oyun.exe", @"\\sunucu\oyun.exe", "oyun.exe"]));
    }

    [Fact]
    public void Klasör_okunamıyorsa_bilinmiyor_denir()
    {
        using var pc = new Sandbox();

        Assert.False(RunHistory.Read(pc.Paths, Now).IsKnown);
    }
}
