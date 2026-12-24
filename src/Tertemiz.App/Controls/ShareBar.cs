using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace Tertemiz.App.Controls;

/// <summary>Listedeki öğelerin boyunu göz ucuyla karşılaştırmak için ince çubuk. Sayısı yanında yazdığı için ekran okuyucuya görünmez.</summary>
public sealed class ShareBar : ProgressBar
{
    protected override AutomationPeer? OnCreateAutomationPeer() => null;
}
