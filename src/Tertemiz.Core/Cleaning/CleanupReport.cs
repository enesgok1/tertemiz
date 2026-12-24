using Tertemiz.Core.Model;

namespace Tertemiz.Core.Cleaning;

public enum CleanupStatus
{
    /// <summary>Bütünüyle temizlendi ya da zaten yoktu.</summary>
    Done,

    /// <summary>Bir kısmı kaldı (ör. o an kullanılan dosyalar).</summary>
    Partial,

    /// <summary>Hiç dokunulmadı; nedeni kullanıcının giderebileceği bir şey (ör. program açık).</summary>
    Skipped,

    /// <summary>Silinemedi.</summary>
    Failed,
}

/// <summary>Temizlik sürerken ekranda gösterilen durum.</summary>
/// <param name="Title">Şu an temizlenen.</param>
/// <param name="FreedBytes">O ana kadar diskte boşalan yer.</param>
public sealed record CleanupProgress(string Title, int Completed, int Total, long FreedBytes)
{
    public double Ratio => Total == 0 ? 0 : (double)Completed / Total;
}

/// <summary>Tek bir bulgunun sonucu.</summary>
/// <param name="Bytes">Yerinden kaldırılan boyut; yönteme göre boşaldı, karantinaya ya da kutuya gitti.</param>
/// <param name="Message">Bir şey kaldıysa nedeni ve ne yapılabileceği.</param>
public sealed record CleanupOutcome(Finding Finding, CleanupStatus Status, long Bytes, string? Message);

/// <summary>Biten temizliğin dökümü.</summary>
/// <param name="WasStopped">Kullanıcı durdurdu; kalanlara dokunulmadı.</param>
public sealed record CleanupReport(IReadOnlyList<CleanupOutcome> Outcomes, bool WasStopped, TimeSpan Duration, DateTime CompletedAt)
{
    /// <summary>Diskte gerçekten boşalan yer.</summary>
    public long FreedBytes => Sum(RemovalMethod.Permanent);

    /// <summary>Karantinaya taşınan. Süresi dolunca ya da kullanıcı isteyince yer açar.</summary>
    public long QuarantinedBytes => Sum(RemovalMethod.Quarantine);

    /// <summary>Geri Dönüşüm Kutusu'na giden. Kutu boşaltılınca yer açar.</summary>
    public long RecycledBytes => Sum(RemovalMethod.RecycleBin);

    public IReadOnlyList<CleanupOutcome> Unfinished => [.. Outcomes.Where(outcome => outcome.Status != CleanupStatus.Done)];

    private long Sum(RemovalMethod method) => Outcomes.Where(outcome => outcome.Finding.Method == method).Sum(outcome => outcome.Bytes);
}
