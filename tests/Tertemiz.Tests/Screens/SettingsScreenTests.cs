using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Tertemiz.App.Controls;
using Tertemiz.App.Mvvm;
using Tertemiz.App.Pages;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Settings;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Screens;

[Collection(UiTests.Name)]
public sealed class SettingsScreenTests(Ui ui)
{
    private readonly FakeComputer _computer = new()
    {
        Settings =
        {
            Ignored =
            {
                new IgnoredItem("kalinti:a", "Eski Oyun Başlatıcısı"),
                new IgnoredItem("hile:b", "Rastgele adlı klasör (ab3974edfd9b1116485ba884340b96f5)"),
            },
        },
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
        Open(shell);
        await window.SaveAsync($"ayarlar-1-{name}");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Eski Oyun Başlatıcısı");

        window.Visible<ScrollViewer>().FirstOrDefault(scroll => scroll.ScrollableHeight > 0)?.ScrollToEnd();
        await window.SaveAsync($"ayarlar-1-{name}-alt");
    });

    [Fact]
    public Task Ekran_okuyucu_seçeneklerin_hangi_ayara_ait_olduğunu_söyler() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        SettingsPageModel page = Open(shell);
        await Ui.SettleAsync();

        // Pencerenin ilk listesi soldaki menü.
        string[] names = [.. window.Visible<ChoiceList>().Skip(1).Select(list => UIElementAutomationPeer.CreatePeerForElement(list).GetName())];
        Assert.Equal(page.Rows.Select(row => row.Title), names);
    });

    [Fact]
    public Task Görünüm_seçilince_hemen_değişir_ve_kaydedilir() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        SettingsPageModel page = Open(shell);
        AppTheme? shown = null;
        page.ThemeChanged += (_, _) => shown = _computer.Settings.Theme;
        await Ui.SettleAsync();

        ChoiceList list = window.Visible<ChoiceList>().ElementAt(1);
        ((ListBoxItem)list.ItemContainerGenerator.ContainerFromIndex(1)).IsSelected = true;
        await Ui.SettleAsync();

        Assert.Equal((AppTheme.Light, AppTheme.Light), (shown, _computer.Settings.Theme));
        Assert.Equal(["ayarları yaz"], _computer.Calls);
    });

    [Fact]
    public Task Süreler_kendi_ayarına_yazılır() => ui.Run(() =>
    {
        SettingsPageModel page = Open(new ShellViewModel(_computer));

        Choose(page, "Karantinada saklama süresi", 0);
        Choose(page, "Eski program ve oyun kalıntıları", 90);
        Choose(page, "Eski kurulum dosyaları", 180);

        AppSettings settings = _computer.Settings;
        Assert.Equal((0, 90, 180), (settings.QuarantineDays, settings.LeftoverAgeDays, settings.DownloadAgeDays));
        Assert.Equal(["ayarları yaz", "ayarları yaz", "ayarları yaz"], _computer.Calls);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Ayar_kaydedilemezse_bunu_söyler() => ui.Run(() =>
    {
        _computer.Succeeds = false;
        var shell = new ShellViewModel(_computer);

        Choose(Open(shell), "Görünüm", AppTheme.Dark);

        Assert.Equal("Ayar kaydedilemedi, Tertemiz kapanınca eski haline döner. Tekrar dene.", shell.Prompts.Notice?.Text);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Hatırlatma_kurulunca_kaydedilir() => ui.Run(() =>
    {
        Choose(Open(new ShellViewModel(_computer)), "Hatırlatma", ReminderFrequency.Weekly);

        Assert.Equal(["hatırlatma: Weekly", "ayarları yaz"], _computer.Calls);
        Assert.Equal(ReminderFrequency.Weekly, _computer.Settings.Reminder);
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(true, "Hatırlatma ayarlanamadı. Tekrar dene.")]
    [InlineData(false, "Hatırlatma ayarlanamadı. Tertemiz'i yönetici olarak açıp tekrar dene.")]
    public Task Hatırlatma_kurulamazsa_açık_görünmez(bool isElevated, string notice) => ui.Run(() =>
    {
        _computer.Succeeds = false;
        _computer.IsElevated = isElevated;
        var shell = new ShellViewModel(_computer);
        SettingsPageModel page = Open(shell);

        Choose(page, "Hatırlatma", ReminderFrequency.Monthly);

        Assert.Equal(["hatırlatma: Monthly"], _computer.Calls);
        Assert.Equal((ReminderFrequency.Off, ReminderFrequency.Off), (_computer.Settings.Reminder, Options<ReminderFrequency>(page, "Hatırlatma").Value));
        Assert.Equal(notice, shell.Prompts.Notice?.Text);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Hatırlatmada_art_arda_seçilenlerden_sonuncusu_geçerli_olur() => ui.Run(async () =>
    {
        var gate = new TaskCompletionSource();
        _computer.Gate = gate.Task;
        SettingsPageModel page = Open(new ShellViewModel(_computer));

        Choose(page, "Hatırlatma", ReminderFrequency.Weekly);
        Choose(page, "Hatırlatma", ReminderFrequency.Off);
        Choose(page, "Hatırlatma", ReminderFrequency.Monthly);
        Assert.Equal(["hatırlatma: Weekly"], _computer.Calls);

        gate.SetResult();
        await System.Windows.Threading.Dispatcher.Yield();
        Assert.Equal(["hatırlatma: Weekly", "ayarları yaz", "hatırlatma: Monthly", "ayarları yaz"], _computer.Calls);
        Assert.Equal(ReminderFrequency.Monthly, _computer.Settings.Reminder);
    });

    [Fact]
    public Task Gizlenen_öğe_yeniden_önerilir() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        SettingsPageModel page = Open(shell);
        Assert.Equal("Eski Oyun Başlatıcısı", page.Ignored[1].Item.Title);

        await Ui.RunAsync(page.Ignored[1].Restore);
        Assert.Equal(["hile:b"], _computer.Settings.Ignored.Select(item => item.Key));
        Assert.Equal(["ayarları yaz"], _computer.Calls);
        Assert.Equal("Sonraki taramada yeniden önerilecek: Eski Oyun Başlatıcısı", shell.Prompts.Notice?.Text);
        await Ui.RunAsync(page.Ignored.Single().Restore);

        window.Visible<ScrollViewer>().First(scroll => scroll.ScrollableHeight > 0).ScrollToEnd();
        await window.SaveAsync("ayarlar-2-gizlenen-yok");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text.StartsWith("Şu an gizlediğin bir şey yok.", StringComparison.Ordinal));
    });

    [Fact]
    public Task Başka_sayfada_gizlenen_de_görünür() => ui.Run(() =>
    {
        var shell = new ShellViewModel(_computer);
        SettingsPageModel page = Open(shell);
        IReadOnlyList<IgnoredRow> before = page.Ignored;

        shell.Open(PageKind.Scan);
        shell.Open(PageKind.Settings);
        Assert.Same(before, page.Ignored);

        shell.Open(PageKind.Scan);
        _computer.Settings.Ignored.Add(new IgnoredItem("cop:c", "Yeni gizlenen"));
        shell.Open(PageKind.Settings);
        Assert.Equal("Yeni gizlenen", page.Ignored[0].Item.Title);
        return Task.CompletedTask;
    });

    [Fact]
    public Task Kayıt_klasörü_açılır_açılamazsa_söyler() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        SettingsPageModel page = Open(shell);

        await Ui.RunAsync(page.OpenAppFolder);
        Assert.Equal(["kayıt klasörünü aç"], _computer.Calls);
        Assert.Null(shell.Prompts.Notice);

        _computer.Succeeds = false;
        await Ui.RunAsync(page.OpenAppFolder);
        Assert.Equal("Klasör açılamadı. Tekrar dene.", shell.Prompts.Notice?.Text);
    });

    [Fact]
    public Task Kısayollar_yerinde_olup_olmadığını_gösterir() => ui.Run(async () =>
    {
        _computer.Shortcuts.Add(ShortcutPlace.StartMenu);
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        SettingsPageModel page = Open(shell);
        await Ui.SettleAsync();

        ToggleButton[] switches = Switches(window);
        Assert.Equal(["Masaüstü kısayolu", "Başlat menüsü kısayolu"], switches.Select(AutomationProperties.GetName));
        Assert.Equal([false, true], switches.Select(item => item.IsChecked == true));

        // Kullanıcı kısayolu elle sildi, sonra Tertemiz'e döndü.
        _computer.Shortcuts.Clear();
        await page.ShowAsync();
        Assert.All(Switches(window), item => Assert.False(item.IsChecked));
        Assert.Empty(_computer.Calls);
    });

    [Fact]
    public Task Kısayol_düğmesi_kısayolu_ekler_ve_kaldırır() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        Open(shell);
        await Ui.SettleAsync();

        Click(Switches(window)[0]);
        await Ui.SettleAsync();
        Assert.True(Switches(window)[0].IsChecked);
        Click(Switches(window)[0]);
        await Ui.SettleAsync();

        Assert.False(Switches(window)[0].IsChecked);
        Assert.Equal(["kısayol ekle: Desktop", "kısayol kaldır: Desktop"], _computer.Calls);
        Assert.Null(shell.Prompts.Notice);
    });

    [Fact]
    public Task Kısayol_eklenemezse_düğme_açık_kalmaz() => ui.Run(async () =>
    {
        _computer.Succeeds = false;
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        Open(shell);
        await Ui.SettleAsync();

        Click(Switches(window)[1]);
        await Ui.SettleAsync();

        Assert.False(Switches(window)[1].IsChecked);
        Assert.Equal("Başlat menüsü kısayolu eklenemedi. Orada “Tertemiz” adında başka bir dosya olabilir.", shell.Prompts.Notice?.Text);
    });

    private static ToggleButton[] Switches(TestWindow window) =>
        [.. window.Visible<ToggleButton>().Where(button => AutomationProperties.GetName(button).EndsWith("kısayolu", StringComparison.Ordinal))];

    private static void Click(ToggleButton button) => ((IToggleProvider)new ToggleButtonAutomationPeer(button)).Toggle();

    private static SettingsPageModel Open(ShellViewModel shell)
    {
        shell.Open(PageKind.Settings);
        return (SettingsPageModel)shell.Current;
    }

    private static Choices<T> Options<T>(SettingsPageModel page, string title) => (Choices<T>)page.Rows.First(row => row.Title == title).Options;

    private static void Choose<T>(SettingsPageModel page, string title, T value)
    {
        Choices<T> options = Options<T>(page, title);
        options.Selected = options.Items.First(item => Equals(item.Value, value));
    }
}
