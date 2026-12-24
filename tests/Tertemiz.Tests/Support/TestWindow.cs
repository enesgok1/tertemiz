using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Settings;

namespace Tertemiz.Tests.Support;

/// <summary>Ekran okuyucunun gördüğü bir öğe.</summary>
internal sealed record SpokenElement(AutomationControlType Type, string Name, bool TakesFocus, AutomationHeadingLevel Heading);

/// <summary>
/// Gerçek ana pencere, ekranın dışında açılır. <c>TERTEMIZ_GORUNTU</c> ortam değişkeni bir klasör gösteriyorsa
/// görüntüleri oraya kaydeder; arayüz değişince gözle bakmak için.
/// </summary>
internal sealed class TestWindow : IDisposable
{
    private static readonly string? PictureFolder = Environment.GetEnvironmentVariable("TERTEMIZ_GORUNTU");

    private readonly Appearance _appearance = new(Application.Current);

    public TestWindow(ShellViewModel shell, AppTheme theme = AppTheme.Dark, double width = 1100, double height = 740, double textScale = 1)
    {
        _appearance.Apply(theme, textScale);
        Window = new MainWindow(shell, _appearance)
        {
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = -20_000,
            Top = 0,
            Width = width,
            Height = height,
            ShowActivated = false,
            ShowInTaskbar = false,
        };
        Window.Show();
    }

    public MainWindow Window { get; }

    public Task SaveAsync(string name) => SaveAsync(Window, name);

    public static async Task SaveAsync(Window window, string name)
    {
        await Ui.SettleAsync();
        if (PictureFolder is null)
        {
            return;
        }

        // Pencerenin çerçevesi WPF'in çizimi değildir; yalnızca içi alınır.
        var inside = (FrameworkElement)VisualTreeHelper.GetChild(window, 0);
        var picture = new RenderTargetBitmap((int)inside.ActualWidth, (int)inside.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        picture.Render(inside);
        var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } };
        Directory.CreateDirectory(PictureFolder);
        using FileStream file = File.Create(Path.Combine(PictureFolder, name + ".png"));
        encoder.Save(file);
    }

    /// <summary>Görünen öğeler; gizli sayfalar ve kapalı katmanlar sayılmaz.</summary>
    public IEnumerable<T> Visible<T>()
        where T : UIElement => Visible<T>(Window);

    public static IEnumerable<T> Visible<T>(Window window)
        where T : UIElement => Descendants(window).OfType<T>().Where(element => element.IsVisible);

    /// <summary>Ekran okuyucunun gezdiği öğeler, okuma sırasıyla.</summary>
    public IReadOnlyList<SpokenElement> Spoken() => Spoken(Window);

    public static IReadOnlyList<SpokenElement> Spoken(Window window)
    {
        var found = new List<SpokenElement>();
        Read(UIElementAutomationPeer.CreatePeerForElement(window));
        return found;

        void Read(AutomationPeer parent)
        {
            parent.ResetChildrenCache();
            foreach (AutomationPeer child in parent.GetChildren() ?? [])
            {
                if (child.IsControlElement())
                {
                    found.Add(new SpokenElement(
                        child.GetAutomationControlType(), child.GetName(), child.IsKeyboardFocusable(), child.GetHeadingLevel()));
                }

                Read(child);
            }
        }
    }

    public void Dispose()
    {
        Window.Close();
        _appearance.Dispose();
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, index);
            yield return child;
            foreach (DependencyObject descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }
}
