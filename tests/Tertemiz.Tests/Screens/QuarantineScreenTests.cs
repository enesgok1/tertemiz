using System.Windows.Controls;
using Tertemiz.App.Pages;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Cleaning;
using Tertemiz.Core.Model;
using Tertemiz.Core.Settings;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Screens;

[Collection(UiTests.Name)]
public sealed class QuarantineScreenTests(Ui ui)
{
    private readonly FakeComputer _computer = new()
    {
        Quarantine =
        {
            Samples.Quarantined("OrbitMenu", FindingCategory.Cheats, 0),
            Samples.Quarantined("Eski Oyun Başlatıcısı", FindingCategory.Leftovers, 9),
            Samples.Quarantined("Rastgele adlı klasör (ab3974edfd9b1116485ba884340b96f5)", FindingCategory.Cheats, 28),
        },
        History = Samples.History,
    };

    [Theory]
    [InlineData("koyu", AppTheme.Dark, 1100, 740, 1.0)]
    [InlineData("acik", AppTheme.Light, 1100, 1061, 1.0)]
    [InlineData("dar", AppTheme.Dark, 520, 1061, 1.0)]
    [InlineData("buyuk-yazi", AppTheme.Light, 1100, 1061, 1.75)]
    public Task Sayfa_her_görünümde_açılır(string name, AppTheme theme, double width, double height, double textScale) => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell, theme, width, height, textScale);
        QuarantinePageModel page = Open(shell);
        await Ui.SettleAsync();
        page.History[0].IsExpanded = true;
        await window.SaveAsync($"karantina-1-{name}");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "3 öğe saklanıyor · 285 MB");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Bugüne kadar 4 temizlikte 31 GB yer boşaldı.");

        window.Visible<ScrollViewer>().FirstOrDefault(scroll => scroll.ScrollableHeight > 0)?.ScrollToEnd();
        await window.SaveAsync($"karantina-1-{name}-alt");
    });

    [Fact]
    public Task Karantina_okunurken_bunu_söyler() => ui.Run(async () =>
    {
        _computer.Gate = new TaskCompletionSource().Task;
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        Open(shell);
        await window.SaveAsync("karantina-2-okunuyor");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Karantina okunuyor…");
    });

    [Fact]
    public Task Karantina_okunamazsa_bunu_söyler_ve_yeniden_denenir() => ui.Run(async () =>
    {
        _computer.Gate = Task.FromException(new IOException("deneme"));
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        using var failures = new Failures();
        QuarantinePageModel page = Open(shell);
        await window.SaveAsync("karantina-3-okunamadi");
        Assert.Equal(["deneme"], failures.Messages);
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Karantina okunamadı");

        _computer.Gate = null;
        await Ui.RunAsync(page.Read);
        Assert.Equal(QuarantineStage.Ready, page.Stage);
        Assert.Equal(3, page.Rows.Count);
    });

    [Fact]
    public Task Karantina_ve_geçmiş_boşsa_bunu_söyler() => ui.Run(async () =>
    {
        _computer.Quarantine.Clear();
        _computer.History = CleanupHistory.Empty;
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        QuarantinePageModel page = Open(shell);
        await window.SaveAsync("karantina-4-bos");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Karantina boş");
        Assert.DoesNotContain(window.Visible<TextBlock>(), text => text.Text == "Yapılan temizlikler");
        Assert.Null(page.Summary);
        Assert.False(page.CanDeleteAll);
    });

    [Fact]
    public Task Geri_yüklenen_satır_listeden_çıkar_notu_söylenir() => ui.Run(async () =>
    {
        _computer.RestoreResult = new RestoreResult([], [@"Eski yerinde aynı adda bir şey olduğu için adı değişti: OrbitMenu (2)"]);
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        QuarantinePageModel page = Open(shell);
        await Ui.SettleAsync();

        await Ui.RunAsync(page.Rows[0].Restore);
        Assert.Equal(["geri yükle: OrbitMenu"], _computer.Calls);
        Assert.Equal(
            "Geri yüklendi: OrbitMenu. Eski yerinde aynı adda bir şey olduğu için adı değişti: OrbitMenu (2)", shell.Prompts.Notice?.Text);
        Assert.DoesNotContain(page.Rows, row => row.Title == "OrbitMenu");
        Assert.Equal("2 öğe saklanıyor · 190 MB", page.Summary);
    });

    [Fact]
    public Task Geri_yüklenemeyen_satır_nedeniyle_yerinde_kalır() => ui.Run(async () =>
    {
        _computer.RestoreResult = new RestoreResult([@"C:\Users\deneme\AppData\Local\OrbitMenu: Windows bu klasöre yazmaya izin vermedi."], []);
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        QuarantinePageModel page = Open(shell);
        await Ui.SettleAsync();
        QuarantineRow orbit = page.Rows[0];

        await Ui.RunAsync(orbit.Restore);
        await window.SaveAsync("karantina-5-geri-yuklenemedi");
        Assert.Equal("Geri yüklenemedi: OrbitMenu. Nedeni satırında yazıyor.", shell.Prompts.Notice?.Text);
        Assert.Same(orbit, page.Rows[0]);
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text.EndsWith("yazmaya izin vermedi.", StringComparison.Ordinal));
    });

    [Fact]
    public Task İş_sürerken_satır_bunu_söyler_ikinci_istek_sayılmaz() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        QuarantinePageModel page = Open(shell);
        await Ui.SettleAsync();
        var gate = new TaskCompletionSource();
        _computer.Gate = gate.Task;

        await Ui.RunAsync(page.Rows[1].Restore);
        await Ui.RunAsync(page.Rows[1].Delete);
        await window.SaveAsync("karantina-6-suruyor");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Geri yükleniyor…");
        Assert.False(shell.Prompts.IsAsking);
        Assert.Equal(["geri yükle: Eski Oyun Başlatıcısı"], _computer.Calls);

        _computer.Gate = null;
        gate.SetResult();
        await Ui.SettleAsync();
        Assert.Equal(2, page.Rows.Count);
    });

    [Fact]
    public Task Kalıcı_silme_sorulmadan_yapılmaz() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        QuarantinePageModel page = Open(shell);
        await Ui.SettleAsync();

        await Ui.RunAsync(page.Rows[0].Delete);
        await window.SaveAsync("karantina-7-soru");
        await Ui.RunAsync(shell.Prompts.Decline);
        Assert.Empty(_computer.Calls);

        await Ui.RunAsync(page.Rows[0].Delete);
        await Ui.RunAsync(shell.Prompts.Accept);
        Assert.Equal(["karantinadan sil: OrbitMenu"], _computer.Calls);
        Assert.Equal("Kalıcı silindi: OrbitMenu. 95 MB yer boşaldı.", shell.Prompts.Notice?.Text);
        Assert.Equal(2, page.Rows.Count);
    });

    [Fact]
    public Task Silinemeyen_satır_nedeniyle_yerinde_kalır() => ui.Run(async () =>
    {
        _computer.Succeeds = false;
        var shell = new ShellViewModel(_computer);
        QuarantinePageModel page = Open(shell);
        await Ui.RunAsync(page.Read);

        await Ui.RunAsync(page.Rows[0].Delete);
        await Ui.RunAsync(shell.Prompts.Accept);
        Assert.Equal("Silinemedi: OrbitMenu. Windows izin vermedi.", shell.Prompts.Notice?.Text);
        Assert.Equal("Windows izin vermedi.", page.Rows[0].Problem);

        await Ui.RunAsync(page.DeleteAll);
        await Ui.RunAsync(shell.Prompts.Accept);
        Assert.Equal("3 öğe silinemedi, nedeni satırında yazıyor.", shell.Prompts.Notice?.Text);
        Assert.Equal(3, page.Rows.Count);
    });

    [Fact]
    public Task Hepsi_tek_soruyla_silinir() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        QuarantinePageModel page = Open(shell);
        await Ui.SettleAsync();

        await Ui.RunAsync(page.DeleteAll);
        Assert.Equal("3 öğe kalıcı silinsin mi?", shell.Prompts.Question?.Title);
        Assert.Equal("Bu işlem geri alınamaz. 285 MB yer boşalacak.", shell.Prompts.Question?.Detail);
        await Ui.RunAsync(shell.Prompts.Accept);
        await window.SaveAsync("karantina-8-hepsi-silindi");
        Assert.Equal(3, _computer.Calls.Count);
        Assert.Equal("3 öğe kalıcı silindi. 285 MB yer boşaldı.", shell.Prompts.Notice?.Text);
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Karantina boş");
    });

    [Fact]
    public Task Yönetici_olarak_alınanlar_yönetici_olmadan_geri_yüklenemez() => ui.Run(async () =>
    {
        _computer.IsElevated = false;
        _computer.Quarantine.Insert(1, Samples.Quarantined("Kernel sürücüsü", FindingCategory.Cheats, 2, requiresAdmin: true));
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell, height: 1061);
        QuarantinePageModel page = Open(shell);
        await window.SaveAsync("karantina-9-yonetici");
        Assert.Equal(3, window.Visible<Button>().Count(button => button.Content as string == "Geri yükle"));
        Assert.StartsWith("1 öğe yönetici olarak alınmış.", page.AdminNotice, StringComparison.Ordinal);

        await Ui.RunAsync(page.DeleteAll);
        Assert.EndsWith("Yönetici olarak alınan 1 öğe kalacak.", shell.Prompts.Question?.Detail, StringComparison.Ordinal);
        await Ui.RunAsync(shell.Prompts.Accept);
        Assert.Equal("Kernel sürücüsü", Assert.Single(page.Rows).Title);
        Assert.False(page.CanDeleteAll);

        await Ui.RunAsync(page.RestartElevated);
        Assert.Equal("yönetici: Quarantine", _computer.Calls[^1]);
    });

    [Theory]
    [InlineData(30, 0, false, "Hile kalıntıları · 95 MB · bugün alındı · 30 gün daha saklanır")]
    [InlineData(30, 9, false, "Hile kalıntıları · 95 MB · 1 hafta önce alındı · 21 gün daha saklanır")]
    [InlineData(7, 9, false, "Hile kalıntıları · 95 MB · 1 hafta önce alındı · süresi doldu, Tertemiz bir daha açılınca silinir")]
    [InlineData(7, 9, true, "Hile kalıntıları · 95 MB · 1 hafta önce alındı · süresi doldu, Tertemiz yönetici olarak açılınca silinir")]
    [InlineData(0, 9, false, "Hile kalıntıları · 95 MB · 1 hafta önce alındı · sen silene kadar saklanır")]
    public Task Ne_kadar_daha_saklanacağı_yazar(int keepDays, int daysAgo, bool isLocked, string expected) => ui.Run(async () =>
    {
        _computer.Settings.QuarantineDays = keepDays;
        _computer.Quarantine.Clear();
        _computer.Quarantine.Add(Samples.Quarantined("OrbitMenu", FindingCategory.Cheats, daysAgo, requiresAdmin: isLocked));
        var shell = new ShellViewModel(_computer);
        QuarantinePageModel page = Open(shell);
        await Ui.RunAsync(page.Read);
        Assert.Equal(expected, page.Rows[0].Details);
    });

    [Fact]
    public Task Yeniden_okununca_satırlar_ve_açık_dökümler_yerinde_kalır() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        QuarantinePageModel page = Open(shell);
        await Ui.RunAsync(page.Read);
        QuarantineRow[] before = [.. page.Rows];
        page.History[0].IsExpanded = true;

        _computer.Quarantine.Insert(0, Samples.Quarantined("Yeni gelen", FindingCategory.Leftovers, 0));
        _computer.Quarantine.RemoveAt(2);
        await page.ShowAsync();
        Assert.Equal(["Yeni gelen", before[0].Title, before[2].Title], page.Rows.Select(row => row.Title));
        Assert.Same(before[0], page.Rows[1]);
        Assert.True(page.History[0].IsExpanded);
    });

    [Fact]
    public Task Geçmiş_silinince_toplam_kalır() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        QuarantinePageModel page = Open(shell);
        await Ui.SettleAsync();
        Assert.Equal("2 öğe · 3 GB boşaldı · 8 KB karantinaya alındı", page.History[0].Details);
        Assert.Equal("1 öğe · 5 GB Geri Dönüşüm Kutusu'na taşındı", page.History[1].Details);

        await Ui.RunAsync(page.ClearHistory);
        await Ui.RunAsync(shell.Prompts.Accept);
        Assert.Equal(["geçmişi sil"], _computer.Calls);
        Assert.Equal("Geçmiş silindi.", shell.Prompts.Notice?.Text);
        Assert.Empty(page.History);
        Assert.Equal("Bugüne kadar 4 temizlikte 31 GB yer boşaldı.", page.HistorySummary);
    });

    private static QuarantinePageModel Open(ShellViewModel shell)
    {
        shell.Open(PageKind.Quarantine);
        return (QuarantinePageModel)shell.Current;
    }
}
