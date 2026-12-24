using System.Windows.Input;

namespace Tertemiz.App.Mvvm;

/// <summary>Düğmeye bağlanan kısa iş.</summary>
public sealed class Command(Action execute) : ICommand
{
    /// <summary>Her zaman çalıştırılabilir; düğmenin kapalı olduğu yer ekranda IsEnabled ile belirtilir.</summary>
    event EventHandler? ICommand.CanExecuteChanged
    {
        add { }
        remove { }
    }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter) => execute();
}

/// <summary>
/// Düğmeye bağlanan uzun iş. Bitmeden yeniden basılırsa yok sayılır. Düğme bu sırada kapatılmaz: kapanan düğme
/// klavye odağını kaybeder. Beklenmeyen hata yutulmaz: uygulamanın genel hata yakalayıcısına gider, orada kaydedilip
/// kullanıcıya söylenir.
/// </summary>
public sealed class AsyncCommand(Func<Task> execute) : ICommand
{
    private bool _isRunning;

    event EventHandler? ICommand.CanExecuteChanged
    {
        add { }
        remove { }
    }

    public bool CanExecute(object? parameter) => true;

    public async void Execute(object? parameter)
    {
        if (_isRunning)
        {
            return;
        }

        _isRunning = true;
        try
        {
            await execute();
        }
        finally
        {
            _isRunning = false;
        }
    }
}
