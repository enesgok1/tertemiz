using Tertemiz.App.Pages;
using Tertemiz.App.Shell;
using Tertemiz.Core.Cleaning;
using Tertemiz.Core.Model;
using Tertemiz.Core.Scanning;
using Tertemiz.Core.Security;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Screens;

/// <summary>Temizlik sayfasının davranışı; görünüşünü <see cref="ScanScreenTests"/> dener.</summary>
[Collection(UiTests.Name)]
public sealed class ScanPageTests(Ui ui)
{
    private readonly FakeComputer _computer = new() { Scan = Samples.Scan };

    [Fact]
    public Task Silinen_listeden_çıkar_silinemeyen_nedeniyle_kalır() => ui.Run(async () =>
    {
        _computer.Clean = plan => new CleanupReport(
            [
                .. plan.Items.Select(item => item.Key == Samples.Chrome.Key
                    ? new CleanupOutcome(item, CleanupStatus.Skipped, 0, "Google Chrome açık.")
                    : new CleanupOutcome(item, CleanupStatus.Done, item.Size, null)),
            ],
            false, TimeSpan.Zero, DateTime.Now);
        (ShellViewModel shell, ScanPageModel page) = await ScannedAsync();
        Assert.Equal("5 öğe seçili · 4,3 GB", page.Selection.Text);
        page.Selection.Delete.Execute(null);
        shell.Flow.Accept.Execute(null);
        await Ui.SettleAsync();

        Assert.Equal(["Rastgele adlı klasör (ab3974ed…)", "Google Chrome önbelleği", "npm paket önbelleği"], Titles(page));
        FindingRow chrome = Row(page, Samples.Chrome);
        Assert.Equal("Google Chrome açık.", chrome.Problem);
        Assert.False(chrome.IsSelected);
        Assert.False(page.Selection.IsVisible);
        Assert.Equal("3 öğe bulundu", page.Summary);
    });

    [Fact]
    public Task Hepsi_silinince_sayfa_temiz_olduğunu_söyler() => ui.Run(async () =>
    {
        _computer.Scan = Result(Samples.Temp, Samples.Chrome);
        (ShellViewModel shell, ScanPageModel page) = await ScannedAsync();
        Assert.True(page.HasNoCheats);
        Assert.False(page.IsClean);
        page.Selection.Delete.Execute(null);
        shell.Flow.Accept.Execute(null);
        await Ui.SettleAsync();
        Assert.Empty(page.Groups);
        Assert.True(page.IsClean);
        Assert.False(page.HasNoCheats);
    });

    [Fact]
    public Task Bir_daha_önerme_hatırlanır_geri_alınınca_satır_yerine_döner() => ui.Run(async () =>
    {
        (ShellViewModel shell, ScanPageModel page) = await ScannedAsync();
        string[] before = Titles(page);
        Row(page, Samples.Leftover).Ignore.Execute(null);
        Assert.DoesNotContain("EskiProgram", Titles(page));
        Assert.Equal([Samples.Leftover.Key], _computer.Settings.Ignored.Select(item => item.Key));
        Assert.Equal("Bir daha önerilmeyecek: EskiProgram", shell.Prompts.Notice!.Text);
        Assert.Equal("6 öğe bulundu", page.Summary);

        shell.Prompts.Notice.Action!.Execute(null);
        Assert.Equal(before, Titles(page));
        Assert.Empty(_computer.Settings.Ignored);
        Assert.Equal(["ayarları yaz", "ayarları yaz"], _computer.Calls);
        Assert.Null(shell.Prompts.Notice);
    });

    [Fact]
    public Task Yeniden_tarandıktan_sonra_geri_alma_aynı_satırı_iki_kez_koymaz() => ui.Run(async () =>
    {
        (ShellViewModel shell, ScanPageModel page) = await ScannedAsync();
        Row(page, Samples.Cheat).Ignore.Execute(null);
        await page.ScanAsync();
        shell.Prompts.Notice!.Action!.Execute(null);
        Assert.Single(Titles(page), "OrbitMenu");
    });

    [Fact]
    public Task Ayar_kaydedilemezse_kullanıcı_bilir() => ui.Run(async () =>
    {
        _computer.Succeeds = false;
        (ShellViewModel shell, ScanPageModel page) = await ScannedAsync();
        Row(page, Samples.Cheat).Ignore.Execute(null);
        Assert.Equal("Ayar kaydedilemedi, yalnızca Tertemiz kapanana kadar önerilmeyecek: OrbitMenu", shell.Prompts.Notice!.Text);
        shell.Prompts.Notice.Action!.Execute(null);
        Assert.Contains("OrbitMenu", Titles(page));
        Assert.Equal("Ayar kaydedilemedi, sonraki açılışta yine önerilmeyecek: OrbitMenu", shell.Prompts.Notice!.Text);
    });

