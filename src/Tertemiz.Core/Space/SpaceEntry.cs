using Tertemiz.Core.Platform;

namespace Tertemiz.Core.Space;

/// <summary>Yer haritasında tek tek gösterilen klasör ya da dosya.</summary>
/// <param name="Bytes">Diskte kapladığı yer. Birden çok adı olan dosya (hard link) yalnızca bir yerde sayılır.</param>
public abstract record SpaceEntry(string Name, long Bytes);

/// <summary>Haritada kendi satırı olacak kadar büyük dosya.</summary>
public sealed record SpaceFile(string Name, long Bytes) : SpaceEntry(Name, Bytes);

/// <summary>Haritadaki klasör.</summary>
/// <param name="Files">Alt klasörlerdekilerle birlikte dosya sayısı.</param>
/// <param name="Entries">Büyük klasör ve dosyalar, büyükten küçüğe.</param>
/// <param name="SmallCount">Doğrudan bu klasörde duran ama tek tek gösterilmeyecek kadar küçük klasör ve dosyaların sayısı.</param>
public sealed record SpaceFolder(string Name, long Bytes, long Files, IReadOnlyList<SpaceEntry> Entries, int SmallCount)
    : SpaceEntry(Name, Bytes)
{
    /// <summary>Tek tek gösterilmeyen küçüklerin toplamı. Satırlarla birlikte klasörün boyutunu tamamlar.</summary>
    public long SmallBytes => Bytes - Entries.Sum(entry => entry.Bytes);
}

/// <summary>Bir diskin yer haritası.</summary>
/// <param name="Drive">Harita çıkarılırkenki doluluk.</param>
/// <param name="UnreadableFolders">İzin verilmediği için içine bakılamayan klasörlerin sayısı.</param>
/// <param name="MadeAt">Haritanın çıkarıldığı an (yerel saat).</param>
public sealed record SpaceMap(DriveUsage Drive, SpaceFolder Root, int UnreadableFolders, DateTime MadeAt)
{
    /// <summary>
    /// Diskte dolu görünen ama hiçbir dosyada sayılamayan yer: geri yükleme noktaları, diskin kendi kayıtları, güncelleme için
    /// ayrılan yer ve içine bakılamayan klasörler.
    /// </summary>
    public long HiddenBytes => Math.Max(0, Drive.UsedBytes - Root.Bytes);
}
