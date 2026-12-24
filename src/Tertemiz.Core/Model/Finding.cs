using Microsoft.Win32;
using Tertemiz.Core.Safety;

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

/// <summary>Silinen şeyin nereye gittiği. Kullanıcıya onay ekranında gösterilir.</summary>
public enum RemovalMethod
{
    /// <summary>Kalıcı silinir. Yalnızca programların yeniden oluşturduğu dosyalar için.</summary>
    Permanent,

    /// <summary>Tertemiz karantinasına taşınır, belirli süre geri alınabilir.</summary>
    Quarantine,

    /// <summary>Windows Geri Dönüşüm Kutusu'na gider.</summary>
    RecycleBin,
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
}

/// <summary>Bir bulgu temizlenirken yapılacak iş.</summary>
public abstract record CleanupTarget
{
    public abstract RemovalMethod Method { get; }
}

/// <summary>Klasörlerin içeriğini tarife göre kalıcı siler (önbellek, geçici dosya).</summary>
public sealed record SweepTarget(IReadOnlyList<FolderSweep> Sweeps) : CleanupTarget
{
    public override RemovalMethod Method => RemovalMethod.Permanent;

    /// <summary>Bu programlar açıkken temizlenmez (ör. "chrome"): açık programın önbelleği bozulmasın.</summary>
    public IReadOnlyList<string> BlockingProcesses { get; init; } = [];
}

/// <summary>Dosya ya da klasörleri bütün olarak kaldırır.</summary>
/// <param name="ScopeRoot">Taramanın yapıldığı klasör; koruma kuralı bunun dışına çıkılmasına izin vermez.</param>
public sealed record PathsTarget(IReadOnlyList<string> Paths, string ScopeRoot, RemovalMethod Destination) : CleanupTarget
{
    public override RemovalMethod Method => Destination;
}

/// <summary>Kayıt defterindeki tek bir değeri kaldırır (ör. dosyası silinmiş başlangıç kaydı).</summary>
public sealed record RegistryValueTarget(RegistryHive Hive, RegistryView View, string KeyPath, string ValueName) : CleanupTarget
{
    public override RemovalMethod Method => RemovalMethod.Quarantine;
}

/// <summary>Kayıt defterindeki bir anahtarı içiyle birlikte kaldırır.</summary>
public sealed record RegistryKeyTarget(RegistryHive Hive, RegistryView View, string KeyPath) : CleanupTarget
{
    public override RemovalMethod Method => RemovalMethod.Quarantine;
}

/// <summary>Windows hizmetini ya da sürücü kaydını kaldırır.</summary>
public sealed record ServiceTarget(string ServiceName) : CleanupTarget
{
    public override RemovalMethod Method => RemovalMethod.Quarantine;

    /// <summary>Hizmetin sürücü dosyası Windows sürücü klasöründeyse onun yolu.</summary>
    public string? DriverFile { get; init; }
}

/// <summary>Zamanlanmış görevi kaldırır.</summary>
public sealed record ScheduledTaskTarget(string TaskPath) : CleanupTarget
{
    public override RemovalMethod Method => RemovalMethod.Quarantine;
}

/// <summary>Geri Dönüşüm Kutusu'nu boşaltır.</summary>
public sealed record RecycleBinTarget : CleanupTarget
{
    public override RemovalMethod Method => RemovalMethod.Permanent;
}

/// <summary>Taramanın bulduğu ve silmeyi önerdiği tek bir şey.</summary>
public sealed record Finding
{
    /// <summary>Taramalar arasında değişmeyen kimlik. "Bir daha önerme" listesi bunu saklar.</summary>
    public required string Key { get; init; }

    public required FindingCategory Category { get; init; }

    public required string Title { get; init; }

    /// <summary>"Neden öneriliyor?" sorusunun cevabı.</summary>
    public required string Reason { get; init; }

    /// <summary>Gösterilecek konum: dosya yolu ya da "Kayıt defteri: ..." gibi.</summary>
    public string? Location { get; init; }

    public long Size { get; init; }

    /// <summary>Kaç dosya ya da kayıt olduğu. Bir ise gösterilmez.</summary>
    public int Items { get; init; } = 1;

    public DateTime? LastActivity { get; init; }

    public required RiskLevel Risk { get; init; }

    /// <summary>Silmeden önce bilinmesi gereken şey, ör. "Oyun kaydı içeriyor".</summary>
    public string? Warning { get; init; }

    /// <summary>Kullanıcı bir şey seçmeden işaretli gelsin mi?</summary>
    public bool Recommended { get; init; }

    public bool RequiresAdmin { get; init; }

    public required CleanupTarget Target { get; init; }

    /// <summary>"Klasörü aç" için dosya sistemindeki yer; kayıt defteri bulgularında null.</summary>
    public string? OpenablePath => Target switch
    {
        PathsTarget { Paths: [string first, ..] } => first,
        SweepTarget { Sweeps: [FolderSweep first, ..] } => first.Root,
        _ => null,
    };
}
