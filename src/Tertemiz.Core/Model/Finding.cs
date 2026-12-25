using Tertemiz.Core.Platform;

namespace Tertemiz.Core.Model;

/// <summary>Silmenin ne kadar düşünülmesi gerektiği.</summary>
public enum RiskLevel
{
    /// <summary>Silinmesi hiçbir şeyi bozmaz.</summary>
    Safe,

    /// <summary>Muhtemelen gereksiz ama kullanıcı göz atmalı.</summary>
    Review,

    /// <summary>İçinde değerli bir şey olabilir (oyun kaydı, kişisel dosya).</summary>
    Caution,
}

/// <summary>Sonuçların toplandığı başlıklar. Sıralama ekrandaki sıradır.</summary>
public enum FindingCategory
{
    Cheats,
    Leftovers,
    BrokenEntries,
    SystemJunk,
    BrowserCache,
    AppCache,
    ShaderCache,
    DeveloperCache,
    OldDownloads,
    RecycleBin,

    /// <summary>Aşağıdakiler taramadan değil, kendi sayfalarından gelir.</summary>
    LargeFiles,
    Duplicates,
}

/// <summary>Taramanın bulduğu ve silmeyi önerdiği tek bir şey.</summary>
public sealed record Finding
{
    /// <summary>Taramalar arasında değişmeyen kimlik. "Bir daha önerme" listesi bunu saklar.</summary>
    public required string Key { get; init; }

    public required FindingCategory Category { get; init; }

    public required string Title { get; init; }

    /// <summary>"Nedir?" sorusunun cevabı; bilgisayardan anlamayan birine yazılır, teknik terim geçmez.</summary>
    public required string About { get; init; }

    /// <summary>"Neden önerildi?" sorusunun cevabı.</summary>
    public required string Reason { get; init; }

    /// <summary>"Silersem ne olur?" sorusunun cevabı. Geri alınıp alınamayacağı burada yazmaz, <see cref="Method"/> söyler.</summary>
    public required string Effect { get; init; }

    /// <summary>Gösterilecek konum: dosya yolu ya da "Kayıt defteri: ..." gibi.</summary>
    public string? Location { get; init; }

    public DateTime? LastActivity { get; init; }

    public required RiskLevel Risk { get; init; }

    /// <summary>Satırdaki kısa etiket, ör. "Kesin", "Şüpheli". Boşsa risk düzeyi gösterilir.</summary>
    public string? Label { get; init; }

    /// <summary>Silmeden önce bilinmesi gereken şey, ör. "Oyun kaydı içeriyor".</summary>
    public string? Warning { get; init; }

    /// <summary>Kullanıcı bir şey seçmeden işaretli gelsin mi?</summary>
    public bool Recommended { get; init; }

    public bool RequiresAdmin { get; init; }

    /// <summary>Temizlenirken sırayla yapılacak işler. Hepsi aynı yönteme (kalıcı, karantina, kutu) sahiptir.</summary>
    public required IReadOnlyList<CleanupTarget> Targets { get; init; }

    public RemovalMethod Method => Targets[0].Method;

    public long Size => Targets.Sum(target => target.Size);

    public int FileCount => Targets.Sum(target => target.FileCount);

    /// <summary>Programı açık olduğu için şu an temizlenemez mi? Kapatılınca temizlenebilir.</summary>
    public bool IsBlockedBy(RunningProcesses running) => Targets.OfType<SweepTarget>().Any(target => target.IsBlockedBy(running));

    /// <summary>"Klasörü aç" için dosya sistemindeki yer; kayıt defteri bulgularında null.</summary>
    public string? OpenablePath => Targets.Select(target => target switch
    {
        PathsTarget { Items: [ScopedPath first, ..] } => first.Path,
        SweepTarget { Sweeps: [MeasuredSweep first, ..] } => first.Sweep.Root,
        _ => null,
    }).FirstOrDefault(path => path is not null);
}
