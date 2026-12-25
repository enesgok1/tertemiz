using Tertemiz.App.Controls;
using Tertemiz.App.Shell;
using Tertemiz.Core.Cleaning;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Screens;

/// <summary>"Sil" demeden hiçbir şeye dokunulmaz; denince yalnızca onaylanan silinir, kalanın nedeni söylenir.</summary>
[Collection(UiTests.Name)]
public sealed class CleanupFlowTests(Ui ui)
{
    private readonly FakeComputer _computer = new();
    private readonly List<string> _removed = [];

    [Fact]
    public Task Vazgeçilince_hiçbir_şey_silinmez() => ui.Run(async () =>
    {
        CleanupFlow flow = Flow();
        Task<bool> deletion = DeleteAsync(flow, Samples.Cheat, Samples.Temp);
        Assert.Equal(CleanupStage.Confirm, flow.Stage);
        flow.Dismiss.Execute(null);
        Assert.False(await deletion);
        Assert.False(flow.IsOpen);
        Assert.Empty(_computer.Calls);
        Assert.Empty(_removed);
    });

    [Fact]
    public Task Onaylanınca_yalnızca_seçilenler_silinir() => ui.Run(async () =>
    {
        CleanupFlow flow = Flow();
        Task<bool> deletion = DeleteAsync(flow, Samples.Cheat, Samples.Temp);
        Assert.Empty(_computer.Calls);
        flow.Accept.Execute(null);
        Assert.True(await deletion);
        Assert.Equal(["sil: OrbitMenu, Geçici dosyalar"], _computer.Calls);
        Assert.Equal(["OrbitMenu", "Geçici dosyalar"], _removed);
        Assert.Equal(CleanupStage.Done, flow.Stage);
        flow.Dismiss.Execute(null);
        Assert.False(flow.IsOpen);
    });

    [Fact]
    public Task Silinemeyen_listede_kalır_ve_nedeni_üstünde_yazar() => ui.Run(async () =>
    {
        _computer.Clean = _ => Report(
            new CleanupOutcome(Samples.Cheat, CleanupStatus.Done, 8, null),
            new CleanupOutcome(Samples.Temp, CleanupStatus.Partial, 5, "3 dosya kullanımda."),
            new CleanupOutcome(Samples.Chrome, CleanupStatus.Skipped, 0, "Google Chrome açık."),
            new CleanupOutcome(Samples.Broken, CleanupStatus.Failed, 0, "Windows izin vermedi."));
        CleanupFlow flow = Flow();
        var rows = new[] { Samples.Cheat, Samples.Temp, Samples.Chrome, Samples.Broken }.Select(finding => (Row: new Row(), Finding: finding)).ToArray();
        Task<bool> deletion = flow.DeleteAsync(rows, _ => _removed.Add("satır"));
        flow.Accept.Execute(null);
        await deletion;
        Assert.Equal(2, _removed.Count);
        Assert.Equal([null, null, "Google Chrome açık.", "Windows izin vermedi."], rows.Select(row => row.Row.Problem));
        Assert.Equal([true, true, false, false], rows.Select(row => row.Row.IsSelected));
        Assert.Equal(["Geçici dosyalar", "Google Chrome önbelleği", "EskiProgram Güncelleyici"], flow.Summary!.Unfinished.Select(outcome => outcome.Finding.Title));
    });

    [Fact]
    public Task Durdurulunca_kalanlara_dokunulmaz() => ui.Run(async () =>
    {
        _computer.Gate = new TaskCompletionSource().Task;
        CleanupFlow flow = Flow();
        Task<bool> deletion = DeleteAsync(flow, Samples.Cheat, Samples.Temp);
        flow.Accept.Execute(null);
        await Ui.SettleAsync();
        Assert.Equal(CleanupStage.Running, flow.Stage);
        Assert.Equal("OrbitMenu", flow.Current);
        flow.Dismiss.Execute(null);
        Assert.Equal("Durduruluyor…", flow.Current);
        Assert.True(await deletion);
        Assert.Equal("Temizlik durduruldu", flow.Summary!.Title);
        Assert.Empty(_removed);
    });

