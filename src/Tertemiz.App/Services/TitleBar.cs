using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Tertemiz.App.Services;

/// <summary>Windows'un çizdiği pencere başlığını uygulamanın temasına uydurur.</summary>
internal static partial class TitleBar
{
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_CAPTION_COLOR = 35;
    private const uint DWMWA_COLOR_DEFAULT = 0xFFFF_FFFF;

    /// <summary>Windows 10 başlık rengini desteklemez, yalnızca koyu kipi uygular; bu hata sayılmaz.</summary>
    /// <param name="color">Başlığın rengi; null ise Windows'un kendi rengi.</param>
    public static void Apply(Window window, bool isDark, Color? color)
    {
        nint handle = new WindowInteropHelper(window).Handle;
        uint dark = isDark ? 1u : 0;
        _ = DwmSetWindowAttribute(handle, DWMWA_USE_IMMERSIVE_DARK_MODE, in dark, sizeof(uint));

        uint caption = color is { } value ? (uint)(value.R | (value.G << 8) | (value.B << 16)) : DWMWA_COLOR_DEFAULT;
        _ = DwmSetWindowAttribute(handle, DWMWA_CAPTION_COLOR, in caption, sizeof(uint));
    }

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(nint window, int attribute, in uint value, int size);
}
