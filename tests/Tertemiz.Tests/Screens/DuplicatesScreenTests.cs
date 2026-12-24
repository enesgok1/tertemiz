using System.Windows.Controls;
using Tertemiz.App.Pages;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Settings;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Screens;

[Collection(UiTests.Name)]
public sealed class DuplicatesScreenTests(Ui ui)
{
    private readonly FakeComputer _computer = new() { Duplicates = Samples.Duplicates };

    [Theory]
    [InlineData("koyu", AppTheme.Dark, 1100, 740, 1.0)]
    [InlineData("acik", AppTheme.Light, 1100, 740, 1.0)]
    [InlineData("dar", AppTheme.Dark, 520, 740, 1.0)]
    [InlineData("buyuk-yazi", AppTheme.Light, 1100, 1000, 1.75)]
    public Task Sayfa_her_görünümde_açılır(string name, AppTheme theme, double width, double height, double textScale) => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell, theme, width, height, textScale);
        DuplicatesPageModel page = Open(shell);
        await window.SaveAsync($"kopya-1-baslangic-{name}");

        page.Search.Execute(null);
        await window.SettleAsync();
        page.SelectExtras.Execute(null);
        await window.SaveAsync($"kopya-2-sonuc-{name}");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "3 aynı dosya, her biri 2 GB");
    });

    [Fact]
    public Task Fazlaları_seçince_önerilen_ve_projedeki_kopya_kalır() => ui.Run(async () =>
    {
        DuplicatesPageModel page = Open(new ShellViewModel(_computer));
        await Ui.RunAsync(page.Search);
        Assert.Equal([@"kopya ara: C:\Users\deneme\Desktop|C:\Users\deneme\Downloads|D:\, 1048576"], _computer.Calls);
        Assert.Equal("2 dosyanın fazla kopyaları 4 GB yer kaplıyor.", page.Summary);

        page.SelectExtras.Execute(null);
        Assert.Equal([@"C:\Users\deneme\Desktop\tatil (1).mp4", @"C:\Users\deneme\Downloads\tatil.mp4"], Selected(page));
        Assert.Equal("2 öğe seçili · 4 GB", page.Selection.Text);

        page.ClearSelection.Execute(null);
        Assert.Empty(Selected(page));
        Assert.False(page.Selection.IsVisible);
    });

    [Fact]
    public Task Son_kopya_işaretlenemez() => ui.Run(async () =>
    {
        DuplicatesPageModel page = Open(new ShellViewModel(_computer));
        await Ui.RunAsync(page.Search);
        DuplicateRow[] rows = [.. Groups(page)[0].Rows];
        rows[0].IsSelected = rows[1].IsSelected = true;
        Assert.True(rows[2].IsLastCopy);
        rows[2].IsSelected = true;
        Assert.False(rows[2].IsSelected);

        // Birini bırakınca ötekiler yeniden seçilebilir.
        rows[0].IsSelected = false;
        Assert.False(rows[2].IsLastCopy);
        Assert.True(rows[2].IsSelectable);

        // Son kopya başka bir satırdayken de "Fazla kopyaları seç" önerileni bırakır.
        rows[0].IsSelected = true;
        page.SelectExtras.Execute(null);
        Assert.Equal([false, true, true], rows.Select(row => row.IsSelected));
    });

    [Fact]
    public Task Silinen_kopyalar_gider_tek_kalan_dosya_listeden_çıkar() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        DuplicatesPageModel page = Open(shell);
        await Ui.RunAsync(page.Search);
        Groups(page)[0].Rows[2].IsSelected = true;
        Groups(page)[1].Rows[1].IsSelected = true;
        await Ui.RunAsync(page.Selection.Delete);
        await Ui.RunAsync(shell.Flow.Accept);
        DuplicateGroupCard left = Assert.Single(Groups(page));
        Assert.Equal("2 aynı dosya, her biri 2 GB", left.CountText);
        Assert.Equal("2 GB fazla", left.WastedText);
        Assert.Equal("1 dosyanın fazla kopyaları 2 GB yer kaplıyor.", page.Summary);
    });

    [Fact]
    public Task Kopya_yoksa_bunu_söyler() => ui.Run(async () =>
    {
        _computer.Duplicates = [];
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        Open(shell).Search.Execute(null);
        await window.SaveAsync("kopya-3-bos");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Kopya dosya yok");
        Assert.DoesNotContain(window.Visible<Button>(), button => button.Content is "Fazla kopyaları seç");
    });

    [Fact]
    public Task Klasör_eklenir_çıkarılır_uygun_değilse_nedeni_söylenir() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        DuplicatesPageModel page = Open(shell);
        _computer.PickedFolder = @"E:\Yedek";
        await Ui.RunAsync(page.AddFolder);
        Assert.Equal(@"E:\Yedek", page.Folders[^1].Path);

        _computer.PickedFolder = @"e:\yedek";
        await Ui.RunAsync(page.AddFolder);
        Assert.Equal(4, page.Folders.Count);
        Assert.Equal("Bu klasör zaten listede.", shell.Prompts.Notice?.Text);

        _computer.Succeeds = false;
        _computer.PickedFolder = @"C:\Windows";
        await Ui.RunAsync(page.AddFolder);
        Assert.Equal(4, page.Folders.Count);
        Assert.StartsWith("Burada kopya aranmaz", shell.Prompts.Notice?.Text, StringComparison.Ordinal);

        _computer.PickedFolder = null;
        await Ui.RunAsync(page.AddFolder);
        foreach (SearchFolder folder in page.Folders.ToArray())
        {
            folder.Remove.Execute(null);
        }

        await Ui.RunAsync(page.Search);
        Assert.Equal(SearchStage.Ready, page.Stage);
        Assert.Equal("Önce aranacak bir klasör ekle.", shell.Prompts.Notice?.Text);
        Assert.Empty(_computer.Calls);
    });

    private static DuplicatesPageModel Open(ShellViewModel shell)
    {
        shell.Open(PageKind.Duplicates);
        return (DuplicatesPageModel)shell.Current;
    }

    private static DuplicateGroupCard[] Groups(DuplicatesPageModel page) => [.. page.Items.OfType<DuplicateGroupCard>()];

    private static IEnumerable<string> Selected(DuplicatesPageModel page) =>
        Groups(page).SelectMany(group => group.Rows).Where(row => row.IsSelected).Select(row => row.Path);
}
