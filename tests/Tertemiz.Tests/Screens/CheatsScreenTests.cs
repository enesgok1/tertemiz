using System.IO;
using Tertemiz.App.Pages;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Model;
using Tertemiz.Core.Settings;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Screens;

/// <summary>Menüden açılınca kendiliğinden arayan hile sayfası.</summary>
[Collection(UiTests.Name)]
public sealed class CheatsScreenTests(Ui ui)
{
    private readonly FakeComputer _computer = new() { Scan = Samples.Scan };

    [Fact]
    public Task Sayfa_açılınca_yalnızca_hileler_aranır() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        Assert.Equal(0, _computer.CheatScans);

        CheatsPageModel page = await OpenAsync(shell);

        Assert.Equal(ScanStage.Results, page.Stage);
        Assert.Equal(FindingCategory.Cheats, Assert.Single(page.Groups).Category);
        Assert.Equal((1, 0), (_computer.CheatScans, _computer.Scans));
        Assert.DoesNotContain(_computer.Calls, call => call.StartsWith("sil", StringComparison.Ordinal));
    });

    [Fact]
    public Task Sayfaya_dönünce_sonuçlar_durur_yeniden_aranmaz() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        CheatsPageModel page = await OpenAsync(shell);
        shell.Open(PageKind.Scan);
        await OpenAsync(shell);
        Assert.Equal(1, _computer.CheatScans);

        await Ui.RunAsync(page.Scan);
        Assert.Equal(2, _computer.CheatScans);
    });

    [Fact]
    public Task Durdurulan_arama_kendiliğinden_yeniden_başlamaz() => ui.Run(async () =>
    {
        _computer.Gate = new TaskCompletionSource().Task;
        var shell = new ShellViewModel(_computer);
        CheatsPageModel page = await OpenAsync(shell);
        Assert.Equal(ScanStage.Scanning, page.Stage);

        page.Stop.Execute(null);
        await Ui.SettleAsync();
        shell.Refresh();
        await Ui.SettleAsync();

        Assert.Equal(ScanStage.Ready, page.Stage);
        Assert.Equal(1, _computer.CheatScans);
    });

    [Fact]
    public Task Arama_hata_verirse_baştan_başlatılabilir() => ui.Run(async () =>
    {
        using var failures = new Failures();
        _computer.Gate = Task.FromException(new IOException("deneme"));
        var shell = new ShellViewModel(_computer);
        CheatsPageModel page = await OpenAsync(shell);
        Assert.Equal(ScanStage.Ready, page.Stage);

        _computer.Gate = null;
        await Ui.RunAsync(page.Scan);
        Assert.Equal(ScanStage.Results, page.Stage);
    });

    [Fact]
    public Task Tamamlanamayan_arama_temiz_demez() => ui.Run(async () =>
    {
        _computer.Scan = _computer.Scan with { Findings = [], FailedActivities = ["Hile kalıntıları aranıyor"] };
        CheatsPageModel page = await OpenAsync(new ShellViewModel(_computer));

        Assert.True(page.IsClean);
        Assert.Equal("Arama tamamlanamadı", page.CleanTitle);
    });

    [Fact]
    public Task Yönetici_olarak_açılınca_arama_bir_kez_yapılır() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        shell.Resume(PageKind.Cheats);
        await Ui.SettleAsync();

        Assert.Equal(ScanStage.Results, ((CheatsPageModel)shell.Current).Stage);
        Assert.Equal(1, _computer.CheatScans);
    });

    [Theory]
    [InlineData("koyu", AppTheme.Dark, 1100, 740, 1.0)]
    [InlineData("acik", AppTheme.Light, 1100, 740, 1.0)]
    [InlineData("dar", AppTheme.Dark, 520, 740, 1.0)]
    [InlineData("buyuk-yazi", AppTheme.Light, 1100, 1000, 1.75)]
    public Task Her_görünümde_açılır(string name, AppTheme theme, double width, double height, double textScale) => ui.Run(async () =>
    {
        var gate = new TaskCompletionSource();
        _computer.Gate = gate.Task;
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell, theme, width, height, textScale);
        CheatsPageModel page = await OpenAsync(shell);
        await window.SaveAsync($"hile-1-araniyor-{name}");
        page.Stop.Execute(null);
        await window.SaveAsync($"hile-2-baslangic-{name}");

        _computer.Gate = null;
        await Ui.RunAsync(page.Scan);
        await window.SaveAsync($"hile-3-sonuc-{name}");
        _computer.Scan = _computer.Scan with { Findings = [] };
        await Ui.RunAsync(page.Scan);
        await window.SaveAsync($"hile-4-temiz-{name}");
        Assert.True(page.IsClean);
    });

    private static async Task<CheatsPageModel> OpenAsync(ShellViewModel shell)
    {
        shell.Open(PageKind.Cheats);
        await Ui.SettleAsync();
        return (CheatsPageModel)shell.Current;
    }
}
