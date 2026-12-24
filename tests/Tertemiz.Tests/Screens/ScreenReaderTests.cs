using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Tertemiz.App.Controls;
using Tertemiz.App.Pages;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Cleaning;
using Tertemiz.Core.Model;
using Tertemiz.Core.Security;
using Tertemiz.Core.Settings;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Screens;

/// <summary>Görmeyen biri de aynı ekranı kullanabilsin: her yazı okunur, her düğmenin kendine özgü bir adı vardır.</summary>
[Collection(UiTests.Name)]
public sealed class ScreenReaderTests(Ui ui)
{
    private readonly FakeComputer _computer = new()
    {
        Scan = Samples.Scan,
        RunningPrograms = ["chrome"],
        LargeFiles = Samples.LargeFiles,
        Duplicates = Samples.Duplicates,
        Startup = Samples.Startup,
        Programs = Samples.Programs,
        Protection = Task.FromResult(ProtectionReport.Create(Samples.Weakened, DateTime.Now)),
        History = Samples.History,
    };

    public static TheoryData<PageKind> Pages => [.. Enum.GetValues<PageKind>()];

    [Theory]
    [MemberData(nameof(Pages))]
    public Task Sayfanın_ilk_hali_okunur(PageKind kind) => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        shell.Open(kind);
        await CheckAsync(window);
    });

    [Theory]
    [MemberData(nameof(Pages))]
    public Task Sayfanın_dolu_hali_okunur(PageKind kind) => ui.Run(async () =>
    {
        _computer.Quarantine.Add(Samples.Quarantined("OrbitMenu", FindingCategory.Cheats, 0));
        _computer.Quarantine.Add(Samples.Quarantined("Eski Oyun Başlatıcısı", FindingCategory.Leftovers, 9));
        _computer.Settings.Ignored.Add(new IgnoredItem("a", "Eski oyun"));
        _computer.Settings.Ignored.Add(new IgnoredItem("b", "Eski program"));
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        shell.Open(kind);
        await Ui.SettleAsync();
        switch (shell.Current)
        {
            case ScanPageModel scan:
                await scan.ScanAsync();
                scan.Groups.ToList().ForEach(group => group.IsExpanded = true);
                break;
            case FileSearchModel search:
                await Ui.RunAsync(search.Search);
                break;
            case StartupPageModel startup:
                startup.Sections.ToList().ForEach(section => section.IsExpanded = true);
                break;
            case ProtectionPageModel protection:
                protection.IsGoodExpanded = true;
                break;
            case QuarantinePageModel quarantine:
                quarantine.History.ToList().ForEach(cleanup => cleanup.IsExpanded = true);
                break;
        }

        await CheckAsync(window);
    });

    [Fact]
    public Task Silme_onayı_ve_sonucu_okunur() => ui.Run(async () =>
    {
        _computer.Clean = plan => new CleanupReport(
            [.. plan.Items.Select(item => new CleanupOutcome(item, CleanupStatus.Skipped, 0, "Kullanılıyor, silinemedi."))],
            false,
            TimeSpan.Zero,
            DateTime.Now);
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        var page = (ScanPageModel)shell.Current;
        await page.ScanAsync();
        page.Selection.Delete.Execute(null);
        await CheckAsync(window);

        await Ui.RunAsync(shell.Flow.Accept);
        Assert.NotNull(shell.Flow.Summary);
        await CheckAsync(window);
    });

    /// <remarks>Anahtarın yanındaki "Açık" yazısı aranmaz: ekran okuyucu onu yazıdan değil, anahtarın durumundan okur.</remarks>
    private static async Task CheckAsync(TestWindow window)
    {
        await Ui.SettleAsync();
        IReadOnlyList<SpokenElement> spoken = window.Spoken();
        string[] unread =
        [
            .. window.Visible<TextBlock>()
                .Where(text => text is not Symbol && text.Text.Length > 0 && text.TemplatedParent is not ToggleButton)
                .Select(text => text.Text)
                .Where(text => !spoken.Any(element => element.Name.Contains(text, StringComparison.Ordinal))),
        ];
        string[] ambiguous =
        [
            .. spoken
                .Where(element => element.Type == AutomationControlType.Button && element.TakesFocus)
                .GroupBy(element => element.Name)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key),
        ];
        Assert.Multiple(
            () => Assert.Empty(unread),
            () => Assert.Empty(ambiguous),
            () => Assert.DoesNotContain(spoken, element => element.TakesFocus && element.Name.Length == 0),
            () => Assert.DoesNotContain(spoken, element => element.Name.Contains("Tertemiz.App.", StringComparison.Ordinal)
                || element.Name.Contains("Tertemiz.Core.", StringComparison.Ordinal)
                || element.Name.Contains(" { ", StringComparison.Ordinal)));
    }
}
