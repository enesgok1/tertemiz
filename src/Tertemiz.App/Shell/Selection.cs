using System.Windows.Input;
using Tertemiz.App.Mvvm;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Shell;

/// <summary>İşaretlenip silinebilen bir liste satırı.</summary>
/// <param name="isSelectable">Yanlışsa satır yalnızca bilgi verir.</param>
/// <param name="isSelected">Satır işaretli mi gelsin?</param>
/// <param name="onChanged">İşaret değişince çağrılır.</param>
public abstract class SelectableRow(bool isSelectable, bool isSelected, Action onChanged) : Observable
{
    public bool IsSelectable
    {
        get;
        protected set => Set(ref field, value);
    } = isSelectable;

    public bool IsSelected
    {
        get;
        set
        {
            if (IsSelectable && Set(ref field, value))
            {
                onChanged();
            }
        }
    } = isSelectable && isSelected;

    /// <summary>Son denemede neden silinemediği.</summary>
    public string? Problem
    {
        get;
        set => Set(ref field, value);
    }

    /// <summary>"Hepsini seç" kutusunun hali: hepsi seçiliyse doğru, hiçbiri değilse yanlış, bir kısmıysa null.</summary>
    public static bool? StateOf(IReadOnlyCollection<SelectableRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        int selected = rows.Count(row => row.IsSelected);
        return selected == 0 ? false : selected == rows.Count(row => row.IsSelectable) ? true : null;
    }
}

/// <summary>Sayfanın altındaki şerit: kaç öğe seçili, ne kadar yer tutuyorlar ve "sil" düğmesi.</summary>
public sealed class Selection(Func<Task> delete) : Observable
{
    /// <summary>Seçim yoksa şerit gizlenir.</summary>
    public bool IsVisible
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>"12 öğe seçili · 18,4 GB" gibi.</summary>
    public string Text
    {
        get;
        private set => Set(ref field, value);
    } = "";

    public ICommand Delete { get; } = new AsyncCommand(delete);

    public void Update(int count, long bytes)
    {
        IsVisible = count > 0;
        Text = $"{Format.Number(count)} öğe seçili" + (bytes == 0 ? "" : $" · {Format.Size(bytes)}");
    }
}
