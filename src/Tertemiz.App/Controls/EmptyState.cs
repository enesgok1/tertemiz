using System.Windows;
using System.Windows.Controls;

namespace Tertemiz.App.Controls;

/// <summary>Gösterilecek bir şey yokken ortada duran simge, başlık ve açıklama. İçeriği altındaki düğmelerdir.</summary>
public sealed class EmptyState : ContentControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(EmptyState));

    public static readonly DependencyProperty DescriptionProperty =
        DependencyProperty.Register(nameof(Description), typeof(string), typeof(EmptyState));

    public string? Title
    {
        get => (string?)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string? Description
    {
        get => (string?)GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }
}
