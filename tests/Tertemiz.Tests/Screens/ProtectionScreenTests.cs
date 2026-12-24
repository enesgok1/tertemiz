using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Tertemiz.App.Controls;
using Tertemiz.App.Pages;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Security;
using Tertemiz.Core.Settings;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Screens;

[Collection(UiTests.Name)]
public sealed class ProtectionScreenTests(Ui ui)
{
    private static readonly ProtectionState Sound = new()
    {
        Antivirus = true,
        Firewall = true,
        AccountControl = true,
        DriverSignatures = true,
        MemoryIntegrity = true,
    };

    private readonly FakeComputer _computer = new() { Protection = Checks(Samples.Weakened), Threats = Caught(Samples.Threats) };

    [Theory]
    [InlineData("koyu", AppTheme.Dark, 1100, 1061, 1.0)]
    [InlineData("acik", AppTheme.Light, 1100, 1061, 1.0)]
    [InlineData("dar", AppTheme.Dark, 520, 1061, 1.0)]
    [InlineData("buyuk-yazi", AppTheme.Light, 1100, 1061, 1.75)]
    public Task Sayfa_her_görünümde_açılır(string name, AppTheme theme, double width, double height, double textScale) => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell, theme, width, height, textScale);
        Open(shell).IsGoodExpanded = true;
        await window.SaveAsync($"koruma-1-{name}");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "6 ayara bakman iyi olur, 4 tanesi önemli.");

        window.Visible<ScrollViewer>().First(scroll => scroll.ScrollableHeight > 0).ScrollToEnd();
        await window.SaveAsync($"koruma-1-{name}-alt");
    });

    [Fact]
    public Task Ayarlar_okunurken_bunu_söyler() => ui.Run(async () =>
    {
        _computer.Protection = new TaskCompletionSource<IReadOnlyList<ProtectionCheck>>().Task;
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        Open(shell);
        await window.SaveAsync("koruma-2-okunuyor");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Güvenlik ayarları okunuyor…");
    });

    [Fact]
    public Task Ayarlar_okunamazsa_bunu_söyler_ve_yeniden_denenir() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        _computer.Protection = Task.FromException<IReadOnlyList<ProtectionCheck>>(new IOException("deneme"));
        using var failures = new Failures();
        ProtectionPageModel page = Open(shell);
        await window.SaveAsync("koruma-3-okunamadi");
        Assert.Equal(["deneme"], failures.Messages);
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Güvenlik ayarları okunamadı");

        _computer.Protection = Checks(Samples.Weakened);
        await Ui.RunAsync(page.Read);
        Assert.Equal(ProtectionStage.Ready, page.Stage);
    });

    [Fact]
    public Task Her_şey_açıksa_bunu_söyler() => ui.Run(async () =>
    {
        _computer.Protection = Checks(Sound);
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        ProtectionPageModel page = Open(shell);
        await window.SaveAsync("koruma-4-yolunda");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Ayarlar yolunda");
        Assert.Null(page.Summary);
        Assert.Null(page.Alert);
        await Ui.RunAsync(page.OpenWindowsSecurity);
        Assert.Equal(["aç: windowsdefender://threat/"], _computer.Calls);
    });

    [Fact]
    public Task Yalnızca_yeniden_başlatma_bekleyen_ayarda_düğme_çıkmaz() => ui.Run(async () =>
    {
        _computer.Protection = Checks(Sound with { ElevatesSilently = true });
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        ProtectionPageModel page = Open(shell);
        await window.SaveAsync("koruma-7-yeniden-baslat");
        Assert.Equal("1 ayara bakman iyi olur.", page.Summary);
        Assert.DoesNotContain(window.Visible<Button>(), button => button.Content is "Ayarı aç");
    });

    [Fact]
    public Task Önemli_sorun_sayfa_açılmadan_menüde_görünür() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        await Ui.SettleAsync();
        Assert.Equal(PageKind.Scan, shell.Current.Kind);
        Assert.Equal("Koruma, 4 önemli sorun", shell.Pages.Single(page => page.Kind == PageKind.Protection).Announcement);
    });

    [Fact]
    public Task Tarama_dışı_kayıt_sorulmadan_kaldırılmaz() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        ProtectionPageModel page = Open(shell);
        await Ui.SettleAsync();
        ProtectionItem loader = Items(page).Single(item => item.Text.EndsWith("Loader", StringComparison.Ordinal));

        await Ui.RunAsync(loader.Remove!);
        await window.SaveAsync("koruma-5-soru");
        await Ui.RunAsync(shell.Prompts.Decline);
        Assert.Empty(_computer.Calls);

        await Ui.RunAsync(loader.Remove!);
        _computer.Protection = Checks(Samples.Weakened with { Exclusions = [new DefenderExclusion(ExclusionKind.Extension, ".dll")] });
        await Ui.RunAsync(shell.Prompts.Accept);
        Assert.Equal([$"tarama dışından çıkar: {loader.Text}"], _computer.Calls);
        Assert.Equal("Listeden kaldırıldı, artık taranıyor.", shell.Prompts.Notice?.Text);
        Assert.DoesNotContain(Items(page), item => item.Text == loader.Text);
    });

    [Fact]
    public Task İlkeyle_konan_kayıt_için_düğme_gösterilmez() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        ProtectionPageModel page = Open(shell);
        await Ui.RunAsync(page.Read);
        ProtectionItem policy = Items(page).Single(item => item.Text == "loader.exe");
        Assert.Null(policy.Remove);
        Assert.Contains("buradan kaldırılamaz", policy.Description, StringComparison.Ordinal);
    });

    [Fact]
    public Task Hosts_satırı_kapatılır_olmazsa_söylenir() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        ProtectionPageModel page = Open(shell);
        await Ui.RunAsync(page.Read);
        ProtectionItem blocked = Items(page).Single(item => item.Text == "www.virustotal.com");

        await Ui.RunAsync(blocked.Remove!);
        Assert.Equal(["hosts kapat: 0.0.0.0 www.virustotal.com"], _computer.Calls);
        Assert.StartsWith("Yönlendirme kapatıldı.", shell.Prompts.Notice?.Text, StringComparison.Ordinal);

        _computer.Succeeds = false;
        await Ui.RunAsync(blocked.Remove!);
        Assert.StartsWith("Kapatılamadı.", shell.Prompts.Notice?.Text, StringComparison.Ordinal);
    });

    [Fact]
    public Task Yönetici_değilse_hosts_satırları_kapatılamaz() => ui.Run(async () =>
    {
        _computer.IsElevated = false;
        _computer.Protection = Checks(Samples.Weakened with { Exclusions = null });
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell, height: 1061);
        ProtectionPageModel page = Open(shell);
        await Ui.SettleAsync();
        window.Visible<ScrollViewer>().First(scroll => scroll.ScrollableHeight > 0).ScrollToEnd();
        await window.SaveAsync("koruma-6-yonetici");
        Assert.All(Items(page), item => Assert.Null(item.Remove));
        ProtectionRow[] locked = [.. page.Problems.Where(row => row.RestartElevated is not null)];
        Assert.Equal(["Adres yönlendirmeleri (hosts dosyası)", "Virüs taramasının atladığı yerler"], locked.Select(row => row.Title));
        await Ui.RunAsync(locked[0].RestartElevated!);
        Assert.Equal(["yönetici: Protection"], _computer.Calls);
    });

    [Fact]
    public Task Uzun_hosts_dosyasının_yalnızca_başı_listelenir() => ui.Run(async () =>
    {
        _computer.Protection = Checks(new ProtectionState
        {
            Hosts =
            [
                .. Enumerable.Range(0, 5000).Select(line => new HostsEntry(line, $"0.0.0.0 reklam{line}.example", "0.0.0.0", [$"reklam{line}.example"])),
                new HostsEntry(5000, "0.0.0.0 update.microsoft.com", "0.0.0.0", ["update.microsoft.com"]),
            ],
        });
        var shell = new ShellViewModel(_computer);
        ProtectionPageModel page = Open(shell);
        await Ui.RunAsync(page.Read);
        ProtectionRow hosts = page.Problems.Single(row => row.Items.Count > 0);
        Assert.Equal(20, hosts.Items.Count);
        Assert.Equal("update.microsoft.com", hosts.Items[0].Text);
        Assert.StartsWith("4.981 satır daha var.", hosts.MoreText, StringComparison.Ordinal);
    });

    [Fact]
    public Task Komut_kopyalanır_ayar_sayfası_açılır() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        ProtectionPageModel page = Open(shell);
        await Ui.RunAsync(page.Read);
        await Ui.RunAsync(page.Problems.Single(row => row.Title.StartsWith("Sürücü imza", StringComparison.Ordinal)).CopyScript!);
        await Ui.RunAsync(page.Problems.Single(row => row.Title.StartsWith("Kullanıcı Hesabı", StringComparison.Ordinal)).OpenSettings!);
        Assert.Equal(["kopyala: bcdedit /set testsigning off", "aç: UserAccountControlSettings.exe"], _computer.Calls);
    });

    [Fact]
    public Task Değişen_bir_şey_yoksa_satırlar_yerinde_kalır() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        ProtectionPageModel page = Open(shell);
        await Ui.RunAsync(page.Read);
        IReadOnlyList<ProtectionRow> before = page.Problems;

        _computer.Protection = Checks(Samples.Weakened with { Hosts = [.. Samples.Weakened.Hosts] });
        await page.ShowAsync();
        Assert.Same(before, page.Problems);

        _computer.Protection = Checks(Samples.Weakened with { AccountControl = true });
        await page.ShowAsync();
        Assert.DoesNotContain(page.Problems, row => row.Title.StartsWith("Kullanıcı Hesabı", StringComparison.Ordinal));
    });

    [Fact]
    public Task Virüs_geçmişi_yalnızca_bakılacak_bir_kayıt_varsa_kendiliğinden_açılır() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell, height: 1061);
        ProtectionPageModel page = Open(shell);
        await Ui.SettleAsync();
        Assert.True(page.Threats.IsExpanded);
        Assert.Equal("4 kayıt, sonuncusu 3 gün önce. 1 tanesine bakman iyi olur.", page.Threats.Summary);
        Assert.Equal(["Windows karantinasında", "İzin verilmiş", "Sonucu bilinmiyor", "Silindi"], page.Threats.Rows.Select(row => row.BadgeText));
        Assert.EndsWith(@"Loader.zip ve 2 dosya daha", page.Threats.Rows[0].Place, StringComparison.Ordinal);
        Assert.Null(page.Threats.Rows[0].ShowInFolder);

        ThreatRow allowed = page.Threats.Rows[1];
        await Ui.RunAsync(allowed.ShowInFolder!);
        Assert.Equal([$"göster: {allowed.Place}"], _computer.Calls);

        _computer.Threats = Caught([Samples.Threats[0]]);
        shell = new ShellViewModel(_computer);
        page = Open(shell);
        await Ui.SettleAsync();
        Assert.False(page.Threats.IsExpanded);
        Assert.Equal("1 kayıt, sonuncusu 3 gün önce.", page.Threats.Summary);
    });

    [Fact]
    public Task Etkin_tehdit_sayfanın_başında_ve_menüde_görünür() => ui.Run(async () =>
    {
        CaughtThreat threat = Samples.Threats[0];
        _computer.Protection = Checks(Sound);
        _computer.Threats = Caught([threat with { Outcome = ThreatOutcome.Unfinished, IsActive = true, Remaining = [threat.Files[0]] }]);
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        await Ui.SettleAsync();
        Assert.Equal("Koruma, 1 önemli sorun", shell.Pages.Single(page => page.Kind == PageKind.Protection).Announcement);

        ProtectionPageModel page = Open(shell);
        await window.SaveAsync("koruma-8-etkin-tehdit");
        Assert.Contains(window.Visible<Banner>(), banner => banner.Tone == Tone.Danger && banner.Text == page.Threats.ActiveNotice);
        Assert.Equal("Hâlâ etkin", Assert.Single(page.Threats.Rows).BadgeText);

        // Windows temizleyince uyarı da menüdeki işaret de kalkar.
        _computer.Threats = Caught([threat]);
        await page.ShowAsync();
        Assert.Null(page.Threats.ActiveNotice);
        Assert.Null(page.Alert);
    });

    [Fact]
    public Task Virüs_geçmişi_boşsa_ya_da_okunamazsa_bunu_söyler() => ui.Run(async () =>
    {
        _computer.Threats = Caught([]);
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        ProtectionPageModel page = Open(shell);
        await Ui.SettleAsync();
        Assert.StartsWith("Microsoft Defender'ın kayıtlarında yakalanmış virüs yok.", page.Threats.Summary, StringComparison.Ordinal);

        _computer.Threats = Caught(null);
        await page.ShowAsync();
        Assert.StartsWith("Okunamadı.", page.Threats.Summary, StringComparison.Ordinal);
        window.Visible<ScrollViewer>().First(scroll => scroll.ScrollableHeight > 0).ScrollToEnd();
        await window.SaveAsync("koruma-9-gecmis-okunamadi");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == page.Threats.Summary);
    });

    [Fact]
    public Task Değişmeyen_virüs_geçmişi_yeniden_kurulmaz_uzunsa_başı_gösterilir() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        ProtectionPageModel page = Open(shell);
        await Ui.SettleAsync();
        IReadOnlyList<ThreatRow> before = page.Threats.Rows;
        page.Threats.IsExpanded = false;
        _computer.Threats = Caught([.. Samples.Threats.Select(threat => threat with { Files = [.. threat.Files] })]);
        await page.ShowAsync();
        Assert.Same(before, page.Threats.Rows);
        Assert.False(page.Threats.IsExpanded);

        _computer.Threats = Caught([.. Enumerable.Repeat(Samples.Threats[0], 53)]);
        await page.ShowAsync();
        Assert.Equal(50, page.Threats.Rows.Count);
        Assert.Equal("3 eski kayıt daha var.", page.Threats.MoreText);
    });

    private static Task<IReadOnlyList<CaughtThreat>?> Caught(IReadOnlyList<CaughtThreat>? threats) => Task.FromResult(threats);

    private static Task<IReadOnlyList<ProtectionCheck>> Checks(ProtectionState state) =>
        Task.FromResult(ProtectionReport.Create(state, DateTime.Now));

    private static IEnumerable<ProtectionItem> Items(ProtectionPageModel page) => page.Problems.SelectMany(row => row.Items);

    private static ProtectionPageModel Open(ShellViewModel shell)
    {
        shell.Open(PageKind.Protection);
        return (ProtectionPageModel)shell.Current;
    }
}
