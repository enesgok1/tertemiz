using System.Windows.Controls;
using Tertemiz.App.Controls;
using Tertemiz.App.Pages;
using Tertemiz.App.Shell;
using Tertemiz.Core.Model;
using Tertemiz.Core.Settings;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Screens;

[Collection(UiTests.Name)]
public sealed class ScanScreenTests(Ui ui)
{
    private readonly FakeComputer _computer = new() { Scan = Samples.Scan, History = Samples.History, RunningPrograms = ["chrome"] };

    [Fact]
    public Task Başlangıç_sayfası_diskleri_ve_son_temizliği_gösterir() => ui.Run(async () =>
    {
        using var window = new TestWindow(new ShellViewModel(_computer));
        await window.SaveAsync("temizlik-1-baslangic");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text.StartsWith("Son temizlik: bugün", StringComparison.Ordinal));
        Assert.Equal(2, window.Visible<ProgressBar>().Count());
    });

    [Fact]
    public Task Tarama_sürerken_ne_yapıldığı_görünür() => ui.Run(async () =>
    {
        var gate = new TaskCompletionSource();
        _computer.Gate = gate.Task;
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        Task scan = ((ScanPageModel)shell.Current).ScanAsync();
        await window.SaveAsync("temizlik-2-taraniyor");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Eski program kalıntıları aranıyor…");
        gate.SetResult();
        await scan;
    });

    [Theory]
    [InlineData("koyu", AppTheme.Dark, 1100, 740, 1.0)]
    [InlineData("acik", AppTheme.Light, 1100, 740, 1.0)]
    [InlineData("dar", AppTheme.Dark, 520, 740, 1.0)]
    [InlineData("buyuk-yazi", AppTheme.Light, 1100, 1000, 1.75)]
    public Task Sonuçlar_her_görünümde_açılır(string name, AppTheme theme, double width, double height, double textScale) => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell, theme, width, height, textScale);
        var page = (ScanPageModel)shell.Current;
        await page.ScanAsync();
        await window.SaveAsync($"temizlik-3-sonuc-{name}");
        foreach (FindingGroup group in page.Groups)
        {
            group.IsExpanded = group.Category is not FindingCategory.Cheats;
        }

        await window.SaveAsync($"temizlik-4-ayrinti-{name}");
        Assert.Equal(5, window.Visible<MenuButton>().Count());

        shell.Prompts.Notify("Bir daha önerilmeyecek: EskiProgram", "Geri al", () => { });
        foreach (FindingRow row in page.Groups.SelectMany(group => group.Rows))
        {
            row.IsSelected = true;
        }

        page.Selection.Delete.Execute(null);
        await window.SaveAsync($"temizlik-5-onay-{name}");
        shell.Flow.Accept.Execute(null);
        await window.SaveAsync($"temizlik-6-bitti-{name}");
        shell.Flow.Dismiss.Execute(null);
    });
}