    [Fact]
    public Task Beklenmeyen_hatada_ekran_kilitli_kalmaz() => ui.Run(async () =>
    {
        CleanupFlow flow = Flow();
        Task<bool> deletion = DeleteAsync(flow, Samples.Cheat);
        _computer.Gate = Task.FromException(new IOException("deneme"));
        flow.Accept.Execute(null);
        Assert.Equal("deneme", (await Assert.ThrowsAsync<IOException>(() => deletion)).Message);
        Assert.False(flow.IsOpen);
        Assert.Empty(_removed);

        _computer.Gate = null;
        Task<bool> again = DeleteAsync(flow, Samples.Cheat);
        flow.Accept.Execute(null);
        Assert.True(await again);
    });

    [Fact]
    public Task Soru_hazırlanırken_gelen_ikinci_istek_ilkini_askıda_bırakmaz() => ui.Run(async () =>
    {
        var planning = new TaskCompletionSource();
        _computer.Planning = planning.Task;
        CleanupFlow flow = Flow();
        Task<bool> first = DeleteAsync(flow, Samples.Cheat);
        Task<bool> second = DeleteAsync(flow, Samples.Temp);
        planning.SetResult();
        await Ui.SettleAsync();
        flow.Accept.Execute(null);
        await Ui.SettleAsync();
        Assert.True(first.IsCompletedSuccessfully && second.IsCompletedSuccessfully);
        Assert.Equal(["sil: OrbitMenu"], _computer.Calls);
    });

    [Fact]
    public Task Açık_program_onayda_söylenir_kapanınca_uyarı_kalkar() => ui.Run(async () =>
    {
        _computer.RunningPrograms = ["chrome"];
        CleanupFlow flow = Flow();
        Task<bool> deletion = DeleteAsync(flow, Samples.Temp, Samples.Chrome);
        Assert.Contains("atlanacak: Google Chrome önbelleği.", flow.OpenPrograms, StringComparison.Ordinal);
        _computer.RunningPrograms = [];
        await flow.RefreshOpenProgramsAsync();
        Assert.Null(flow.OpenPrograms);
        flow.Dismiss.Execute(null);
        await deletion;
    });

    [Fact]
    public Task Sonuçtan_karantinaya_ve_kutuya_gidilir() => ui.Run(async () =>
    {
        int opened = 0;
        var flow = new CleanupFlow(_computer, () => opened++);
        Task<bool> deletion = DeleteAsync(flow, Samples.Cheat);
        flow.Accept.Execute(null);
        await deletion;
        flow.ShowRecycleBin.Execute(null);
        Assert.Equal("aç: shell:RecycleBinFolder", _computer.Calls[^1]);
        flow.ShowQuarantine.Execute(null);
        Assert.Equal(1, opened);
        Assert.False(flow.IsOpen);
    });

    [Fact]
    public void Soru_neyin_nereye_gideceğini_ayrı_ayrı_söyler()
    {
        Finding bin = Samples.Temp with { Key = "kutu", Category = FindingCategory.RecycleBin, Title = "Geri Dönüşüm Kutusu", Targets = [new RecycleBinTarget(1 << 30, 12)] };
        Finding small = Personal("resim.png", 4 << 20);
        Finding large = Personal("kayıt.mkv", 9 << 20);
        var plan = CleanupPlan.Create(
            [Samples.Temp, Samples.Suspicious, large, small, bin],
            isElevated: true,
            (_, total) => total > 10 << 20 ? RecycleBinFit.TooLarge : RecycleBinFit.Fits);

        var question = CleanupQuestion.Create(plan, 30);
        Assert.Equal("5 öğe silinsin mi?", question.Title);
        Assert.Equal(
            [
                ("Geri Dönüşüm Kutusu boşaltılacak", Tone.Warn, "Geri Dönüşüm Kutusu"),
                ("Kalıcı silinecek", Tone.Danger, "kayıt.mkv"),
                ("Önbellek ve geçici dosyalar silinecek", Tone.Neutral, "Geçici dosyalar"),
                ("Karantinaya alınacak", Tone.Good, "Rastgele adlı klasör (ab3974ed…)"),
                ("Geri Dönüşüm Kutusu'na gidecek", Tone.Good, "resim.png"),
            ],
            question.Parts.Select(part => (part.Title, part.Tone, part.Names)));
        Assert.Equal("30 gün boyunca geri yükleyebilirsin.", question.Parts[3].Detail);
        Assert.Equal("Sen silene kadar geri yükleyebilirsin.", CleanupQuestion.Create(plan, 0).Parts[3].Detail);
        Assert.Equal([$"{Samples.Suspicious.Title}: {Samples.Suspicious.Warning}"], question.Warnings);
    }

