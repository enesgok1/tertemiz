using System.Windows;
using System.Windows.Controls;

namespace Tertemiz.App.Controls;

/// <summary>Satırdaki kısa etiket, ör. "Şüpheli". Yazı yoksa hiç yer kaplamaz.</summary>
public sealed class Badge : Control
{
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(Badge));

    public static readonly DependencyProperty ToneProperty =
        DependencyProperty.Register(nameof(Tone), typeof(Tone), typeof(Badge));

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
