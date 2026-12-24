using System.Windows;
using System.Windows.Threading;

namespace Tertemiz.Tests.Support;

/// <summary>
/// Programın genel hata yakalayıcısının yerini tutar: açık olduğu sürece arayüzde yakalanmayan hatalar testi düşürmez,
/// burada birikir.
/// </summary>
internal sealed class Failures : IDisposable
{
    private readonly List<string> _messages = [];

    public Failures() => Application.Current.DispatcherUnhandledException += Collect;

    public IReadOnlyList<string> Messages => _messages;

    public void Dispose() => Application.Current.DispatcherUnhandledException -= Collect;

    private void Collect(object sender, DispatcherUnhandledExceptionEventArgs failure)
    {
        _messages.Add(failure.Exception.Message);
        failure.Handled = true;
    }
}