    [Fact]
    public void Soru_uzun_listenin_yalnızca_başını_yazar()
    {
        Finding[] caches = [.. Enumerable.Range(1, 7).Select(number => Samples.Temp with { Key = $"cop:{number}", Title = $"Önbellek {number}" })];
        PlanPart part = CleanupQuestion.Create(CleanupPlan.Create(caches, isElevated: true), 30).Parts.Single();
        Assert.Equal("Önbellek 1, Önbellek 2, Önbellek 3, Önbellek 4, Önbellek 5 ve 2 öğe daha", part.Names);
        Assert.Equal("21 GB", part.Size);
    }

    [Fact]
    public void Sonuç_boşalan_yeri_karantina_ve_kutudan_ayrı_sayar()
    {
        Finding file = Personal("resim.png", 4 << 20);
        var summary = new CleanupSummary(Report(
            new CleanupOutcome(Samples.Temp, CleanupStatus.Partial, 3L << 30, "3 dosya kullanımda."),
            new CleanupOutcome(Samples.Cheat, CleanupStatus.Done, 8 * 1024, null),
            new CleanupOutcome(Samples.Broken, CleanupStatus.Done, 0, null),
            new CleanupOutcome(file, CleanupStatus.Done, 4 << 20, null)));
        Assert.Equal("Temizlik bitti", summary.Title);
        Assert.Equal("3 GB", summary.Freed);
        Assert.Equal("2 öğe, 8 KB", summary.Quarantined);
        Assert.Equal("1 öğe, 4 MB", summary.Recycled);
        Assert.Equal([Samples.Temp], summary.Unfinished.Select(outcome => outcome.Finding));
    }

    [Fact]
    public void Hiçbir_şey_silinmediyse_sonuç_bunu_açıkça_söyler()
    {
        var summary = new CleanupSummary(Report(new CleanupOutcome(Samples.Chrome, CleanupStatus.Skipped, 0, "Google Chrome açık.")));
        Assert.Equal("Hiçbir şey silinmedi", summary.Title);
        Assert.Null(summary.Freed);
        Assert.Null(summary.Quarantined);
        Assert.Null(summary.Recycled);
        Assert.Single(summary.Unfinished);
    }

    private static CleanupReport Report(params CleanupOutcome[] outcomes) => new(outcomes, false, TimeSpan.Zero, DateTime.Now);

    private static Finding Personal(string name, long bytes) => new()
    {
        Key = "buyuk:" + name,
        Category = FindingCategory.LargeFiles,
        Title = name,
        About = "",
        Reason = "",
        Effect = "",
        Risk = RiskLevel.Review,
        Targets = [new PathsTarget([new ScopedPath(@"C:\Users\deneme\" + name, @"C:\Users\deneme", bytes)], RemovalMethod.RecycleBin)],
    };

    private CleanupFlow Flow() => new(_computer, () => { });

    private Task<bool> DeleteAsync(CleanupFlow flow, params Finding[] findings) =>
        flow.DeleteAsync([.. findings.Select(finding => (new Row { Title = finding.Title }, finding))], row => _removed.Add(row.Title));

    private sealed class Row() : SelectableRow(true, true, () => { })
    {
        public string Title { get; init; } = "";
    }
}