    [Fact]
    public Task Durdurulan_ya_da_yarıda_kalan_tarama_önceki_sonucu_silmez() => ui.Run(async () =>
    {
        (_, ScanPageModel page) = await ScannedAsync();
        string[] before = Titles(page);
        _computer.Gate = new TaskCompletionSource().Task;
        Task stopped = page.ScanAsync();
        Assert.Equal(ScanStage.Scanning, page.Stage);
        page.Stop.Execute(null);
        await stopped;
        Assert.Equal(ScanStage.Results, page.Stage);
        Assert.Equal(before, Titles(page));

        _computer.Gate = Task.FromException(new IOException("deneme"));
        await Assert.ThrowsAsync<IOException>(page.ScanAsync);
        Assert.Equal(ScanStage.Results, page.Stage);
        Assert.Equal(before, Titles(page));
    });

    [Fact]
    public Task İlk_tarama_durdurulursa_başlangıca_dönülür() => ui.Run(async () =>
    {
        _computer.Gate = new TaskCompletionSource().Task;
        var page = (ScanPageModel)new ShellViewModel(_computer).Current;
        Task scan = page.ScanAsync();
        page.Stop.Execute(null);
        await scan;
        Assert.Equal(ScanStage.Ready, page.Stage);
    });

    [Fact]
    public Task Yönetici_izni_isteyen_seçilemez_ve_nedeni_söylenir() => ui.Run(async () =>
    {
        _computer.IsElevated = false;
        (_, ScanPageModel page) = await ScannedAsync();
        FindingRow service = Row(page, Samples.Broken);
        Assert.True(service.NeedsAdmin);
        service.IsSelected = true;
        Assert.False(service.IsSelected);
        Assert.StartsWith("1 öğe yönetici izni istiyor.", page.AdminNotice, StringComparison.Ordinal);
        page.RestartElevated.Execute(null);
        Assert.Equal("yönetici: Scan", _computer.Calls[^1]);
    });

    [Fact]
    public Task Taranamayan_bölüm_söylenir() => ui.Run(async () =>
    {
        _computer.Scan = new ScanResult([Samples.Temp], ["Hile kalıntıları aranıyor"], TimeSpan.Zero, DateTime.Now);
        (_, ScanPageModel page) = await ScannedAsync();
        Assert.Contains("Hile kalıntıları aranıyor", page.FailureNotice, StringComparison.Ordinal);
    });

    [Theory]
    [InlineData(DefenderVerdict.Clean, "bulmadı")]
    [InlineData(DefenderVerdict.Threat, "zararlı sayıyor: HackTool:Win32/Deneme")]
    [InlineData(DefenderVerdict.Failed, "tarayamadı")]
    public Task Defender_sonucu_satırda_yazar(DefenderVerdict verdict, string expected) => ui.Run(async () =>
    {
        _computer.DefenderResult = new DefenderResult(verdict, verdict == DefenderVerdict.Threat ? ["HackTool:Win32/Deneme"] : []);
        (_, ScanPageModel page) = await ScannedAsync();
        FindingRow row = Row(page, Samples.Suspicious);
        await Ui.RunAsync(row.ScanWithDefender);
        Assert.Contains(expected, row.DefenderText, StringComparison.Ordinal);
    });

    [Fact]
    public Task Hile_bulguları_kesinden_şüpheliye_sıralanır() => ui.Run(async () =>
    {
        Finding likely = Samples.Suspicious with { Key = "hile:muhtemel", Title = "Muhtemel olan", Label = "Muhtemel" };
        _computer.Scan = Result(Samples.Suspicious, likely, Samples.Cheat);
        (_, ScanPageModel page) = await ScannedAsync();
        Assert.Equal(["Kesin", "Muhtemel", "Şüpheli"], page.Groups.Single().Rows.Select(row => row.BadgeText));
    });

    private static ScanResult Result(params Finding[] findings) => new(findings, [], TimeSpan.Zero, DateTime.Now);

    private static string[] Titles(ScanPageModel page) => [.. page.Groups.SelectMany(group => group.Rows).Select(row => row.Title)];

    private static FindingRow Row(ScanPageModel page, Finding finding) =>
        page.Groups.SelectMany(group => group.Rows).Single(row => row.Finding.Key == finding.Key);

    private async Task<(ShellViewModel Shell, ScanPageModel Page)> ScannedAsync()
    {
        var shell = new ShellViewModel(_computer);
        var page = (ScanPageModel)shell.Current;
        await page.ScanAsync();
        return (shell, page);
    }
}
