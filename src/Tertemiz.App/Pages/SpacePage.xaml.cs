using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Tertemiz.App.Pages;

public partial class SpacePage : UserControl
{
    public SpacePage()
    {
        InitializeComponent();
        DataContextChanged += Follow;
    }

    private void Follow(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is SpacePageModel old)
        {
            old.PropertyChanged -= ShowFolderStart;
        }

        if (e.NewValue is SpacePageModel model)
        {
            model.PropertyChanged += ShowFolderStart;
        }
    }

    /// <summary>
    /// Klasöre girince liste baştan başlar. Basılan satır kaybolduğu için klavye odağı da "Üst klasöre çık" düğmesine geçer.
    /// </summary>
    private void ShowFolderStart(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SpacePageModel.Items))
        {
            return;
        }

        Dispatcher.InvokeAsync(
            () =>
            {
                List.ScrollToTop();
                if (IsVisible && Window.GetWindow(this) is { IsActive: true })
                {
                    List.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
                }
            },
            DispatcherPriority.ContextIdle);
    }
}
