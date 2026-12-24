using Microsoft.Win32;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;

namespace Tertemiz.Core.Model;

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

/// <summary>Bir bulgu temizlenirken yapılacak iş.</summary>
public abstract record CleanupTarget
{
    public abstract RemovalMethod Method { get; }

    /// <summary>Taramada ölçülen boyut (bayt). Kayıt defteri gibi yer kaplamayanlarda 0.</summary>
    public virtual long Size => 0;

    /// <summary>Taramada sayılan dosya. Anlamlı değilse 0.</summary>
    public virtual int FileCount => 0;
}

/// <summary>Taramada ölçülmüş bir temizlik tarifi.</summary>
public sealed record MeasuredSweep(FolderSweep Sweep, long Bytes, int Files);

/// <summary>Klasörlerin içeriğini tarife göre kalıcı siler (önbellek, geçici dosya).</summary>
public sealed record SweepTarget(IReadOnlyList<MeasuredSweep> Sweeps) : CleanupTarget
{
    public override RemovalMethod Method => RemovalMethod.Permanent;

    public override long Size => Sweeps.Sum(sweep => sweep.Bytes);

    public override int FileCount => Sweeps.Sum(sweep => sweep.Files);

    /// <summary>Bu programlar açıkken temizlenmez (ör. "chrome"): açık programın önbelleği bozulmasın.</summary>
    public IReadOnlyList<string> BlockingProcesses { get; init; } = [];

    public bool IsBlockedBy(RunningProcesses running) => BlockingProcesses.Any(running.IsRunning);
}

/// <summary>Kaldırılacak bir dosya ya da klasör.</summary>
/// <param name="ScopeRoot">Taramanın yapıldığı klasör; koruma kuralı bunun dışına çıkılmasına izin vermez.</param>
/// <param name="Bytes">Taramada ölçülen boyut.</param>
public sealed record ScopedPath(string Path, string ScopeRoot, long Bytes)
{
    /// <summary>Kişisel dosyalarda taramadaki hali. Dosya o günden beri değiştiyse silinmez.</summary>
    public FileStamp? Stamp { get; init; }
}

/// <summary>Dosya ya da klasörleri bütün olarak kaldırır.</summary>
/// <param name="Destination">Karantina ya da Geri Dönüşüm Kutusu; bütün klasör hiçbir zaman doğrudan kalıcı silinmez.</param>
public sealed record PathsTarget(IReadOnlyList<ScopedPath> Items, RemovalMethod Destination) : CleanupTarget
{
    public override RemovalMethod Method => Destination;

    public override long Size => Items.Sum(item => item.Bytes);

    /// <summary>Kopya dosyalarda geride kalacak eşler. Hiçbiri yerinde durmuyorsa silme yapılmaz: son kopya hep kalır.</summary>
    public IReadOnlyList<FileStamp> SurvivingCopies { get; init; } = [];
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
}

/// <summary>Zamanlanmış görevi kaldırır.</summary>
public sealed record ScheduledTaskTarget(string TaskPath) : CleanupTarget
{
    public override RemovalMethod Method => RemovalMethod.Quarantine;
}

/// <summary>Geri Dönüşüm Kutusu'nu boşaltır.</summary>
public sealed record RecycleBinTarget(long Bytes, int Items) : CleanupTarget
{
    public override RemovalMethod Method => RemovalMethod.Permanent;

    public override long Size => Bytes;

    public override int FileCount => Items;
}
