using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using Tertemiz.Core.Settings;

namespace Tertemiz.App.Services;

/// <summary>
/// Koyu ya da açık tema, Windows'un yüksek karşıtlık kipi ve yazı büyüklüğü. Kullanıcı bunları Windows'ta
/// değiştirince uygulama kapanıp açılmadan uyar.
/// </summary>
public sealed class Appearance : IDisposable
{
    private readonly ResourceDictionary _resources;
    private AppTheme _theme;

    public Appearance(Application application)
    {
        ArgumentNullException.ThrowIfNull(application);
        _resources = application.Resources;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    /// <summary>Tema ya da yazı büyüklüğü değişti.</summary>
    public event EventHandler? Changed;

    public bool IsDark { get; private set; }

    /// <summary>Windows'taki "metin boyutu" ayarı: 1 ile 2,25 arası.</summary>
    public double TextScale { get; private set; } = 1;

    public void Apply(AppTheme theme)
    {
        _theme = theme;
        Refresh(ReadTextScale());
    }

    /// <summary>Testler büyük yazıyı Windows ayarına dokunmadan dener.</summary>
    internal void Apply(AppTheme theme, double textScale)
    {
        _theme = theme;
        Refresh(textScale);
    }

    /// <summary>Pencerenin Windows'un çizdiği başlığını ve yazılarının çizimini görünüme uydurur.</summary>
    public void ApplyTo(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        TitleBar.Apply(window, IsDark, (window.TryFindResource("Canvas") as SolidColorBrush)?.Color);

        // Ekrana tam oturan harfler yalnızca büyütme yokken nettir; büyütülünce bozuk durur.
        bool isUnscaled = TextScale == 1 && VisualTreeHelper.GetDpi(window).DpiScaleX == 1;
        TextOptions.SetTextFormattingMode(window, isUnscaled ? TextFormattingMode.Display : TextFormattingMode.Ideal);
    }

    public void Dispose() => SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;

    /// <summary>Windows'un yüksek karşıtlık renklerini uygulamanın renk adlarına dağıtır.</summary>
    internal static ResourceDictionary HighContrastColors()
    {
        SolidColorBrush window = SystemColors.WindowBrush;
        SolidColorBrush text = SystemColors.WindowTextBrush;
        SolidColorBrush accent = SystemColors.HighlightBrush;
        return new ResourceDictionary
        {
            ["Canvas"] = window,
            ["Surface"] = window,
            ["Raised"] = window,
            ["Line"] = text,
            ["Edge"] = text,
            ["Track"] = window,
            ["Shade"] = window,
            ["Ink"] = text,
            ["InkMuted"] = text,
            ["Accent"] = accent,
            ["OnAccent"] = SystemColors.HighlightTextBrush,
            ["AccentSoft"] = window,
            ["Focus"] = accent,
            ["Good"] = text,
            ["GoodSoft"] = window,
            ["Warn"] = text,
            ["WarnSoft"] = window,
            ["Danger"] = text,
            ["OnDanger"] = window,
            ["DangerSoft"] = window,
        };
    }

    private void Refresh(double textScale)
    {
        bool highContrast = SystemParameters.HighContrast;
        IsDark = highContrast ? IsDarkColor(SystemColors.WindowColor) : _theme switch
        {
            AppTheme.Dark => true,
            AppTheme.Light => false,
            _ => WindowsPrefersDark(),
        };
        TextScale = textScale;
        _resources["TextZoom"] = new ScaleTransform(textScale, textScale);

        // Renkler App.xaml'de ilk sırada durur.
        _resources.MergedDictionaries[0] = highContrast
            ? HighContrastColors()
            : new ResourceDictionary { Source = new Uri($"/Tertemiz;component/Theme/{(IsDark ? "Dark" : "Light")}.xaml", UriKind.Relative) };
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static bool IsDarkColor(Color color) => (0.299 * color.R) + (0.587 * color.G) + (0.114 * color.B) < 128;

    private static bool WindowsPrefersDark() => Registry.GetValue(
        @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;

    private static double ReadTextScale() => Registry.GetValue(
        @"HKEY_CURRENT_USER\Software\Microsoft\Accessibility", "TextScaleFactor", 100) is int percent
        ? Math.Clamp(percent, 100, 225) / 100.0
        : 1;

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs change)
    {
        if (change.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color
            or UserPreferenceCategory.Accessibility or UserPreferenceCategory.Window or UserPreferenceCategory.VisualStyle)
        {
            Apply(_theme);
        }
    }
}
