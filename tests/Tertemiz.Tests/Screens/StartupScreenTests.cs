using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Tertemiz.App.Pages;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Settings;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Screens;

[Collection(UiTests.Name)]
public sealed class StartupScreenTests(Ui ui)
{
    private readonly FakeComputer _computer = new() { Startup = Samples.Startup, Programs = Samples.Programs };

    [Theory]
    [InlineData("koyu", AppTheme.Dark, 1100, 740, 1.0)]
    [InlineData("acik", AppTheme.Light, 1100, 1500, 1.0)]
    [InlineData("dar", AppTheme.Dark, 520, 1300, 1.0)]
    [InlineData("buyuk-yazi", AppTheme.Light, 1100, 1900, 1.75)]
    public Task Sayfa_her_görünümde_açılır(string name, AppTheme theme, double width, double height, double textScale) => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell, theme, width, height, textScale);
        StartupPageModel page = Open(shell);
        await window.SettleAsync();
        page.Sections[^1].IsExpanded = page.Sections[^2].IsExpanded = true;
        await window.SaveAsync($"acilis-1-{name}");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "3 program açılışta başlıyor, 1 tanesini kapatabilirsin.");
    });

    [Fact]
    public Task Liste_okunurken_bunu_söyler() => ui.Run(async () =>
    {
        _computer.Gate = new TaskCompletionSource().Task;
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        Open(shell);
        await window.SaveAsync("acilis-2-okunuyor");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Açılış listesi okunuyor…");
    });

    [Fact]
    public Task Liste_okunamazsa_bunu_söyler_ve_yeniden_denenir() => ui.Run(async () =>
    {
        _computer.Gate = Task.FromException(new IOException("deneme"));
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        List<Exception> failures = [];
        Application.Current.DispatcherUnhandledException += Collect;
        try
        {
            StartupPageModel page = Open(shell);
            await window.SaveAsync("acilis-3-okunamadi");
            Assert.Equal("deneme", Assert.Single(failures).Message);
            Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Açılış listesi okunamadı");

            _computer.Gate = null;
            await Ui.RunAsync(page.Read);
            Assert.Equal(StartupStage.Ready, page.Stage);
        }
        finally
        {
            Application.Current.DispatcherUnhandledException -= Collect;
        }

        void Collect(object sender, DispatcherUnhandledExceptionEventArgs failure)
        {
            failures.Add(failure.Exception);
            failure.Handled = true;
        }
    });

    [Fact]
    public Task Hiç_program_yoksa_bunu_söyler() => ui.Run(async () =>
    {
        _computer.Startup = [];
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        Open(shell);
        await window.SaveAsync("acilis-4-bos");
        Assert.Contains(window.Visible<TextBlock>(), text => text.Text == "Açılışta başlayan program yok");
    });

    [Fact]
    public Task Kapatılan_program_yerinde_kalır_ve_sayı_güncellenir() => ui.Run(async () =>
    {
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        StartupPageModel page = Open(shell);
        await window.SettleAsync();
        StartupRow discord = page.Sections[0].Rows.Single();
        Assert.Equal("Şu an 264 MB bellek kullanıyor.", discord.MemoryText);

        ToggleButton button = window.Visible<ToggleButton>().First(toggle => toggle.DataContext == discord);
        Click(button);
        await window.SettleAsync();
        Assert.Equal(["açılış: Discord kapalı"], _computer.Calls);
        Assert.False(discord.IsOn);
        Assert.False(button.IsChecked);
        Assert.Contains(discord, page.Sections[0].Rows);
        Assert.Equal("2 program açılışta başlıyor.", page.Summary);

        Click(button);
        await window.SettleAsync();
        Assert.Equal("açılış: Discord açık", _computer.Calls[^1]);
        Assert.True(button.IsChecked);
    });

    [Fact]
    public Task Değiştirilemezse_düğme_eski_haline_döner_ve_bunu_söyler() => ui.Run(async () =>
    {
        _computer.Succeeds = false;
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        StartupPageModel page = Open(shell);
        await window.SettleAsync();
        StartupRow discord = page.Sections[0].Rows.Single();
        ToggleButton button = window.Visible<ToggleButton>().First(toggle => toggle.DataContext == discord);
        Click(button);
        await window.SettleAsync();
        Assert.True(discord.IsOn);
        Assert.True(button.IsChecked);
        Assert.Equal("Değiştirilemedi: Discord. Yenileyip tekrar dene.", shell.Prompts.Notice?.Text);
    });

    [Fact]
    public Task Yönetici_isteyenler_yönetici_olmadan_değiştirilemez() => ui.Run(async () =>
    {
        _computer.IsElevated = false;
        var shell = new ShellViewModel(_computer);
        using var window = new TestWindow(shell);
        StartupPageModel page = Open(shell);
        await window.SettleAsync();
        page.Sections[2].IsExpanded = true;
        await window.SaveAsync("acilis-5-yonetici");
        StartupRow security = page.Sections[2].Rows.Single();
        Assert.False(window.Visible<ToggleButton>().First(toggle => toggle.DataContext == security).IsEnabled);
        Assert.StartsWith("1 program bütün kullanıcılar için kurulmuş.", page.AdminNotice, StringComparison.Ordinal);
        await Ui.RunAsync(page.RestartElevated);
        Assert.Equal(["yönetici: Startup"], _computer.Calls);
    });

    [Fact]
    public Task Çok_işlemci_kullanan_program_belleği_az_olsa_da_listelenir() => ui.Run(async () =>
    {
        _computer.Programs =
        [
            .. Enumerable.Range(0, 12).Select(index => Samples.Programs[0] with { Name = $"Program {index}", Cpu = index == 11 ? 0.4 : 0 }),
        ];
        var shell = new ShellViewModel(_computer);
        StartupPageModel page = Open(shell);
        await Ui.RunAsync(page.Read);
        Assert.Equal(9, page.Programs.Count);
        Assert.Equal("614 MB · işlemci %40", page.Programs[^1].Text);
        await Ui.RunAsync(page.OpenTaskManager);
        Assert.Equal(["aç: taskmgr.exe"], _computer.Calls);
    });

    private static StartupPageModel Open(ShellViewModel shell)
    {
        shell.Open(PageKind.Startup);
        return (StartupPageModel)shell.Current;
    }

    /// <summary>Düğmeyi ekran okuyucunun çevirdiği yoldan çevirir; fareyle tıklamak da aynı değeri değiştirir.</summary>
    private static void Click(ToggleButton button) => ((IToggleProvider)new ToggleButtonAutomationPeer(button)).Toggle();
}
