using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using Tertemiz.App.Controls;
using Tertemiz.App.Pages;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Model;
using Tertemiz.Core.Programs;
using Tertemiz.Core.Settings;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Screens;

[Collection(UiTests.Name)]
public sealed class ProgramsScreenTests(Ui ui)
{
    private const string Editor = "Çizim Atölyesi: Profesyonel Görüntü ve Ses Düzenleyici 2024 Deneme Sürümü";
    private const string Runtime = "Microsoft Visual C++ 2015-2022 Redistributable (x64)";

    private readonly FakeComputer _computer = new()
    {
        Apps = Task.FromResult(Samples.Apps),
        AppLeftovers = Task.FromResult<IReadOnlyList<Finding>>(
            [Samples.Leftover with { Recommended = false }, Samples.Broken with { Recommended = false }]),
    };

    [Theory]
    [InlineData("koyu", AppTheme.Dark, 1100, 1.0)]
    [InlineData("acik", AppTheme.Light, 1100, 1.0)]
    [InlineData("dar", AppTheme.Dark, 520, 1.0)]
    [InlineData("buyuk-yazi", AppTheme.Light, 1100, 1.75)]
    public Task Sayfa_her_görünümde_açılır(string name, AppTheme theme, double width, double textScale) => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell, theme, width, 1060, textScale);
        ProgramsPageModel page = await OpenAsync(shell);
        page.Items.OfType<ComponentSection>().Single().IsExpanded = true;
        await window.SaveAsync($"programlar-1-{name}");
        Assert.Equal("3 program ve 2 oyun, boyutu bilinenler toplam 88 GB.", page.Summary);
        Assert.Equal("2 tanesi 3 aydan uzun süredir açılmadı; 69 GB yer kaplıyor.", page.UnusedSummary);

        await ScrollToEndAsync(window);
        await window.SaveAsync($"programlar-1-{name}-alt");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Aradığın burada yok mu?");
    });

    [Theory]
    [InlineData("koyu", AppTheme.Dark, 1100, 1.0)]
    [InlineData("acik", AppTheme.Light, 1100, 1.0)]
    [InlineData("dar", AppTheme.Dark, 520, 1.0)]
    [InlineData("buyuk-yazi", AppTheme.Light, 1100, 1.75)]
    public Task Geride_kalanlar_her_görünümde_listelenir(string name, AppTheme theme, double width, double textScale) =>
        ui.Run(async () =>
        {
            var shell = new ShellViewModel(_computer);
            using var window = new TestWindow(shell, theme, width, 1060, textScale);
            ProgramsPageModel page = await OpenAsync(shell);
            await UninstallAsync(shell, page, "Discord");
            page.Removals.Single().Rows[0].IsSelected = true;
            await window.SaveAsync($"programlar-2-kalanlar-{name}");
            Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Discord kaldırıldı");
        });

    [Fact]
    public Task En_büyük_üstte_yardımcı_parçalar_sonda_kapalı_durur() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        ProgramsPageModel page = await OpenAsync(shell);
        Assert.Equal(["Işık Yolu", "Fırtına Adası", Editor, "Discord", "Riot Vanguard"], Names(page));
        Assert.IsType<ProgramsHead>(page.Items[0]);
        ComponentSection components = Assert.IsType<ComponentSection>(page.Items[^2]);
        Assert.IsType<ProgramsFoot>(page.Items[^1]);
        Assert.Equal("2 parça, 174 MB", components.CountText);

        components.IsExpanded = true;
        Assert.Equal(["Işık Yolu", "Fırtına Adası", Editor, "Discord", "Riot Vanguard", "PhysX", Runtime], Names(page));
        components.IsExpanded = false;
        Assert.Equal(5, Names(page).Length);
    });

    [Fact]
    public Task Satır_bildiğini_ve_bilmediğini_yazar() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        ProgramsPageModel page = await OpenAsync(shell);
        page.Items.OfType<ComponentSection>().Single().IsExpanded = true;
        AppRow game = Row(page, "Işık Yolu");
        AppRow guard = Row(page, "Riot Vanguard");
        Assert.Equal("Son açılış: 4 ay önce", game.Details);
        Assert.Equal(("63 GB", 1.0, "Uzun süredir açılmadı"), (game.Size, game.Share, game.BadgeText));
        Assert.Equal("Riot Games, Inc. · Son açılışı bilinmiyor · Boyutu bilinmiyor", guard.Details);
        Assert.Equal(("", 0.0, null), (guard.Size, guard.Share, guard.BadgeText));
        Assert.Equal("Oyun korumasıyla ilgili: kaldırırsan onu isteyen oyunlar açılmayabilir.", guard.Caution);
        Assert.Equal("Yardımcı parça · Microsoft Corporation · Boyutu yaklaşık", Row(page, Runtime).Details);
        Assert.Null(Row(page, Runtime).ShowInFolder);
    });

    [Fact]
    public Task Sıralama_değişir_ve_bilinmeyen_açılış_sona_kalır() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        ProgramsPageModel page = await OpenAsync(shell);
        page.Order.Selected = page.Order.Items.Single(choice => choice.Value == AppOrder.Unused);
        Assert.Equal([Editor, "Işık Yolu", "Discord", "Fırtına Adası", "Riot Vanguard"], Names(page));

        page.Order.Selected = page.Order.Items.Single(choice => choice.Value == AppOrder.Name);
        Assert.Equal([Editor, "Discord", "Fırtına Adası", "Işık Yolu", "Riot Vanguard"], Names(page));
    });

    [Theory]
    [InlineData("isik", new[] { "Işık Yolu" })]
    [InlineData("ÇİZİM", new[] { Editor })]
    [InlineData("örnek", new[] { "Fırtına Adası", Editor })]
    [InlineData("visual c", new[] { Runtime })]
    [InlineData("   ", new[] { "Işık Yolu", "Fırtına Adası", Editor, "Discord", "Riot Vanguard" })]
    public Task Arama_harf_ayırmaz_yayımcıya_ve_yardımcı_parçalara_da_bakar(string query, string[] expected) => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        ProgramsPageModel page = await OpenAsync(shell);
        page.Query = query;
        Assert.Equal(expected, Names(page));
        Assert.False(page.HasNoMatch);
    });

    [Fact]
    public Task Arama_kutusu_yazarken_yerinden_oynamaz_ve_temizlenir() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        ProgramsPageModel page = await OpenAsync(shell);
        SearchBox box = window.Visible<SearchBox>().Single();
        AutomationPeer peer = UIElementAutomationPeer.CreatePeerForElement(box);
        Assert.Equal("Program ara", peer.GetName());
        Assert.DoesNotContain(window.Visible<Button>(), button => AutomationProperties.GetName(button) == "Aramayı temizle");

        box.Text = "yok böyle bir şey";
        await window.SaveAsync("programlar-3-aranan-yok");
        Assert.Same(box, window.Visible<SearchBox>().Single());
        Assert.True(page.HasNoMatch);
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Aramana uyan program yok");

        Button clear = window.Visible<Button>().Single(button => AutomationProperties.GetName(button) == "Aramayı temizle");
        Assert.Contains(window.Spoken(), element => element.Name == "Aramayı temizle" && element.TakesFocus);
        ((IInvokeProvider)new ButtonAutomationPeer(clear)).Invoke();
        await Ui.SettleAsync();
        Assert.Equal(("", "", false), (box.Text, page.Query, page.HasNoMatch));
        Assert.Same(box, window.Visible<SearchBox>().Single());

        box.Text = "discord";
        var escape = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(box)!, 0, Key.Escape)
        {
            RoutedEvent = Keyboard.PreviewKeyDownEvent,
        };
        box.RaiseEvent(escape);
        Assert.Equal("", page.Query);
        Assert.True(escape.Handled);
    });

    [Fact]
    public Task Vazgeçilirse_kaldırıcı_açılmaz() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        ProgramsPageModel page = await OpenAsync(shell);
        await Ui.RunAsync(Row(page, "Discord").Uninstall);
        await window.SaveAsync("programlar-4-soru");
        Assert.Equal("Discord kaldırılsın mı?", shell.Prompts.Question?.Title);
        Assert.Equal("Kaldırıcıyı aç", shell.Prompts.Question?.Confirm);

        await Ui.RunAsync(shell.Prompts.Decline);
        Assert.Empty(_computer.Calls);
        Assert.Empty(page.Removals);
    });

    [Fact]
    public Task Program_kaldırılınca_listeden_çıkar_ve_geride_kalanlar_işaretsiz_listelenir() => ui.Run(async () =>
    {
        var uninstalling = new TaskCompletionSource();
        _computer.Uninstalling = uninstalling.Task;
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        ProgramsPageModel page = await OpenAsync(shell);
        await UninstallAsync(shell, page, "Discord");
        await window.SaveAsync("programlar-5-bekleniyor");
        RemovalCard card = page.Removals.Single();
        Assert.Equal(["kaldırıcıyı aç: Discord"], _computer.Calls);
        Assert.Equal(("Discord kaldırılıyor", true, "Beklemeyi bırak"), (card.Title, card.IsWorking, card.CloseText));
        Assert.Contains("Discord", Names(page));

        uninstalling.SetResult();
        await Ui.SettleAsync();
        Assert.Equal(("Discord kaldırıldı", false, "Kalsın"), (card.Title, card.IsWorking, card.CloseText));
        Assert.DoesNotContain("Discord", Names(page));
        Assert.Equal(2, card.Rows.Count);
        Assert.DoesNotContain(card.Rows, row => row.IsSelected);
        Assert.False(card.Selection.IsVisible);
        Assert.StartsWith("Geride 2 parça kaldı, toplam 640 MB.", card.Text, StringComparison.Ordinal);
        Assert.Equal("2 program ve 2 oyun, boyutu bilinenler toplam 87 GB.", page.Summary);
    });

    [Fact]
    public Task Geride_kalan_seçilip_onaylanınca_silinir() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        ProgramsPageModel page = await OpenAsync(shell);
        await UninstallAsync(shell, page, "Discord");
        RemovalCard card = page.Removals.Single();
        card.IsSelected = true;
        Assert.True(card.Selection.IsVisible);

        await Ui.RunAsync(card.Selection.Delete);
        Assert.Equal(["kaldırıcıyı aç: Discord"], _computer.Calls);
        await Ui.RunAsync(shell.Flow.Accept);
        Assert.Contains($"sil: {Samples.Leftover.Title}, {Samples.Broken.Title}", _computer.Calls);
        Assert.Empty(card.Rows);
        Assert.Equal((RemovalStage.Clean, "Geride başka bir şey kalmadı.", "Kapat"), (card.Stage, card.Text, card.CloseText));

        await Ui.RunAsync(card.Close);
        Assert.Empty(page.Removals);
    });

    [Fact]
    public Task Geride_bir_şey_kalmadıysa_bunu_söyler() => ui.Run(async () =>
    {
        _computer.AppLeftovers = Task.FromResult<IReadOnlyList<Finding>>([]);
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        ProgramsPageModel page = await OpenAsync(shell);
        await UninstallAsync(shell, page, "Discord");
        await window.SaveAsync("programlar-6-temiz");
        Assert.Equal("Geride bir şey kalmadı.", page.Removals.Single().Text);
    });

    [Fact]
    public Task Kaldırıcı_açılmazsa_Windowsun_listesi_önerilir() => ui.Run(async () =>
    {
        _computer.Succeeds = false;
        var shell = new ShellViewModel(_computer);
        ProgramsPageModel page = await OpenAsync(shell);
        await UninstallAsync(shell, page, "Discord");
        Assert.Empty(page.Removals);
        Assert.Equal(("Kaldırıcı açılmadı: Discord", "Windows'un listesini aç"), (shell.Prompts.Notice?.Text, shell.Prompts.Notice?.ActionText));

        _computer.Succeeds = true;
        shell.Prompts.Notice!.Action!.Execute(null);
        Assert.Equal("aç: ms-settings:appsfeatures", _computer.Calls[^1]);
    });

    [Fact]
    public Task Tertemiz_açamıyorsa_oyunu_kullanıcının_kaldırmasını_bekler() => ui.Run(async () =>
    {
        InstalledApp game = Samples.Apps.Apps.Single(app => app.Name == "Fırtına Adası") with
        {
            Uninstall = new UninstallStart(UninstallRoute.Epic, null),
        };
        _computer.Apps = Task.FromResult(new AppList([game], KnowsRuns: true));
        _computer.Uninstalling = new TaskCompletionSource().Task;
        var shell = new ShellViewModel(_computer);
        ProgramsPageModel page = await OpenAsync(shell);
        await Ui.RunAsync(Row(page, game.Name).Uninstall);
        Assert.Equal("Beklemeye başla", shell.Prompts.Question?.Confirm);

        await Ui.RunAsync(shell.Prompts.Accept);
        Assert.Empty(_computer.Calls);
        Assert.Equal(RemovalStage.Waiting, page.Removals.Single().Stage);
    });

    [Fact]
    public Task Beklemek_bırakılınca_program_listede_kalır_ve_yeniden_başlatılabilir() => ui.Run(async () =>
    {
        _computer.Uninstalling = new TaskCompletionSource().Task;
        var shell = new ShellViewModel(_computer);
        ProgramsPageModel page = await OpenAsync(shell);
        await UninstallAsync(shell, page, "Discord");
        await UninstallAsync(shell, page, "Discord");
        RemovalCard card = page.Removals.Single();

        await Ui.RunAsync(card.Close);
        Assert.Empty(page.Removals);
        Assert.Contains("Discord", Names(page));

        await UninstallAsync(shell, page, "Discord");
        Assert.Equal(RemovalStage.Waiting, page.Removals.Single().Stage);
    });

    [Fact]
    public Task Geride_kalanlar_aranamazsa_yeniden_denenir() => ui.Run(async () =>
    {
        _computer.AppLeftovers = Task.FromException<IReadOnlyList<Finding>>(new IOException("deneme"));
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        using var failures = new Failures();
        ProgramsPageModel page = await OpenAsync(shell);
        await UninstallAsync(shell, page, "Discord");
        await window.SaveAsync("programlar-7-aranamadi");
        RemovalCard card = page.Removals.Single();
        Assert.Equal(["deneme"], failures.Messages);
        Assert.Equal((RemovalStage.Failed, "Geride kalanlar aranırken bir sorun çıktı."), (card.Stage, card.Text));

        _computer.AppLeftovers = Task.FromResult<IReadOnlyList<Finding>>([Samples.Leftover]);
        await Ui.RunAsync(card.Search);
        Assert.Equal((RemovalStage.Found, 1), (card.Stage, card.Rows.Count));
    });

    [Fact]
    public Task Bir_daha_önerme_denen_parça_kaybolur_ve_geri_alınır() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        ProgramsPageModel page = await OpenAsync(shell);
        await UninstallAsync(shell, page, "Discord");
        RemovalCard card = page.Removals.Single();
        await Ui.RunAsync(card.Rows[0].Ignore);
        await Ui.RunAsync(card.Rows[0].Ignore);
        Assert.Equal(RemovalStage.Clean, card.Stage);
        Assert.Equal([Samples.Leftover.Key, Samples.Broken.Key], _computer.Settings.Ignored.Select(item => item.Key));

        shell.Prompts.Notice!.Action!.Execute(null);
        Assert.Equal((RemovalStage.Found, Samples.Broken.Title), (card.Stage, card.Rows.Single().Finding.Title));
        Assert.Equal([Samples.Leftover.Key], _computer.Settings.Ignored.Select(item => item.Key));
    });

    [Fact]
    public Task Listenin_sonunda_kaldırılan_programın_kartı_görünür() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell, height: 520);
        ProgramsPageModel page = await OpenAsync(shell);
        ScrollViewer scroller = await ScrollToEndAsync(window);
        Assert.True(scroller.VerticalOffset > 100);

        await UninstallAsync(shell, page, "Riot Vanguard");
        Assert.Equal(0, scroller.VerticalOffset);
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Riot Vanguard kaldırıldı");
    });

    [Theory]
    [InlineData("Riot Vanguard", "Dikkat: Oyun korumasıyla ilgili.", "Kaldırıcıyı aç")]
    [InlineData("PhysX", "Dikkat: Bu bir yardımcı parça.", "Kaldırıcıyı aç")]
    [InlineData("Işık Yolu", "Steam açılacak;", "Steam'i aç")]
    [InlineData("Fırtına Adası", "Epic Games Launcher'ın kitaplığı açılacak;", "Kitaplığı aç")]
    public Task Soru_programa_göre_uyarır(string name, string start, string confirm) => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        ProgramsPageModel page = await OpenAsync(shell);
        page.Query = name;
        await Ui.RunAsync(Row(page, name).Uninstall);
        Question question = shell.Prompts.Question!;
        Assert.StartsWith(start, question.Detail, StringComparison.Ordinal);
        Assert.EndsWith("sen seçmeden hiçbirini silmez.", question.Detail, StringComparison.Ordinal);
        Assert.Equal((confirm, false), (question.Confirm, question.IsDestructive));
    });

    [Fact]
    public Task Normal_kullanıcıya_yönetici_olunca_ne_değişeceği_yazar() => ui.Run(async () =>
    {
        _computer.IsElevated = false;
        _computer.Apps = Task.FromResult(Samples.Apps with { KnowsRuns = false });
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        ProgramsPageModel page = await OpenAsync(shell);
        await window.SaveAsync("programlar-8-normal-kullanici");
        Assert.StartsWith("Tertemiz'i yönetici olarak açarsan", page.AdminNotice, StringComparison.Ordinal);
        Assert.Null(page.RunNotice);
        Assert.Equal("Boyutu bilinmiyor", Row(page, "Riot Vanguard").Details.Split(" · ")[^1]);
        Assert.DoesNotContain("açılışı", Row(page, "Riot Vanguard").Details, StringComparison.Ordinal);

        page.RestartElevated.Execute(null);
        Assert.Equal(["yönetici: Programs"], _computer.Calls);
    });

    [Fact]
    public Task Yönetici_de_açılışları_okuyamıyorsa_nedenini_yazar() => ui.Run(async () =>
    {
        _computer.Apps = Task.FromResult(Samples.Apps with { KnowsRuns = false });
        var shell = new ShellViewModel(_computer);
        ProgramsPageModel page = await OpenAsync(shell);
        Assert.Null(page.AdminNotice);
        Assert.StartsWith("Bu bilgisayarda Windows, programların ne zaman açıldığını kaydetmiyor.", page.RunNotice, StringComparison.Ordinal);
    });

    [Fact]
    public Task Okunurken_bunu_söyler() => ui.Run(async () =>
    {
        _computer.Gate = new TaskCompletionSource().Task;
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        ProgramsPageModel page = await OpenAsync(shell);
        await window.SaveAsync("programlar-9-okunuyor");
        Assert.Equal((ProgramsStage.Reading, 0.35), (page.Stage, page.Progress));
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Programlar okunuyor…");
    });

    [Fact]
    public Task Okunamazsa_bunu_söyler_ve_yeniden_denenir() => ui.Run(async () =>
    {
        _computer.Apps = Task.FromException<AppList>(new IOException("deneme"));
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        using var failures = new Failures();
        ProgramsPageModel page = await OpenAsync(shell);
        await window.SaveAsync("programlar-10-okunamadi");
        Assert.Equal(["deneme"], failures.Messages);
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Programlar okunamadı");

        _computer.Apps = Task.FromResult(Samples.Apps);
        await Ui.RunAsync(page.Read);
        Assert.Equal((ProgramsStage.Ready, 5), (page.Stage, Names(page).Length));
    });

    [Fact]
    public Task Hiç_program_yoksa_bunu_söyler() => ui.Run(async () =>
    {
        _computer.Apps = Task.FromResult(AppList.Empty);
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        ProgramsPageModel page = await OpenAsync(shell);
        await window.SaveAsync("programlar-11-bos");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Kurulu program yok");
        Assert.Empty(window.Visible<SearchBox>());

        page.OpenWindowsList.Execute(null);
        Assert.Equal(["aç: ms-settings:appsfeatures"], _computer.Calls);
    });

    [Fact]
    public Task Sayfaya_dönünce_yeniden_okunmaz() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        ProgramsPageModel page = await OpenAsync(shell);
        AppRow first = page.Items.OfType<AppRow>().First();
        shell.Open(PageKind.Scan);
        shell.Open(PageKind.Programs);
        await Ui.SettleAsync();
        Assert.Same(first, page.Items.OfType<AppRow>().First());

        await Ui.RunAsync(page.Read);
        Assert.NotSame(first, page.Items.OfType<AppRow>().First());
    });

    private static async Task<ProgramsPageModel> OpenAsync(ShellViewModel shell)
    {
        shell.Open(PageKind.Programs);
        await Ui.SettleAsync();
        return (ProgramsPageModel)shell.Current;
    }

    private static async Task<ScrollViewer> ScrollToEndAsync(TestWindow window)
    {
        ScrollViewer scroller = window.Visible<ScrollViewer>().Single(viewer => viewer.Name == "Scroller");
        scroller.ScrollToEnd();
        await Ui.SettleAsync();
        return scroller;
    }

    private static async Task UninstallAsync(ShellViewModel shell, ProgramsPageModel page, string name)
    {
        await Ui.RunAsync(Row(page, name).Uninstall);
        await Ui.RunAsync(shell.Prompts.Accept);
    }

    private static AppRow Row(ProgramsPageModel page, string name) => page.Items.OfType<AppRow>().Single(row => row.Name == name);

    private static string[] Names(ProgramsPageModel page) => [.. page.Items.OfType<AppRow>().Select(row => row.Name)];
}
