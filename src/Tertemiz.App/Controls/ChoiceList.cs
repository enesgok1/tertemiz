using System.Windows.Controls;

namespace Tertemiz.App.Controls;

/// <summary>Her zaman bir öğesi seçili olan liste: soldaki menü ve yan yana duran seçenekler.</summary>
public sealed class ChoiceList : ListBox
{
    protected override void OnSelectionChanged(SelectionChangedEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnSelectionChanged(e);

        // Seçili olana Ctrl ile tıklamak ya da Ctrl+Boşluk seçimi kaldırır; hemen geri konur.
        if (e is { AddedItems.Count: 0, RemovedItems: [{ } previous, ..] }
            && ItemContainerGenerator.ContainerFromItem(previous) is ListBoxItem item)
        {
            item.IsSelected = true;
        }
    }
}
