using System.Windows;
using System.Windows.Media;
using Tertemiz.App.Services;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Screens;

/// <summary>Koyu ve açık temada her yazı ve çizgi zemininden yeterince ayrılır (WCAG AA: yazı 4,5, şekil 3).</summary>
[Collection(UiTests.Name)]
public sealed class ThemeTests(Ui ui)
{
    /// <summary>Yazı rengi ve üstünde durduğu zeminler.</summary>
    private static readonly (string Text, string[] Backgrounds)[] Texts =
    [
        ("Ink", ["Canvas", "Surface", "Raised", "AccentSoft", "GoodSoft", "WarnSoft", "DangerSoft"]),
        ("InkMuted", ["Canvas", "Surface", "Raised", "AccentSoft"]),
        ("Accent", ["Canvas", "Surface", "AccentSoft"]),
        ("Good", ["Canvas", "Surface", "GoodSoft"]),
        ("Warn", ["Canvas", "Surface", "WarnSoft"]),
        ("Danger", ["Canvas", "Surface", "DangerSoft"]),
        ("OnAccent", ["Accent"]),
        ("OnDanger", ["Danger"]),
    ];

    /// <summary>Kutu kenarı, çubuk ve odak çerçevesi.</summary>
    private static readonly (string Shape, string[] Backgrounds)[] Shapes =
    [
        ("Edge", ["Canvas", "Surface"]),
        ("Accent", ["Track"]),
        ("Warn", ["Track"]),
        ("Focus", ["Canvas", "Surface", "Raised"]),
    ];

    [Theory]
    [InlineData("Dark")]
    [InlineData("Light")]
    public Task Renkler_zemininden_ayrılır(string theme) => ui.Run(() =>
    {
        ResourceDictionary colors = Load(theme);
        Assert.Empty(TooFaint(colors, Texts, 4.5));
        Assert.Empty(TooFaint(colors, Shapes, 3));
        return Task.CompletedTask;
    });

    [Fact]
    public Task Her_görünüm_aynı_renk_adlarını_tanımlar() => ui.Run(() =>
    {
        string[] dark = Names(Load("Dark"));
        Assert.NotEmpty(dark);
        Assert.Equal(dark, Names(Load("Light")));
        Assert.Equal(dark, Names(Appearance.HighContrastColors()));
        return Task.CompletedTask;
    });

    private static ResourceDictionary Load(string theme) =>
        new() { Source = new Uri($"/Tertemiz;component/Theme/{theme}.xaml", UriKind.Relative) };

    private static string[] Names(ResourceDictionary colors) => [.. colors.Keys.Cast<string>().Order(StringComparer.Ordinal)];

    private static string[] TooFaint(ResourceDictionary colors, (string Front, string[] Backgrounds)[] pairs, double minimum) =>
    [
        .. from pair in pairs
           from background in pair.Backgrounds
           let contrast = Contrast(Luminance(colors, pair.Front), Luminance(colors, background))
           where contrast < minimum
           select $"{background} üstünde {pair.Front}: {contrast:0.00}",
    ];

    private static double Contrast(double one, double other) => (Math.Max(one, other) + 0.05) / (Math.Min(one, other) + 0.05);

    private static double Luminance(ResourceDictionary colors, string name)
    {
        Color color = ((SolidColorBrush)colors[name]).Color;
        return (0.2126 * Linear(color.R)) + (0.7152 * Linear(color.G)) + (0.0722 * Linear(color.B));

        static double Linear(byte channel)
        {
            double value = channel / 255.0;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }
    }
}
