using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Tertemiz.App.Controls;

/// <summary>
/// Pencerenin üstünü kaplayan katman (onay, soru). Açılınca klavye odağını içine alır ve dışarı bırakmaz,
/// kapanınca eski yerine verir. Esc vazgeçme komutunu çalıştırır.
/// </summary>
public sealed class Overlay : ContentControl
{
    public static readonly DependencyProperty IsOpenProperty = DependencyProperty.Register(
        nameof(IsOpen), typeof(bool), typeof(Overlay), new PropertyMetadata(false, (overlay, _) => ((Overlay)overlay).OnIsOpenChanged()));

    public static readonly DependencyProperty StageProperty = DependencyProperty.Register(
        nameof(Stage), typeof(object), typeof(Overlay), new PropertyMetadata(null, (overlay, _) => ((Overlay)overlay).FocusFirst()));

    public static readonly DependencyProperty CancelCommandProperty =
        DependencyProperty.Register(nameof(CancelCommand), typeof(ICommand), typeof(Overlay));

    private IInputElement? _focusBefore;

    public bool IsOpen
    {
        get => (bool)GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    /// <summary>İçerik değişince (ör. onaydan sonuca geçince) odak yeniden ilk düğmeye gider.</summary>
    public object? Stage
    {
        get => GetValue(StageProperty);
        set => SetValue(StageProperty, value);
    }

    public ICommand? CancelCommand
    {
        get => (ICommand?)GetValue(CancelCommandProperty);
        set => SetValue(CancelCommandProperty, value);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (e.Key == Key.Escape && CancelCommand is { } cancel)
        {
            e.Handled = true;
            cancel.Execute(null);
        }

        base.OnPreviewKeyDown(e);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private void OnIsOpenChanged()
    {
        if (IsOpen)
        {
            _focusBefore = Keyboard.FocusedElement;
            FocusFirst();
        }
        else
        {
            _focusBefore?.Focus();
            _focusBefore = null;
        }
    }

    /// <summary>Yeni içerik çizildikten sonra çalışır; önce çalışsa odaklanacak düğme henüz olmazdı.</summary>
    private void FocusFirst() => Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
    {
        if (IsOpen)
        {
            MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }
    });

    private sealed class Peer(Overlay owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Window;

        protected override string GetClassNameCore() => nameof(Overlay);

        protected override bool IsDialogCore() => true;
    }
}
