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
/// Düğmeye bağlanan uzun iş. Bitene kadar düğme kapalı kalır, iki kez basılamaz. Beklenmeyen hata yutulmaz:
/// uygulamanın genel hata yakalayıcısına gider, orada kaydedilip kullanıcıya söylenir.
/// </summary>
public sealed class AsyncCommand(Func<Task> execute) : ICommand
{
    private bool _isRunning;

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => !_isRunning;

    public async void Execute(object? parameter)
    {
        if (_isRunning)
        {
            return;
        }

        SetRunning(true);
        try
        {
            await execute();
        }
        finally
        {
            SetRunning(false);
        }
    }

    private void SetRunning(bool value)
    {
        _isRunning = value;
        CanExecuteChanged?.Invoke(this, EventArgs.Empty);
    }
}
