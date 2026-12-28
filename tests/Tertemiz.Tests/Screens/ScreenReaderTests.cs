using System.IO;
using System.Windows;
using System.Windows.Automation;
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
        Space = Samples.Space,
        Map = Samples.Map,
        Apps = Task.FromResult(Samples.Apps),
        AppLeftovers = Task.FromResult<IReadOnlyList<Finding>>([Samples.Leftover, Samples.Broken]),
        Protection = Task.FromResult(ProtectionReport.Create(Samples.Weakened, DateTime.Now)),
        Threats = Task.FromResult<IReadOnlyList<CaughtThreat>?>(Samples.Threats),
        History = Samples.History,
    };

    public static TheoryData<PageKind> Pages => [.. Enum.GetValues<PageKind>()];

    [Theory]
    [MemberData(nameof(Pages))]
    public Task Sayfanın_ilk_hali_okunur(PageKind kind) => ui.Run(() => CheckAsync(new ShellViewModel(_computer), kind));

    [Theory]
    [MemberData(nameof(Pages))]
    public Task Sayfanın_dolu_hali_okunur(PageKind kind) => ui.Run(async () =>
    {
        _computer.Quarantine.Add(Samples.Quarantined("OrbitMenu", FindingCategory.Cheats, 0));
        _computer.Quarantine.Add(Samples.Quarantined("Eski Oyun Başlatıcısı", FindingCategory.Leftovers, 9));
        _computer.Settings.Ignored.Add(new IgnoredItem("a", "Eski oyun"));
        _computer.Settings.Ignored.Add(new IgnoredItem("b", "Eski program"));
        await CheckAsync(new ShellViewModel(_computer), kind, UseAsync);
    });

    [Theory]
    [MemberData(nameof(Pages))]
    public Task Sayfanın_boş_hali_okunur(PageKind kind) =>
        ui.Run(() => CheckAsync(new ShellViewModel(new FakeComputer()), kind, UseAsync));

    [Theory]
    [MemberData(nameof(Pages))]
    public Task Beklenen_sayfa_okunur(PageKind kind) => ui.Run(() =>
    {
        _computer.Gate = new TaskCompletionSource().Task;
        _computer.Protection = new TaskCompletionSource<IReadOnlyList<ProtectionCheck>>().Task;
        _computer.Threats = new TaskCompletionSource<IReadOnlyList<CaughtThreat>?>().Task;
        return CheckAsync(new ShellViewModel(_computer), kind, UseAsync);
    });

    [Theory]
    [MemberData(nameof(Pages))]
    public Task Hata_veren_sayfa_okunur(PageKind kind) => ui.Run(async () =>
    {
        using var failures = new Failures();
        var shell = new ShellViewModel(_computer);
        _computer.Gate = Task.FromException(new IOException("deneme"));
        _computer.Protection = Task.FromException<IReadOnlyList<ProtectionCheck>>(new IOException("deneme"));
        _computer.Threats = Task.FromException<IReadOnlyList<CaughtThreat>?>(new IOException("deneme"));
        await CheckAsync(shell, kind, UseAsync);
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

    private static async Task CheckAsync(ShellViewModel shell, PageKind kind, Func<ShellViewModel, Task>? use = null)
    {
        using var window = new TestWindow(shell);
        shell.Open(kind);
        await Ui.SettleAsync();
        await (use?.Invoke(shell) ?? Task.CompletedTask);
        await CheckAsync(window);
    }

    /// <summary>Sayfanın işini başlatır ve içindeki kapalı kartları açar.</summary>
    private static async Task UseAsync(ShellViewModel shell)
    {
        switch (shell.Current)
        {
            case CheatsPageModel cheats:
                // Aramayı sayfanın açılışı başlattı.
                cheats.Groups.ToList().ForEach(group => group.IsExpanded = true);
                break;
            case ScanPageModel scan:
                await Ui.RunAsync(scan.Scan);
                scan.Groups.ToList().ForEach(group => group.IsExpanded = true);
                break;
            case FileSearchModel search:
                await Ui.RunAsync(search.Search);
                break;
            case SpacePageModel { Drives: [{ } drive, ..] }:
                await Ui.RunAsync(drive.Map);
                break;
            case ProgramsPageModel programs when programs.Items.OfType<AppRow>().FirstOrDefault() is { } row:
                await Ui.RunAsync(row.Uninstall);
                await Ui.RunAsync(shell.Prompts.Accept);
                programs.Items.OfType<ComponentSection>().Single().IsExpanded = true;
                break;
            case StartupPageModel startup:
                startup.Sections.ToList().ForEach(section => section.IsExpanded = true);
                break;
            case ProtectionPageModel protection:
                (protection.IsGoodExpanded, protection.Threats.IsExpanded) = (true, true);
                break;
            case QuarantinePageModel quarantine:
                quarantine.History.ToList().ForEach(cleanup => cleanup.IsExpanded = true);
                break;
        }
    }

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
            () => Assert.Contains(spoken, element => element.Heading == AutomationHeadingLevel.Level1),
            () => Assert.All(
                window.Visible<ToggleButton>().Where(button => button.Style == Application.Current.FindResource("Fold")),
                button => Assert.Equal(AutomationHeadingLevel.Level2, AutomationProperties.GetHeadingLevel(button))),
            () => Assert.DoesNotContain(spoken, element => element.TakesFocus && element.Name.Length == 0),
            () => Assert.DoesNotContain(spoken, element => element.Name.Contains("Tertemiz.App.", StringComparison.Ordinal)
                || element.Name.Contains("Tertemiz.Core.", StringComparison.Ordinal)
                || element.Name.Contains(" { ", StringComparison.Ordinal)));
    }
}
