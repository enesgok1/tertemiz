using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace Tertemiz.App.Controls;

/// <summary>Değişince ekran okuyucunun kendiliğinden okuduğu yazı: <c>ui:Live.Text="{Binding Message}"</c>.</summary>
public static class Live
{
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.RegisterAttached("Text", typeof(string), typeof(Live), new PropertyMetadata(null, OnTextChanged));

    public static string? GetText(DependencyObject element) => (string?)element?.GetValue(TextProperty);

    public static void SetText(DependencyObject element, string? value) => element?.SetValue(TextProperty, value);

    private static void OnTextChanged(DependencyObject element, DependencyPropertyChangedEventArgs change)
    {
        if (element is not TextBlock block)
        {
            return;
        }

        block.Text = (string?)change.NewValue ?? "";
        AutomationProperties.SetLiveSetting(block, AutomationLiveSetting.Polite);
        if (AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
        {
            UIElementAutomationPeer.CreatePeerForElement(block)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
    }
}
