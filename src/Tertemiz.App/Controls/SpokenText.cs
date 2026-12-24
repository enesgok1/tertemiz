using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace Tertemiz.App.Controls;

/// <summary>Denetim şablonunun içindeki yazı. WPF şablondaki <see cref="TextBlock"/>'u ekran okuyucudan gizler, bu gizlenmez.</summary>
public sealed class SpokenText : TextBlock
{
    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(SpokenText owner) : TextBlockAutomationPeer(owner)
    {
        protected override bool IsControlElementCore() => Owner.IsVisible;
    }
}
