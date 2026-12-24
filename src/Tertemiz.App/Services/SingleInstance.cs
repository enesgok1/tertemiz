using System.Runtime.InteropServices;

namespace Tertemiz.App.Services;

/// <summary>
/// Tertemiz'in aynı anda tek kopyası çalışır: iki kopya aynı dosyaları temizlemeye kalkmasın.
/// Kullanıcı ikincisini açınca ilkine haber verilir ve ikincisi kapanır.
/// </summary>
public sealed partial class SingleInstance : IDisposable
{
    private const int ASFW_ANY = -1;

    private readonly EventWaitHandle _signal;
    private RegisteredWaitHandle? _registration;

    private SingleInstance(EventWaitHandle signal) => _signal = signal;

    /// <summary>Sıra bizdeyse nesne, başka bir kopya zaten açıksa null döner.</summary>
    /// <param name="name">Kopyaların birbirini tanıdığı ad.</param>
    /// <param name="notifyFirst">Açık olan kopyaya haber verilsin mi? Hatırlatma, açık pencereyi kullanıcının önüne getirmez.</param>
    public static SingleInstance? TryStart(string name, bool notifyFirst)
    {
        EventWaitHandle signal;
        try
        {
            signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\" + name, out bool isFirst);
            if (isFirst)
            {
                return new SingleInstance(signal);
            }
        }
        catch (UnauthorizedAccessException)
        {
            // Açık olan kopya yönetici, biz değiliz: ona haber veremeyiz ama ikinci kopya olarak da açılmayız.
            return null;
        }

        if (notifyFirst)
        {
            // Kullanıcının tıkladığı kopya biziz; açık olanın pencereyi öne getirebilmesi için hakkımızı ona veririz.
            _ = AllowSetForegroundWindow(ASFW_ANY);
            signal.Set();
        }

        signal.Dispose();
        return null;
    }

    /// <summary>
    /// Kullanıcı programı yeniden açmaya çalışınca arka plan iş parçacığında haber verir. Bir kez çağrılır;
    /// çağrılmadan önce gelen istek de kaybolmaz.
    /// </summary>
    public void Listen(Action onSecondOpened) => _registration = ThreadPool.RegisterWaitForSingleObject(
        _signal, (_, _) => onSecondOpened(), state: null, Timeout.Infinite, executeOnlyOnce: false);

    public void Dispose()
    {
        _registration?.Unregister(null);
        _signal.Dispose();
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(int process);
}
