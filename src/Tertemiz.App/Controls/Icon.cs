using System.Windows;

namespace Tertemiz.App.Controls;

/// <summary>Düğme, menü satırı ve boş ekranların simgesi: <c>ui:Icon.Glyph="{x:Static ui:Glyphs.Bin}"</c>.</summary>
public static class Icon
{
    public static readonly DependencyProperty GlyphProperty =
        DependencyProperty.RegisterAttached("Glyph", typeof(string), typeof(Icon));

    public static string? GetGlyph(DependencyObject element) => (string?)element?.GetValue(GlyphProperty);

    public static void SetGlyph(DependencyObject element, string? value) => element?.SetValue(GlyphProperty, value);
}
