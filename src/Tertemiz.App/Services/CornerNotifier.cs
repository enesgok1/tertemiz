using Tertemiz.App.Shell;

namespace Tertemiz.App.Services;

/// <summary>
/// Ekranın köşesinde küçük bir pencereyle haber verir. Windows'un kendi bildirimleri kullanılmaz: onları kapatmış birine
/// hatırlatma hiç ulaşmaz, program da bunu fark etmezdi.
/// </summary>
internal sealed class CornerNotifier(Func<string, string, ReminderWindow> createWindow, Func<Attention> readAttention) : INotifier
{
    /// <summary>Cevap verilmeyen haber bu süre sonunda çekilir.</summary>
    public TimeSpan LongestWait { get; init; } = TimeSpan.FromMinutes(10);

    /// <summary>Haber ekrandayken oyun ya da film açılıp açılmadığına bu aralıkla bakılır.</summary>
    public TimeSpan CheckInterval { get; init; } = TimeSpan.FromSeconds(2);

    public Attention Attention => readAttention();

    public async Task<bool?> ShowAsync(string title, string text, CancellationToken cancellation)
    {
        ReminderWindow window = createWindow(title, text);
        window.Show();
        try
        {
            for (TimeSpan waited = TimeSpan.Zero; waited < LongestWait; waited += CheckInterval)
            {
                try
                {
                    return await window.Answer.WaitAsync(CheckInterval, cancellation);
                }
                catch (TimeoutException)
                {
                    if (Attention == Attention.Busy)
                    {
                        return null;
                    }
                }
            }

            return false;
        }
        finally
        {
            window.Close();
        }
    }
}
