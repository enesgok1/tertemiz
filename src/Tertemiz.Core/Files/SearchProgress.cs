namespace Tertemiz.Core.Files;

/// <summary>Büyük dosya ve kopya aramasının ekranda gösterilen durumu.</summary>
/// <param name="Ratio">Biten iş oranı. Dosyalar sayılırken toplam bilinmediği için null.</param>
/// <param name="Files">Şu ana kadar bakılan dosya sayısı.</param>
public sealed record SearchProgress(string Activity, double? Ratio, long Files);

/// <summary>Milyonlarca dosya gezilirken ekranı boğmadan durum bildirir.</summary>
internal sealed class FileTicker(IProgress<SearchProgress>? progress, string activity)
{
    private const long Interval = 10_000;
    private long _files;

    public long Files => Volatile.Read(ref _files);

    public void Tick()
    {
        long files = Interlocked.Increment(ref _files);
        if (files % Interval == 0)
        {
            progress?.Report(new SearchProgress(activity, null, files));
        }
    }
}
