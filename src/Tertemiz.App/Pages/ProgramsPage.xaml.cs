using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Tertemiz.App.Pages;

public partial class ProgramsPage : UserControl
{
    public ProgramsPage()
    {
        InitializeComponent();
        DataContextChanged += Follow;
    }

    /// <summary>
    /// Kaldırılmakta olan programın kartı sayfanın başında durur; "Kaldır"a listenin ortasında basan kullanıcı da onu görsün.
    /// </summary>
    private void Follow(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is ProgramsPageModel old)
        {
            old.Removals.CollectionChanged -= ShowNewRemoval;
        }

        if (e.NewValue is ProgramsPageModel model)
        {
            model.Removals.CollectionChanged += ShowNewRemoval;
        }
    }

    private void ShowNewRemoval(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action == NotifyCollectionChangedAction.Add)
        {
            // Listenin başı ancak görününce ölçülür ve liste, orada büyüyen kart kadar geri kayar. İkincisi yerine oturtur.
            List.ScrollToTop();
            Dispatcher.InvokeAsync(List.ScrollToTop, DispatcherPriority.ContextIdle);
        }
    }
}
