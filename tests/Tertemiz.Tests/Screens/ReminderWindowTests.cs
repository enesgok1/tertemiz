using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Settings;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Screens;

[Collection(UiTests.Name)]
public sealed class ReminderWindowTests(Ui ui)
{
    private const string Title = "Hile kalıntısı bulundu";
    private const string Text = "2 öğe hileye ait görünüyor. Ayrıca 3,6 GB gereksiz dosya birikti. Sen onaylamadan bir şey silinmez.";

    /// <summary>Gerçek ekranın dışında: test çalışırken bilgisayarı kullanan kişi bir şey görmez.</summary>
    private static readonly Rect WorkArea = new(-20_000, 0, 1920, 1040);

    private readonly List<ReminderWindow> _windows = [];
    private Attention _attention = Attention.Available;

    [Theory]
    [InlineData("hatirlatma-koyu", AppTheme.Dark, 1)]
    [InlineData("hatirlatma-acik", AppTheme.Light, 1)]
    [InlineData("hatirlatma-buyuk-yazi", AppTheme.Light, 2.25)]
    public Task Köşede_durur_yazısı_sığar(string picture, AppTheme theme, double textScale) => RunAsync(theme, textScale, async notifier =>
    {
        _ = notifier.ShowAsync(Title, Text, CancellationToken.None);
        await TestWindow.SaveAsync(Window, picture);

        Assert.Equal(WorkArea.Right, Window.Left + Window.ActualWidth + ReminderWindow.Gap, 1.0);
        Assert.Equal(WorkArea.Bottom, Window.Top + Window.ActualHeight + ReminderWindow.Gap, 1.0);
        var content = (FrameworkElement)Window.Content;
        Assert.Equal(new Thickness(20, 12, 20, 20), content.Margin);
        Assert.True(content.ActualWidth * textScale <= Window.ActualWidth, $"{content.ActualWidth} × {textScale} > {Window.ActualWidth}");
        Assert.True(content.ActualHeight * textScale <= Window.ActualHeight, $"{content.ActualHeight} × {textScale} > {Window.ActualHeight}");
    });

    [Fact]
    public Task Kullanıcının_yazdığı_yeri_elinden_almaz() => RunAsync(async notifier =>
    {
        _ = notifier.ShowAsync(Title, Text, CancellationToken.None);
        await Ui.SettleAsync();

        Assert.True(Window.Topmost);
        Assert.False(Window.ShowActivated);
        Assert.False(Window.IsActive);
    });

    [Fact]
    public Task Ekran_okuyucuyla_kullanılır() => RunAsync(async notifier =>
    {
        _ = notifier.ShowAsync(Title, Text, CancellationToken.None);
        await Ui.SettleAsync();

        // Düğmelerin içindeki yazı ayrı öğe olarak da listelenir, burada sayılmaz.
        Assert.Equal(
            [
                new SpokenElement(AutomationControlType.Text, Title, false, AutomationHeadingLevel.Level1),
                new SpokenElement(AutomationControlType.Text, Text, false, AutomationHeadingLevel.None),
                new SpokenElement(AutomationControlType.Button, "Kapat", true, AutomationHeadingLevel.None),
                new SpokenElement(AutomationControlType.Button, "Göster", true, AutomationHeadingLevel.None),
            ],
            TestWindow.Spoken(Window).Where(element => element.TakesFocus || element.Name is Title or Text));
    });

    [Theory]
    [InlineData("Göster", true)]
    [InlineData("Kapat", false)]
    [InlineData(null, false)]
    public Task Cevap_verilince_pencere_kapanır(string? button, bool expected) => RunAsync(async notifier =>
    {
        Task<bool?> answer = notifier.ShowAsync(Title, Text, CancellationToken.None);
        await Ui.SettleAsync();
        Assert.False(answer.IsCompleted);

        // Düğme yoksa pencerenin kendi çarpısı.
        if (button is null)
        {
            Window.Close();
        }
        else
        {
            ButtonBase pressed = TestWindow.Visible<ButtonBase>(Window).Single(item => item.Content is string text && text == button);
            pressed.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, pressed));
        }

        Assert.Equal(expected, await answer);
        Assert.False(Window.IsVisible);
    });

    [Fact]
    public Task Oyun_başlayınca_çekilir() => RunAsync(async notifier =>
    {
        Task<bool?> answer = notifier.ShowAsync(Title, Text, CancellationToken.None);
        await Task.Delay(100);
        Assert.False(answer.IsCompleted);

        _attention = Attention.Busy;

        Assert.Null(await answer);
        Assert.False(Window.IsVisible);
    });

    [Fact]
    public Task Cevap_gelmezse_ekranda_kalmaz() => RunAsync(async notifier =>
    {
        Assert.False(await notifier.ShowAsync(Title, Text, CancellationToken.None));
        Assert.False(Window.IsVisible);
    }, longestWait: TimeSpan.FromMilliseconds(60));

    [Fact]
    public Task Program_açılınca_kapanır() => RunAsync(async notifier =>
    {
        using var stop = new CancellationTokenSource();
        Task<bool?> answer = notifier.ShowAsync(Title, Text, stop.Token);
        await Ui.SettleAsync();

        await stop.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => answer);
        Assert.False(Window.IsVisible);
    });

    private ReminderWindow Window => Assert.Single(_windows);

    private Task RunAsync(Func<CornerNotifier, Task> test, TimeSpan? longestWait = null) =>
        RunAsync(AppTheme.Dark, 1, test, longestWait);

    private Task RunAsync(AppTheme theme, double textScale, Func<CornerNotifier, Task> test, TimeSpan? longestWait = null) => ui.Run(async () =>
    {
        using var appearance = new Appearance(Application.Current);
        appearance.Apply(theme, textScale);
        var notifier = new CornerNotifier(CreateWindow, () => _attention)
        {
            CheckInterval = TimeSpan.FromMilliseconds(20),
            LongestWait = longestWait ?? TimeSpan.FromSeconds(20),
        };
        try
        {
            await test(notifier);
        }
        finally
        {
            _windows.ForEach(window => window.Close());
        }

        ReminderWindow CreateWindow(string title, string text)
        {
            _windows.Add(new ReminderWindow(title, text, appearance, WorkArea) { ShowInTaskbar = false });
            return _windows[^1];
        }
    });
}
