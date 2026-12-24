using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using Tertemiz.App.Services;

namespace Tertemiz.App.Shell;

/// <summary>Hatırlatmanın ekranın köşesinde duran küçük penceresi. Üstte durur ama kullanıcının yazdığı yeri elinden almaz.</summary>
public partial class ReminderWindow : Window
{
    /// <summary>Ekranın kenarıyla arasındaki boşluk.</summary>
    internal const double Gap = 16;

    private readonly TaskCompletionSource<bool> _answer = new();
    private readonly Appearance _appearance;

    /// <param name="workArea">Ekranın görev çubuğu dışında kalan yeri.</param>
    public ReminderWindow(string title, string text, Appearance appearance, Rect workArea)
    {
        ArgumentNullException.ThrowIfNull(appearance);
        InitializeComponent();
        _appearance = appearance;
        (Headline.Text, Detail.Text) = (title, text);
        (MaxWidth, MaxHeight) = (workArea.Width, workArea.Height);
        SizeChanged += (_, _) => (Left, Top) = (workArea.Right - ActualWidth - Gap, workArea.Bottom - ActualHeight - Gap);
        Closed += (_, _) => _answer.TrySetResult(false);
    }

    /// <summary>Kullanıcı bulunanları görmek isterse doğru, pencereyi kapatırsa yanlış.</summary>
    public Task<bool> Answer => _answer.Task;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _appearance.ApplyTo(this);
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);

        // Pencere odağı almadığı için ekran okuyucu onu kendiliğinden okumaz.
        UIElementAutomationPeer.CreatePeerForElement(Headline)?.RaiseNotificationEvent(
            AutomationNotificationKind.Other, AutomationNotificationProcessing.ImportantMostRecent, $"{Headline.Text}. {Detail.Text}", nameof(ReminderWindow));
    }

    private void OnShow(object sender, RoutedEventArgs e) => _answer.TrySetResult(true);

    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
