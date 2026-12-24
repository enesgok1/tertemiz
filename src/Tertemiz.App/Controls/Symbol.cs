using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace Tertemiz.App.Controls;

/// <summary>Yazının yanındaki simge. Anlamını yazı taşıdığı için ekran okuyucuya hiç görünmez.</summary>
public sealed class Symbol : TextBlock
{
    protected override AutomationPeer? OnCreateAutomationPeer() => null;
}
