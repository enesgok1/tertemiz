using System.Runtime.InteropServices;

namespace Tertemiz.App.Services;

/// <summary>
/// Tertemiz'in aynı anda tek kopyası çalışır: iki kopya aynı dosyaları temizlemeye kalkmasın.
/// İkincisi açılınca ilkine haber verir ve kapanır.
/// </summary>
public sealed partial class SingleInstance : IDisposable
{
    private const int ASFW_ANY = -1;

    private readonly EventWaitHandle _signal;
    private readonly RegisteredWaitHandle _registration;

    private SingleInstance(EventWaitHandle signal, Action onSecondOpened)
    {
        _signal = signal;
        _registration = ThreadPool.RegisterWaitForSingleObject(
            signal, (_, _) => onSecondOpened(), state: null, Timeout.Infinite, executeOnlyOnce: false);
    }

    /// <summary>Sıra bizdeyse nesne, başka bir kopya zaten açıksa null döner.</summary>
    /// <param name="name">Kopyaların birbirini tanıdığı ad.</param>
    /// <param name="onSecondOpened">Kullanıcı programı yeniden açmaya çalışınca, arka plan iş parçacığında çağrılır.</param>
    public static SingleInstance? TryStart(string name, Action onSecondOpened)
    {
        EventWaitHandle signal;
        try
        {
            signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\" + name, out bool isFirst);
            if (isFirst)
            {
                return new SingleInstance(signal, onSecondOpened);
            }
        }
        catch (UnauthorizedAccessException)
        {
            // Açık olan kopya yönetici, biz değiliz: ona haber veremeyiz ama ikinci kopya olarak da açılmayız.
            return null;
        }

        // Kullanıcının tıkladığı kopya biziz; açık olanın pencereyi öne getirebilmesi için hakkımızı ona veririz.
        _ = AllowSetForegroundWindow(ASFW_ANY);
        signal.Set();
        signal.Dispose();
        return null;
    }

    public void Dispose()
    {
        _registration.Unregister(null);
        _signal.Dispose();
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(int process);
}
