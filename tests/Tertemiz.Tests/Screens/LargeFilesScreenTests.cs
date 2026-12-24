using System.Windows.Controls;
using Tertemiz.App.Pages;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Cleaning;
using Tertemiz.Core.Files;
using Tertemiz.Core.Settings;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Screens;

[Collection(UiTests.Name)]
public sealed class LargeFilesScreenTests(Ui ui)
{
    private readonly FakeComputer _computer = new() { LargeFiles = Samples.LargeFiles };

    [Theory]
    [InlineData("koyu", AppTheme.Dark, 1100, 740, 1.0)]
    [InlineData("acik", AppTheme.Light, 1100, 740, 1.0)]
    [InlineData("dar", AppTheme.Dark, 520, 740, 1.0)]
    [InlineData("buyuk-yazi", AppTheme.Light, 1100, 1000, 1.75)]
    public Task Sayfa_her_görünümde_açılır(string name, AppTheme theme, double width, double height, double textScale) => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell, theme, width, height, textScale);
        LargeFilesPageModel page = Open(shell);
        await window.SaveAsync($"buyuk-1-baslangic-{name}");

        page.Search.Execute(null);
        await window.SettleAsync();
        Rows(page)[0].IsSelected = true;
        Rows(page)[2].Problem = "Dosya şu an başka bir programda açık.";
        await window.SaveAsync($"buyuk-2-sonuc-{name}");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Source Metin2 Kraizy.tar");
    });

    [Fact]
    public Task Arama_sürerken_ilerleme_görünür_ve_durdurulabilir() => ui.Run(async () =>
    {
        _computer.Gate = new TaskCompletionSource().Task;
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        LargeFilesPageModel page = Open(shell);
        page.Search.Execute(null);
        await window.SaveAsync("buyuk-3-araniyor");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "120.000 dosyaya bakıldı");
        Assert.True(window.Visible<ProgressBar>().Single().IsIndeterminate);

        page.Stop.Execute(null);
        await window.SettleAsync();
        Assert.Equal(SearchStage.Ready, page.Stage);
    });

    [Fact]
    public Task Bir_şey_bulunmazsa_bunu_söyler() => ui.Run(async () =>
    {
        _computer.LargeFiles = [];
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        Open(shell).Search.Execute(null);
        await window.SaveAsync("buyuk-4-bos");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Bu boyutta dosya yok");
        Assert.DoesNotContain(window.Visible<TextBlock>(), text => text.Text.Contains("0 dosya", StringComparison.Ordinal));
    });

    [Fact]
    public Task Seçilen_boyutla_arar_ve_onaylanan_dosyayı_siler() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        LargeFilesPageModel page = Open(shell);
        page.Minimum.Selected = page.Minimum.Items[2];
        await Ui.RunAsync(page.Search);
        Assert.Equal(["büyük dosya ara: 1073741824"], _computer.Calls);
        Assert.Equal("1 GB ve üstü 5 dosya, toplam 28,8 GB. Buradan silebileceklerin: 4 dosya, 20,8 GB.", page.Summary);

        LargeFileRow[] rows = Rows(page);
        rows[0].IsSelected = true;
        rows[1].IsSelected = true;
        Assert.False(rows[1].IsSelected);
        Assert.Equal("1 öğe seçili · 10,6 GB", page.Selection.Text);

        await Ui.RunAsync(page.Selection.Delete);
        Assert.Equal(CleanupStage.Confirm, shell.Flow.Stage);
        await Ui.RunAsync(shell.Flow.Accept);
        Assert.Equal("sil: Source Metin2 Kraizy.tar", _computer.Calls[^1]);
        Assert.DoesNotContain(rows[0], Rows(page));
        Assert.Equal(1.0, Rows(page)[0].Share);
        Assert.False(page.Selection.IsVisible);
    });

    [Fact]
    public Task Silinemeyen_dosya_listede_kalır_ve_nedeni_yazar() => ui.Run(async () =>
    {
        _computer.Clean = plan => new CleanupReport(
            [.. plan.Items.Select(item => new CleanupOutcome(item, CleanupStatus.Failed, 0, "Dosya aramadan sonra değişmiş."))],
            false, TimeSpan.Zero, DateTime.Now);
        var shell = new ShellViewModel(_computer);
        LargeFilesPageModel page = Open(shell);
        await Ui.RunAsync(page.Search);
        LargeFileRow row = Rows(page)[0];
        row.IsSelected = true;
        await Ui.RunAsync(page.Selection.Delete);
        await Ui.RunAsync(shell.Flow.Accept);
        Assert.Contains(row, Rows(page));
        Assert.Equal("Dosya aramadan sonra değişmiş.", row.Problem);
        Assert.False(row.IsSelected);
    });

    [Fact]
    public Task Liste_sınıra_dayanınca_bunu_söyler_ve_yalnızca_ekrandakileri_çizer() => ui.Run(async () =>
    {
        _computer.LargeFiles = [.. Enumerable.Repeat(Samples.LargeFiles[0], LargeFileFinder.Limit)];
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        LargeFilesPageModel page = Open(shell);
        page.Search.Execute(null);
        await window.SettleAsync();
        Assert.Equal("Yalnızca en büyük 500 dosya listelendi.", page.LimitNotice);
        Assert.InRange(window.Visible<CheckBox>().Count(), 5, 40);
    });

    private static LargeFilesPageModel Open(ShellViewModel shell)
    {
        shell.Open(PageKind.LargeFiles);
        return (LargeFilesPageModel)shell.Current;
    }

    private static LargeFileRow[] Rows(LargeFilesPageModel page) => [.. page.Items.OfType<LargeFileRow>()];
}
