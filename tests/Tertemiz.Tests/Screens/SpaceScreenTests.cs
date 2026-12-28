using System.Windows.Controls;
using Tertemiz.App.Pages;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Settings;
using Tertemiz.Core.Space;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Screens;

[Collection(UiTests.Name)]
public sealed class SpaceScreenTests(Ui ui)
{
    private const long Giga = 1L << 30;

    private readonly FakeComputer _computer = new() { Space = Samples.Space, Map = Samples.Map };

    [Theory]
    [InlineData("koyu", AppTheme.Dark, 1100, 740, 1.0)]
    [InlineData("acik", AppTheme.Light, 1100, 1300, 1.0)]
    [InlineData("dar", AppTheme.Dark, 520, 740, 1.0)]
    [InlineData("buyuk-yazi", AppTheme.Light, 1100, 1000, 1.75)]
    public Task Sayfa_her_görünümde_açılır(string name, AppTheme theme, double width, double height, double textScale) => ui.Run(async () =>
    {
        _computer.IsElevated = false;
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell, theme, width, height, textScale);
        SpacePageModel page = await OpenAsync(shell);
        await window.SaveAsync($"yer-1-diskler-{name}");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Son 30 günde 38 GB doldu.");

        await Ui.RunAsync(page.Drives[0].Map);
        await window.SaveAsync($"yer-2-harita-{name}");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == @"C:\");

        await Ui.RunAsync(Rows(page)[0].Open!);
        await window.SaveAsync($"yer-3-klasor-{name}");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == @"C:\Oyunlar");
    });

    [Fact]
    public Task Klasöre_girilir_ve_adım_adım_geri_çıkılır() => ui.Run(async () =>
    {
        SpacePageModel page = await MapAsync();
        Assert.Equal(["Oyunlar", "Users", "Windows", "pagefile.sys"], Rows(page).Select(row => row.Name));
        Assert.Equal("Windows'un kendisi.", Rows(page)[2].Note);
        Assert.False(Rows(page)[3].IsFolder);

        Rows(page)[1].Open!.Execute(null);
        Rows(page)[0].Open!.Execute(null);
        Assert.Equal((@"C:\Users\deneme", "Üst klasöre çık", false), (page.Place, page.UpText, page.IsAtRoot));

        page.Up.Execute(null);
        Assert.Equal(@"C:\Users", page.Place);
        page.Up.Execute(null);
        Assert.Equal((@"C:\", "Disklere dön"), (page.Place, page.UpText));
        page.Up.Execute(null);
        Assert.Equal(SpaceStage.Drives, page.Stage);
    });

    [Fact]
    public Task Satırlar_klasörün_ve_diskin_dolu_yerini_tamamlar() => ui.Run(async () =>
    {
        SpacePageModel page = await MapAsync();
        Assert.Equal(
            [("31 küçük klasör ve dosya", "13 GB"), ("Dosyalarda görünmeyen yer", "28 GB")],
            page.Items.OfType<SpaceRest>().Select(rest => (rest.Title, rest.Size)));
        Rows(page)[0].Open!.Execute(null);
        Assert.Equal("10 GB", Assert.Single(page.Items.OfType<SpaceRest>()).Size);
    });

    [Fact]
    public Task Büyüyen_klasör_söylenir_ve_tıklanınca_açılır() => ui.Run(async () =>
    {
        SpacePageModel page = await MapAsync();
        GrowthRow grown = Assert.Single(page.Growth);
        Assert.Equal("40 GB", grown.Size);
        Assert.Contains("20 Kasım 2026", page.GrowthSummary, StringComparison.Ordinal);
        Assert.Equal("Önceki haritaya göre 40 GB büyüdü.", Rows(page)[0].GrowthText);
        Assert.Null(Rows(page)[1].GrowthText);

        grown.Open.Execute(null);
        Assert.Equal(grown.Path, page.Place);
        page.Up.Execute(null);
        Assert.Equal(@"C:\Oyunlar", page.Place);
    });

    [Fact]
    public Task İlk_haritada_hiçbir_şeye_büyüdü_denmez() => ui.Run(async () =>
    {
        _computer.Map = Samples.Map with { Before = null };
        SpacePageModel page = await MapAsync();
        Assert.Empty(page.Growth);
        Assert.All(Rows(page), row => Assert.Null(row.GrowthText));
        Assert.StartsWith("İlk harita bu.", page.GrowthSummary, StringComparison.Ordinal);
    });

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public Task Bakılamayan_klasör_varsa_yönetici_olmak_önerilir(bool isElevated, bool isOffered) => ui.Run(async () =>
    {
        _computer.IsElevated = isElevated;
        Assert.Equal(isOffered, (await MapAsync()).AdminNotice is not null);
    });

    [Fact]
    public Task Ölçüm_durdurulunca_disklere_dönülür() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        SpacePageModel page = await OpenAsync(shell);
        _computer.Gate = new TaskCompletionSource().Task;
        page.Drives[0].Map.Execute(null);
        await window.SaveAsync("yer-4-olculuyor");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "84.200 dosyaya bakıldı");

        page.Status.Stop.Execute(null);
        await Ui.SettleAsync();
        Assert.Equal(SpaceStage.Drives, page.Stage);
    });

    [Fact]
    public Task Okunamayan_disk_söylenir() => ui.Run(async () =>
    {
        _computer.Map = null;
        var shell = new ShellViewModel(_computer);
        SpacePageModel page = await OpenAsync(shell);
        await Ui.RunAsync(page.Drives[1].Map);
        Assert.Equal(SpaceStage.Drives, page.Stage);
        Assert.StartsWith("D: diski okunamadı.", shell.Prompts.Notice?.Text, StringComparison.Ordinal);
    });

    [Theory]
    [InlineData(1, 5 * Giga, "Dünden beri 5 GB doldu.")]
    [InlineData(12, -2 * Giga, "Son 12 günde 2 GB boşaldı.")]
    [InlineData(30, 1024, "Son 30 günde belirgin bir değişiklik yok.")]
    public void Doluluğun_değişimi_doğru_söylenir(int days, long bytes, string expected) => Assert.Equal(
        expected,
        new SpaceDriveCard(new DriveTrend(new DriveUsage("C:", "", 100, 50), new UsageChange(days, bytes)), null, _ => Task.CompletedTask).ChangeText);

    [Fact]
    public Task Harfi_olmayan_arızalı_disk_de_söylenir() => ui.Run(async () =>
    {
        _computer.Space = Samples.Space with { Disks = [new DiskHealth("WD Blue", [], DiskCondition.Failing)] };
        Assert.Contains("WD Blue", (await OpenAsync(new ShellViewModel(_computer))).DiskWarning, StringComparison.Ordinal);
    });

    [Fact]
    public Task Hazırda_bekletme_ancak_onaylanınca_kapanır_ve_geri_açılabilir() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        SpacePageModel page = await OpenAsync(shell);
        await Ui.RunAsync(Hibernation(page).Action);
        await Ui.RunAsync(shell.Prompts.Decline);
        Assert.Empty(_computer.Calls);

        await Ui.RunAsync(Hibernation(page).Action);
        await Ui.RunAsync(shell.Prompts.Accept);
        Assert.Equal(["hazırda bekletme: kapalı"], _computer.Calls);
        Assert.Equal("6 GB yer açıldı.", shell.Prompts.Notice?.Text);
        Assert.Equal("Yeniden aç", Hibernation(page).ActionText);

        await Ui.RunAsync(Hibernation(page).Action);
        Assert.Equal("hazırda bekletme: açık", _computer.Calls[^1]);
        Assert.Equal("Kapat", Hibernation(page).ActionText);
    });

    [Fact]
    public Task Windows_dosyayı_silmezse_yer_açıldı_denmez() => ui.Run(async () =>
    {
        _computer.Succeeds = false;
        var shell = new ShellViewModel(_computer);
        SpacePageModel page = await OpenAsync(shell);
        await Ui.RunAsync(Hibernation(page).Action);
        await Ui.RunAsync(shell.Prompts.Accept);
        Assert.StartsWith("Windows dosyayı silmedi.", shell.Prompts.Notice?.Text, StringComparison.Ordinal);
        Assert.Equal("6 GB", Hibernation(page).Size);
    });

    [Fact]
    public Task Yönetici_değilken_hazırda_bekletmeye_dokunulmaz() => ui.Run(async () =>
    {
        _computer.IsElevated = false;
        SpacePageModel page = await OpenAsync(new ShellViewModel(_computer));
        await Ui.RunAsync(Hibernation(page).Action);
        Assert.Equal(["yönetici: Space"], _computer.Calls);
    });

    private static WindowsSpaceRow Hibernation(SpacePageModel page) =>
        page.WindowsRows.Single(row => row.Title == "Hazırda bekletme dosyası");

    private static SpaceRow[] Rows(SpacePageModel page) => [.. page.Items.OfType<SpaceRow>()];

    private async Task<SpacePageModel> MapAsync()
    {
        SpacePageModel page = await OpenAsync(new ShellViewModel(_computer));
        await Ui.RunAsync(page.Drives[0].Map);
        Assert.Equal(SpaceStage.Map, page.Stage);
        return page;
    }

    private static async Task<SpacePageModel> OpenAsync(ShellViewModel shell)
    {
        shell.Open(PageKind.Space);
        await Ui.SettleAsync();
        return (SpacePageModel)shell.Current;
    }
}
