using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using Tertemiz.App.Services;

namespace Tertemiz.App.Shell;

public partial class MainWindow : Window
{
    private const double DefaultWidth = 1100;
    private const double DefaultHeight = 740;
    private const double SmallestWidth = 520;
    private const double SmallestHeight = 480;

    /// <summary>Bundan dar pencerede menü yalnızca simgelerle gösterilir.</summary>
    private const double CompactWidth = 780;
    private const double WideMenu = 232;
    private const double CompactMenu = 58;

    private readonly ShellViewModel _shell;
    private readonly Appearance _appearance;
    private bool _closeWhenStopped;

    public MainWindow(ShellViewModel shell, Appearance appearance)
    {
        ArgumentNullException.ThrowIfNull(shell);
        ArgumentNullException.ThrowIfNull(appearance);
        InitializeComponent();
        DataContext = _shell = shell;
        _appearance = appearance;

        FitToScreen();
        Width = Math.Min(DefaultWidth * appearance.TextScale, SystemParameters.WorkArea.Width);
        Height = Math.Min(DefaultHeight * appearance.TextScale, SystemParameters.WorkArea.Height);
        SizeChanged += (_, _) => FitMenu();
        appearance.Changed += OnAppearanceChanged;
        shell.Flow.PropertyChanged += OnFlowChanged;
    }

    /// <summary>Simge durumundaysa açar, başka pencerelerin arkasındaysa öne getirir.</summary>
    public void BringToFront()
    {
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ApplyAppearance();
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        _shell.Refresh();
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        ApplyAppearance();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (e is not null && _shell.Flow.Stage == CleanupStage.Running)
        {
            // Silinmekte olan öğe yarıda kalmasın: önce durur, durunca pencere kendiliğinden kapanır.
            e.Cancel = true;
            _closeWhenStopped = true;
            _shell.Flow.Stop.Execute(null);
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _appearance.Changed -= OnAppearanceChanged;
        base.OnClosed(e);
    }

    private void OnFlowChanged(object? sender, PropertyChangedEventArgs change)
    {
        if (_closeWhenStopped && change.PropertyName == nameof(CleanupFlow.Stage) && _shell.Flow.Stage != CleanupStage.Running)
        {
            Dispatcher.BeginInvoke(Close);
        }
    }

    private void OnAppearanceChanged(object? sender, EventArgs e) => ApplyAppearance();

    private void ApplyAppearance()
    {
        FitToScreen();
        FitMenu();
        TitleBar.Apply(this, _appearance.IsDark, (TryFindResource("Canvas") as SolidColorBrush)?.Color);

        // Ekrana tam oturan harfler yalnızca büyütme yokken nettir; büyütülünce bozuk durur.
        bool isUnscaled = _appearance.TextScale == 1 && VisualTreeHelper.GetDpi(this).DpiScaleX == 1;
        TextOptions.SetTextFormattingMode(this, isUnscaled ? TextFormattingMode.Display : TextFormattingMode.Ideal);
    }

    /// <summary>En küçük boyut yazıyla birlikte büyür ama ekrandan taşmaz.</summary>
    private void FitToScreen()
    {
        MinWidth = Math.Min(SmallestWidth * _appearance.TextScale, SystemParameters.WorkArea.Width);
        MinHeight = Math.Min(SmallestHeight * _appearance.TextScale, SystemParameters.WorkArea.Height);
    }

    private void FitMenu()
    {
        bool isCompact = ActualWidth / _appearance.TextScale < CompactWidth;
        Side.Width = isCompact ? CompactMenu : WideMenu;
        Brand.Visibility = isCompact ? Visibility.Collapsed : Visibility.Visible;
        Menu.Tag = isCompact ? "Compact" : null;
    }
}
