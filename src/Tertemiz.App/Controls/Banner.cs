using System.Windows;
using System.Windows.Controls;

namespace Tertemiz.App.Controls;

/// <summary>Simgeli uyarı ya da bilgi kutusu. İçeriği yazının altında duran düğmelerdir. Yazı yoksa hiç yer kaplamaz.</summary>
public sealed class Banner : ContentControl
{
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(Banner));

    public static readonly DependencyProperty ToneProperty =
        DependencyProperty.Register(nameof(Tone), typeof(Tone), typeof(Banner));

    public string? Text
    {
        get => (string?)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public Tone Tone
    {
        get => (Tone)GetValue(ToneProperty);
        set => SetValue(ToneProperty, value);
    }
}
