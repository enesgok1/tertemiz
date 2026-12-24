using System.Diagnostics;
using Tertemiz.App.Pages;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Model;
using Tertemiz.Core.Scanning;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Screens;

/// <summary>
/// Programın gerçek parçalarıyla baştan sona: tara, sil, karantinadan geri al.
/// Dosyalar sahte bilgisayardadır ama tarama gerçek kayıt defterini, hizmetleri ve görevleri de okur. Bu yüzden
/// sayfaya yalnızca sahte bilgisayardaki dosyalar verilir; gerçek bilgisayardan bir şey hiçbir zaman seçilemez.
/// </summary>
[Collection(UiTests.Name)]
public sealed class WholeJourneyTests(Ui ui) : IDisposable
{
    private readonly Sandbox _pc = new();

    public void Dispose() => _pc.Dispose();

    [Fact]
    public Task Silinen_hile_karantinadan_aynen_geri_gelir_kişisel_dosyaya_hiç_dokunulmaz() => ui.Run(async () =>
    {
        string cheat = Sandbox.TextFile(Path.Combine(_pc.Paths.LocalAppData, "Aimware", "ayar.bin"), "hile ayarı");
        string oldTemp = Sandbox.File(Path.Combine(_pc.Paths.Temp, "kurulum.tmp"), 2_000_000, ageDays: 30);
        string newTemp = Sandbox.File(Path.Combine(_pc.Paths.Temp, "yeni.tmp"));
        string homework = Sandbox.TextFile(Path.Combine(_pc.Paths.Documents, "ödev.docx"), "ödev", ageDays: 400);
        var shell = new ShellViewModel(new Computer(_pc.Paths));
        ScanPageModel page = await ScanAsync(shell);
        Assert.Equal(["Aimware", "Geçici dosyalar"], TitlesOf(page));
        Assert.All(page.Groups.SelectMany(group => group.Rows), row => Assert.True(row.IsSelected));

        // Vazgeçince her şey yerinde durur.
        await AskAsync(shell, page);
        shell.Flow.Dismiss.Execute(null);
        await UntilAsync(() => !shell.Flow.IsOpen);
        Assert.All([cheat, oldTemp, newTemp, homework], path => Assert.True(File.Exists(path)));

        await AskAsync(shell, page);
        shell.Flow.Accept.Execute(null);
        await UntilAsync(() => shell.Flow.Stage == CleanupStage.Done);
        Assert.Empty(shell.Flow.Summary!.Unfinished);
        Assert.False(Directory.Exists(Path.GetDirectoryName(cheat)));
        Assert.False(File.Exists(oldTemp));
        Assert.True(File.Exists(newTemp));
        Assert.Equal("ödev", File.ReadAllText(homework));
        await UntilAsync(() => page.IsClean);

        shell.Flow.ShowQuarantine.Execute(null);
        var quarantine = Assert.IsType<QuarantinePageModel>(shell.Current);
        await UntilAsync(() => quarantine.Stage == QuarantineStage.Ready);
        Assert.Equal("Aimware", Assert.Single(quarantine.Rows).Title);
        Assert.Single(quarantine.History);

        quarantine.Rows[0].Restore.Execute(null);
        await UntilAsync(() => quarantine.Rows.Count == 0);
        Assert.Equal("hile ayarı", File.ReadAllText(cheat));
        Assert.Equal(["Aimware"], TitlesOf(await ScanAsync(shell)));
    });

    [Fact]
    public Task Bir_daha_önerme_program_kapanıp_açılınca_da_geçerlidir() => ui.Run(async () =>
    {
        Sandbox.File(Path.Combine(_pc.Paths.LocalAppData, "Aimware", "ayar.bin"));
        ScanPageModel page = await ScanAsync(new ShellViewModel(new Computer(_pc.Paths)));
        page.Groups[0].Rows[0].Ignore.Execute(null);
        Assert.True(page.IsClean);

        Assert.True((await ScanAsync(new ShellViewModel(new Computer(_pc.Paths)))).IsClean);
    });

    private async Task<ScanPageModel> ScanAsync(ShellViewModel shell)
    {
        var computer = new Computer(_pc.Paths);
        ScanResult result = await computer.ScanAsync(new Progress<ScanProgress>(), CancellationToken.None);
        Assert.Empty(result.FailedActivities);
        shell.ShowResults(result with { Findings = [.. result.Findings.Where(IsInSandbox)] });
        return (ScanPageModel)shell.Current;
    }

    /// <summary>"Sil" düğmesine basar, soru ekrana gelene kadar bekler.</summary>
    private static async Task AskAsync(ShellViewModel shell, ScanPageModel page)
    {
        page.Selection.Delete.Execute(null);
        await UntilAsync(() => shell.Flow.Stage == CleanupStage.Confirm);
    }

    private static async Task UntilAsync(Func<bool> condition)
    {
        var clock = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), "Beklenen olmadı.");
            await Task.Delay(10);
        }
    }

    private static IEnumerable<string> TitlesOf(ScanPageModel page) => page.Groups.SelectMany(group => group.Rows).Select(row => row.Title);

    /// <summary>Kayıt, hizmet, görev ve Geri Dönüşüm Kutusu gerçek bilgisayarındır; hiçbiri geçemez.</summary>
    private bool IsInSandbox(Finding finding) => finding.Targets.All(target => target switch
    {
        PathsTarget paths => paths.Items.All(item => IsInSandbox(item.Path)),
        SweepTarget sweeps => sweeps.Sweeps.All(measured => IsInSandbox(measured.Sweep.Root)),
        _ => false,
    });

    private bool IsInSandbox(string path) =>
        Path.GetFullPath(path).StartsWith(_pc.Root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
}
