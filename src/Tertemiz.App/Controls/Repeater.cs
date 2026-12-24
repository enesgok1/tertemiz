using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace Tertemiz.App.Controls;

/// <summary>
/// Kartları ve satırları alt alta dizer. <see cref="ItemsControl"/> ekran okuyucuya her öğeyi sınıfının adıyla
/// ("Tertemiz.App.Pages.FindingRow") okutur; bu aradan çekilir, doğrudan öğenin içindekiler okunur.
/// </summary>
public sealed class Repeater : ItemsControl
{
    static Repeater() => FocusableProperty.OverrideMetadata(typeof(Repeater), new FrameworkPropertyMetadata(false));

    /// <summary>Kendi kaydırma çubuğu olan listeyi ("PageList") başa sarar.</summary>
    public void ScrollToTop() => (GetTemplateChild("Scroller") as ScrollViewer)?.ScrollToTop();

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(Repeater owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override bool IsControlElementCore() => false;

        protected override bool IsContentElementCore() => false;
    }
}
