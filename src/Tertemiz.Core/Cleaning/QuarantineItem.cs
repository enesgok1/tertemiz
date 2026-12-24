using System.Text.Json.Serialization;
using Microsoft.Win32;
using Tertemiz.Core.Model;

namespace Tertemiz.Core.Cleaning;

/// <summary>Karantinadaki tek bir parça ve onu eski yerine koymak için gereken bilgi.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "tur")]
[JsonDerivedType(typeof(StoredFile), "dosya")]
[JsonDerivedType(typeof(StoredValue), "deger")]
[JsonDerivedType(typeof(StoredKey), "anahtar")]
[JsonDerivedType(typeof(StoredService), "hizmet")]
[JsonDerivedType(typeof(StoredTask), "gorev")]
public abstract record QuarantineItem
{
    /// <summary>Kullanıcıya gösterilen eski yeri.</summary>
    [JsonIgnore]
    public abstract string Origin { get; }
}

/// <summary>Karantina klasörüne taşınmış dosya ya da klasör.</summary>
/// <param name="Name">Karantinadaki adı. Uzantısız bir sayıdır; oradan yanlışlıkla çalıştırılamaz.</param>
public sealed record StoredFile(string Source, string Name, bool IsFolder, long Bytes) : QuarantineItem
{
    [JsonIgnore]
    public override string Origin => Source;
}

public sealed record StoredValue(RegistryHive Hive, RegistryView View, string KeyPath, RegistryValueCopy Value) : QuarantineItem
{
    [JsonIgnore]
    public override string Origin => $"Kayıt defteri: {RegistryPlace.Describe(Hive, KeyPath)} ({Value.Name})";
}

public sealed record StoredKey(RegistryHive Hive, RegistryView View, string KeyPath, RegistryKeyCopy Content) : QuarantineItem
{
    [JsonIgnore]
    public override string Origin => $"Kayıt defteri: {RegistryPlace.Describe(Hive, KeyPath)}";
}

/// <summary>Windows hizmeti ya da sürücü kaydı. Geri yazıldıktan sonra Windows yeniden başlayınca tanınır.</summary>
public sealed record StoredService(string ServiceName, RegistryKeyCopy Content) : QuarantineItem
{
    [JsonIgnore]
    public override string Origin => $"Windows hizmeti: {ServiceName}";
}

public sealed record StoredTask(string TaskPath, string Xml) : QuarantineItem
{
    [JsonIgnore]
    public override string Origin => $"Zamanlanmış görev: {TaskPath}";
}

/// <summary>Karantinadaki bir klasörün içindeki kayıt dosyası.</summary>
public sealed record QuarantineRecord(string Title, FindingCategory Category, DateTime TakenUtc, IReadOnlyList<QuarantineItem> Items);

/// <summary>Karantinadaki bir bulgu.</summary>
/// <param name="Folder">Karantinadaki klasörü.</param>
/// <param name="RequiresAdmin">Yönetici yetkisiyle alınmış; geri yüklemek ve silmek için de o yetki gerekir.</param>
public sealed record QuarantineEntry(string Folder, QuarantineRecord Record, bool RequiresAdmin)
{
    public long Size => Record.Items.OfType<StoredFile>().Sum(file => file.Bytes);
}

/// <summary>Geri yüklemenin sonucu.</summary>
/// <param name="Problems">Geri konamayan parçalar ve nedenleri. Bunlar karantinada kalır.</param>
/// <param name="Notes">Geri konan ama bilinmesi gereken bir şey olanlar (ör. adı değişti).</param>
public sealed record RestoreResult(IReadOnlyList<string> Problems, IReadOnlyList<string> Notes)
{
    public bool IsComplete => Problems.Count == 0;
}

/// <summary>Kayıt defteri konumlarının gösterimi ve açılması.</summary>
internal static class RegistryPlace
{
    public static string Describe(RegistryHive hive, string keyPath) =>
        (hive == RegistryHive.LocalMachine ? @"HKEY_LOCAL_MACHINE\" : @"HKEY_CURRENT_USER\") + keyPath;

    /// <summary>Anahtarın bir üstünü ve kendi adını ayırır.</summary>
    public static (string Parent, string Name) Split(string keyPath)
    {
        int separator = keyPath.LastIndexOf('\\');
        return separator < 0 ? ("", keyPath) : (keyPath[..separator], keyPath[(separator + 1)..]);
    }
}
