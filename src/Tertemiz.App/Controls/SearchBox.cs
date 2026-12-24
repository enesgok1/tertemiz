using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Tertemiz.App.Controls;

/// <summary>Liste içinde arama kutusu: boşken ne aranacağını yazar, doluyken temizleme düğmesi çıkar. Esc de temizler.</summary>
public sealed class SearchBox : TextBox
{
    public static readonly DependencyProperty HintProperty =
        DependencyProperty.Register(nameof(Hint), typeof(string), typeof(SearchBox), new PropertyMetadata(""));

    /// <summary>Boş kutuda soluk yazan metin; ekran okuyucu kutuyu bu adla okur.</summary>
    public string Hint
    {
        get => (string)GetValue(HintProperty);
        set => SetValue(HintProperty, value);
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (GetTemplateChild("ClearButton") is Button clear)
        {
            clear.Click += (_, _) => ClearAndStay();
        }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (e.Key == Key.Escape && Text.Length > 0)
        {
            ClearAndStay();
            e.Handled = true;
            return;
        }

        base.OnPreviewKeyDown(e);
    }

    private void ClearAndStay()
    {
        Clear();
        Focus();
    }
}
