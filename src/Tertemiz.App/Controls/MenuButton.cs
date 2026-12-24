using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Tertemiz.App.Controls;

/// <summary>Tıklanınca bağlam menüsünü altında açan düğme ("…"). Sağ tık ve menü tuşu aynı menüyü açar.</summary>
public sealed class MenuButton : Button
{
    protected override void OnClick()
    {
        base.OnClick();
        if (ContextMenu is { } menu)
        {
            menu.DataContext = DataContext;
            menu.PlacementTarget = this;
            menu.Placement = PlacementMode.Bottom;
            menu.IsOpen = true;
        }
    }

    protected override void OnContextMenuOpening(ContextMenuEventArgs e)
    {
        base.OnContextMenuOpening(e);
        ContextMenu?.DataContext = DataContext;
    }
}
