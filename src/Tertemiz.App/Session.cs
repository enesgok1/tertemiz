using System.Diagnostics;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;

namespace Tertemiz.App;

/// <summary>
/// Programın bir açılışı: ya pencere açılır ya da hatırlatma için sessizce bakılır. Hatırlatma sürerken kullanıcı
/// programı açarsa ya da bulunanları görmek isterse pencereye geçilir.
/// </summary>
internal sealed class Session(IComputer computer, INotifier notifier, Func<ShellViewModel, MainWindow> createWindow, Action exit)
{
    private readonly Reminder _reminder = new(computer, notifier);
    private CancellationTokenSource? _stopReminder;
    private MainWindow? _window;

    /// <summary>Açık pencerenin içeriği; pencere açılmadıysa ya da açılamadıysa null.</summary>
    public ShellViewModel? Shell { get; private set; }

    public void Start(LaunchOptions options)
    {
        if (options.Remind)
        {
            Remind();
        }
        else
        {
            Open(options.Page);
        }
    }

    /// <summary>Pencereyi açar; zaten açıksa öne getirir.</summary>
    /// <param name="page">Verildiyse kullanıcı o sayfada yarıda kalan işine dönüyordur.</param>
    public void Open(PageKind? page = null)
    {
        if (_window is not null)
        {
            _window.BringToFront();
            return;
        }

        _stopReminder?.Cancel();
        var shell = new ShellViewModel(computer);
        if (_reminder.Result is { } result)
        {
            shell.ShowResults(result);
        }
        else if (page is { } kind)
        {
            shell.Resume(kind);
        }

        MainWindow window = createWindow(shell);
        window.Closed += (_, _) => exit();
        window.Show();
        (Shell, _window) = (shell, window);
        Maintain();
    }

    private async void Remind()
    {
        bool isWanted = false;
        using (var stop = new CancellationTokenSource())
        {
            _stopReminder = stop;
            try
            {
                isWanted = await _reminder.RunAsync(stop.Token);
            }
            catch (OperationCanceledException)
            {
                // Kullanıcı bu sırada pencereyi açtı.
            }
#pragma warning disable CA1031 // Hatırlatmayı kullanıcı başlatmadı: ne olursa olsun önüne hata çıkmaz, kayda yazılır.
            catch (Exception error)
#pragma warning restore CA1031
            {
                Trace.TraceError($"Hatırlatma tamamlanamadı: {error}");
            }
            finally
            {
                _stopReminder = null;
            }
        }

        if (_window is not null)
        {
            return;
        }

        if (isWanted)
        {
            Open();
        }
        else
        {
            exit();
        }
    }

    private async void Maintain()
    {
        try
        {
            await computer.MaintainAsync();
        }
#pragma warning disable CA1031 // Bakımı kullanıcı istemedi: ne olursa olsun önüne hata çıkmaz, bir sonraki açılışta yine denenir.
        catch (Exception error)
#pragma warning restore CA1031
        {
            Trace.TraceError($"Açılış bakımı tamamlanamadı: {error}");
        }
    }
}
