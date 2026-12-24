using Tertemiz.Core.Safety;

namespace Tertemiz.Core.Programs;

/// <summary>Programın kendi kaldırıcısının işini bitirmesini bekler.</summary>
public static class UninstallWatch
{
    /// <summary>Dosya sayısı art arda bu kadar bakışta değişmediyse kaldırıcı işini bitirmiştir.</summary>
    private const int QuietLooks = 4;

    /// <summary>Klasöre başka bir program sürekli yazıyorsa sonsuza kadar beklenmez.</summary>
    private const int MostLooks = 300;

    /// <summary>
    /// Kaldırıcıların çoğu önce Windows'un listesindeki kaydı, sonra dosyaları siler; bazısı da kendini kopyalayıp işi o
    /// kopyaya bırakır. Bu yüzden açılan sürece değil, kayda ve dosyalara bakılır. Kullanıcı kaldırmaktan vazgeçerse
    /// bekleyiş ancak iptal edilince biter.
    /// </summary>
    public static Task WaitAsync(InstalledApp app, TimeSpan interval, CancellationToken cancellation) =>
        WaitAsync(app, () => Task.Delay(interval, cancellation), cancellation);

    /// <param name="pause">İki bakış arasındaki bekleyiş.</param>
    internal static async Task WaitAsync(InstalledApp app, Func<Task> pause, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(app);
        do
        {
            while (app.Removal.IsGone() != true)
            {
                await pause().ConfigureAwait(false);
            }

            await WaitForFilesAsync(app.Folder, pause, cancellation).ConfigureAwait(false);
        }
        while (app.Removal.IsGone() != true); // Güncelleme eskisini kaldırıp yenisini kurar: kayıt geri geldiyse kaldırılmamıştır.
    }

    private static async Task WaitForFilesAsync(string? folder, Func<Task> pause, CancellationToken cancellation)
    {
        int last = -1;
        int quiet = 0;
        for (int look = 0; look < MostLooks && quiet < QuietLooks; look++)
        {
            int files = folder is null ? 0 : DirectoryWalker.Measure(folder, cancellation).Files;
            quiet = files == last ? quiet + 1 : 0;
            last = files;
            await pause().ConfigureAwait(false);
        }
    }
}
