using System.Collections;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Markup;

namespace Tertemiz.App.Controls;

/// <summary>
/// Bir öğeyi değere göre gösterir: <c>Visibility="{Binding Warning, Converter={ui:ShowIf}}"</c>.
/// Değer doluysa (doğru, boş olmayan yazı ya da liste, sıfırdan farklı sayı) görünür.
/// </summary>
[MarkupExtensionReturnType(typeof(IValueConverter))]
public sealed class ShowIfExtension : MarkupExtension, IValueConverter
{
    /// <summary>Verilirse yalnızca değer buna eşitken gösterir (ör. ekranın aşaması).</summary>
    public string? Is { get; set; }

    /// <summary>Koşulu tersine çevirir.</summary>
    public bool Not { get; set; }

    public override object ProvideValue(IServiceProvider serviceProvider) => this;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        bool matches = Is is null ? HasValue(value) : value?.ToString() == Is;
        return matches != Not ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();

    private static bool HasValue(object? value) => value switch
    {
        null => false,
        bool flag => flag,
        string text => text.Length > 0,
        int number => number != 0,
        ICollection items => items.Count > 0,
        _ => true,
    };
}
