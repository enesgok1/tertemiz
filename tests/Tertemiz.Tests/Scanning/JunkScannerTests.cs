using Tertemiz.Core.Inventory;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;
using Tertemiz.Core.Scanning.Junk;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Scanning;

public sealed class JunkScannerTests : IDisposable
{
    private const int TwoMegabytes = 2 * 1024 * 1024;

    private readonly Sandbox _pc = new();

    public void Dispose() => _pc.Dispose();

    private IReadOnlyList<Finding> Scan(InventorySources? sources = null) => Scans.Run(new JunkScanner(), _pc, sources);

    private void Clean(Finding finding)
    {
        var deleter = new SafeDeleter(_pc.Guard);
        foreach (MeasuredSweep measured in finding.Targets.OfType<SweepTarget>().SelectMany(target => target.Sweeps))
        {
            Assert.Null(deleter.Sweep(measured.Sweep, Sandbox.Now).Refusal);
        }
    }

    [Fact]
    public void Geçici_klasörde_yalnızca_eski_dosyalar_sayılır()
    {
        Sandbox.File(Path.Combine(_pc.Paths.Temp, "eski.tmp"), TwoMegabytes, ageDays: 5);
        Sandbox.File(Path.Combine(_pc.Paths.Temp, "yeni.tmp"), TwoMegabytes);

        Finding finding = Assert.Single(Scan());

        Assert.Equal("cop:gecici", finding.Key);
        Assert.Equal(TwoMegabytes, finding.Size);
        Assert.Equal(1, finding.FileCount);
        Assert.Equal(RemovalMethod.Permanent, finding.Method);
    }

    [Fact]
    public void Bir_megabayttan_küçük_kaynak_listeyi_kalabalıklaştırmaz()
    {
        Sandbox.File(Path.Combine(_pc.Paths.Temp, "eski.tmp"), 1000, ageDays: 5);

        Assert.Empty(Scan());
    }

    [Fact]
    public void Tarayıcıda_yalnızca_önbellek_silinir_şifre_geçmiş_ve_oturum_kalır()
    {
        string profile = Path.Combine(_pc.Paths.LocalAppData, "Google", "Chrome", "User Data", "Default");
        string cache = Sandbox.File(Path.Combine(profile, "Cache", "Cache_Data", "f_0001"), TwoMegabytes);
        string[] personal =
        [
            .. ((string[])
            [
                @"Login Data", @"History", @"Bookmarks", @"Preferences", @"Web Data", @"Network\Cookies",
                @"Local Storage\leveldb\a.ldb", @"IndexedDB\b.ldb", @"Extensions\abc\1.0\manifest.json", @"Sessions\Session_1",
                @"Service Worker\CacheStorage\x\y",
            ]).Select(name => Sandbox.File(Path.Combine(profile, name), 5000, ageDays: 300)),
        ];

        Finding finding = Assert.Single(Scan());
        Clean(finding);

        Assert.Equal(FindingCategory.BrowserCache, finding.Category);
        Assert.Equal(TwoMegabytes, finding.Size);
        Assert.False(File.Exists(cache));
        Assert.All(personal, file => Assert.True(File.Exists(file), file));
    }

    [Fact]
    public void Discord_benzeri_programlar_düzeninden_tanınır_oturum_bilgisi_kalır()
    {
        string discord = Path.Combine(_pc.Paths.RoamingAppData, "discord");
        Sandbox.File(Path.Combine(discord, "Code Cache", "js", "a"), TwoMegabytes);
        string session = Sandbox.File(Path.Combine(discord, "Local Storage", "leveldb", "a.ldb"), TwoMegabytes);

        Finding finding = Assert.Single(Scan());
        Clean(finding);

        Assert.Equal("Discord önbelleği", finding.Title);
        Assert.True(File.Exists(session));
    }

    [Fact]
    public void Açık_programın_önbelleği_kapatma_uyarısıyla_gelir()
    {
        string chrome = Path.Combine(_pc.Paths.LocalAppData, "Google", "Chrome", "User Data");
        Sandbox.File(Path.Combine(chrome, "Default", "Cache", "a"), TwoMegabytes);

        Finding finding = Assert.Single(Scan(new InventorySources { Processes = new RunningProcesses(["chrome"], []) }));

        Assert.Contains("açık", finding.Warning, StringComparison.Ordinal);
        Assert.Contains("chrome", Assert.IsType<SweepTarget>(finding.Targets[0]).BlockingProcesses);
    }

    [Fact]
    public void Oyunun_günlüğü_sayılır_kaydına_ve_ayarına_dokunulmaz()
    {
        string game = Path.Combine(_pc.Paths.LocalAppData, "BirOyun", "Saved");
        Sandbox.File(Path.Combine(game, "Logs", "oyun.log"), TwoMegabytes, ageDays: 30);
        string save = Sandbox.File(Path.Combine(game, "SaveGames", "kayit.sav"), TwoMegabytes, ageDays: 30);
        string settings = Sandbox.File(Path.Combine(game, "Config", "ayar.ini"), TwoMegabytes, ageDays: 30);

        Finding finding = Assert.Single(Scan());
        Clean(finding);

        Assert.Equal(TwoMegabytes, finding.Size);
        Assert.True(File.Exists(save));
        Assert.True(File.Exists(settings));
    }

    [Fact]
    public void Geliştirici_önbelleği_işaretsiz_gelir()
    {
        Sandbox.File(Path.Combine(_pc.Paths.LocalAppData, "npm-cache", "_cacache", "a"), TwoMegabytes);

        Finding finding = Assert.Single(Scan());

        Assert.Equal(FindingCategory.DeveloperCache, finding.Category);
        Assert.False(finding.Recommended);
    }

    [Fact]
    public void Eski_mavi_ekran_dökümü_bulunur_ve_silinebilir()
    {
        string dump = Sandbox.File(Path.Combine(_pc.Paths.Windows, "MEMORY.DMP"), TwoMegabytes, ageDays: 60);

        Finding finding = Assert.Single(Scan());
        Clean(finding);

        Assert.True(finding.RequiresAdmin);
        Assert.False(File.Exists(dump));
    }
}
