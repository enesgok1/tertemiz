namespace Tertemiz.Core.Files;

/// <summary>Büyük dosya ve kopya aramasının, yer haritasının ekranda gösterilen durumu.</summary>
/// <param name="Ratio">Biten iş oranı. Dosyalar sayılırken toplam bilinmediği için null.</param>
/// <param name="Files">Şu ana kadar bakılan dosya sayısı.</param>
public sealed record SearchProgress(string Activity, double? Ratio, long Files);

/// <summary>Milyonlarca dosya gezilirken ekranı boğmadan durum bildirir.</summary>
/// <param name="expectedBytes">Görülecek toplam boyut biliniyorsa biten iş oranı ondan bulunur.</param>
internal sealed class FileTicker(IProgress<SearchProgress>? progress, string activity, long expectedBytes = 0)
{
    private const long Interval = 10_000;

    /// <summary>Boyut toplamı tahmindir: çubuk iş bitmeden sona dayanmasın.</summary>
    private const double Highest = 0.99;

    private long _files;
    private long _bytes;

    public long Files => Volatile.Read(ref _files);

    public void Tick(long bytes = 0)
    {
        long files = Interlocked.Increment(ref _files);
        long seen = Interlocked.Add(ref _bytes, bytes);
        if (files % Interval == 0)
        {
            double? ratio = expectedBytes > 0 ? Math.Min((double)seen / expectedBytes, Highest) : null;
            progress?.Report(new SearchProgress(activity, ratio, files));
        }
    }
}
