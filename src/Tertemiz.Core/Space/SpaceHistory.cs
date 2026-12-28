using Tertemiz.Core.Platform;
using Tertemiz.Core.Storage;

namespace Tertemiz.Core.Space;

/// <summary>Önceki bir haritadan saklananlar: büyük klasörler ve kapladıkları yer.</summary>
/// <param name="Folders">Klasörün diskin köküne göre yolu ("Users\ali\Downloads") ve boyutu. Kökün yolu boştur.</param>
public sealed record PastMap(DateTime MadeAt, long TotalBytes, IReadOnlyDictionary<string, long> Folders);

/// <summary>Önceki haritadan beri büyüyen klasör.</summary>
/// <param name="Path">Diskin köküne göre yolu.</param>
public sealed record FolderGrowth(string Path, long Bytes);

/// <summary>
/// Haritaların özetini saklar ki sonraki harita "hangi klasör büyüdü" diyebilsin. Yalnızca bu bilgisayarda, uygulamanın
/// kendi klasöründe durur; dosya adı tutmaz, yalnızca 10 MB'tan büyük klasörleri yazar.
/// </summary>
/// <param name="isElevated">
/// Yönetici daha çok klasör görür. İki tür harita karşılaştırılsa görünmeyenler "büyüdü" sanılırdı; bu yüzden ayrı saklanır.
/// </param>
public sealed class SpaceHistory(KnownPaths paths, bool isElevated)
{
    /// <summary>Bundan küçük değişim söylenmez.</summary>
    public const long Noticeable = 100 * 1024 * 1024;

    /// <summary>Büyümenin en az bu kadarını alt klasörler açıklıyorsa üst klasör yerine onlar söylenir.</summary>
    private const double Explained = 0.7;

    /// <summary>Haftada birden sık çıkarılan haritaların yalnızca sonuncusu saklanır.</summary>
    private static readonly TimeSpan s_spacing = TimeSpan.FromDays(7);

    private static readonly TimeSpan s_shortest = TimeSpan.FromDays(1);

    private static readonly TimeSpan s_compared = TimeSpan.FromDays(UsageLog.ComparedDays);

    public SpaceHistory(KnownPaths paths)
        : this(paths, KnownPaths.IsElevated)
    {
    }

    /// <summary>Haritanın karşılaştırılacağı eski harita: en az 30 günlük olanların en yenisi, yoksa en eskisi. Hiç yoksa null.</summary>
    public PastMap? FindBaseline(SpaceMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        PastMap[] past = [.. Read(map).Where(old => map.MadeAt - old.MadeAt >= s_shortest)];
        return past.LastOrDefault(old => map.MadeAt - old.MadeAt >= s_compared) ?? past.FirstOrDefault();
    }

    /// <summary>Haritayı sonraki karşılaştırmalar için saklar, artık gerekmeyenleri atar.</summary>
    public void Add(SpaceMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        List<PastMap> past = [.. Read(map)];
        if (past.Count > 1 && past[^1].MadeAt - past[^2].MadeAt < s_spacing)
        {
            past.RemoveAt(past.Count - 1);
        }

        int baseline = past.FindLastIndex(old => map.MadeAt - old.MadeAt >= s_compared);
        past.RemoveRange(0, Math.Max(0, baseline));
        past.Add(new PastMap(
            map.MadeAt,
            map.Drive.TotalBytes,
            List(map.Root, _ => true).ToDictionary(item => item.Path, item => item.Folder.Bytes)));
        JsonFile.Write(PathOf(map.Drive), past, CoreJson.Compact.IReadOnlyListPastMap);
    }

    /// <summary>En çok büyüyen klasörler, büyükten küçüğe. Büyüme alt klasörlerden geliyorsa üst klasör değil onlar söylenir.</summary>
    public static IReadOnlyList<FolderGrowth> FindGrowth(SpaceMap map, PastMap before)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(before);

        // Yeni gelen klasörün içine girilmez: "Yeni Oyun" demek, içindeki "data" klasörünü söylemekten açıktır.
        List<(SpaceFolder Folder, string Path, int Parent)> folders = List(map.Root, before.Folders.ContainsKey);
        var found = new List<FolderGrowth>?[folders.Count];
        for (int i = folders.Count - 1; i > 0; i--)
        {
            (SpaceFolder folder, string path, int parent) = folders[i];
            long grown = GrowthOf(folder, path, before);
            List<FolderGrowth> inside = found[i] ?? [];
            bool isExplained = grown < Noticeable || inside.Sum(child => child.Bytes) >= grown * Explained;
            (found[parent] ??= []).AddRange(isExplained ? inside : [new FolderGrowth(path, grown)]);
        }

        return [.. (found[0] ?? []).OrderByDescending(folder => folder.Bytes)];
    }

    /// <summary>Klasör önceki haritadan beri ne kadar büyüdü? Eskiden 10 MB'tan küçükse ya da yoksa bütün boyutu yenidir.</summary>
    public static long GrowthOf(SpaceFolder folder, string path, PastMap before)
    {
        ArgumentNullException.ThrowIfNull(folder);
        ArgumentNullException.ThrowIfNull(before);
        return folder.Bytes - before.Folders.GetValueOrDefault(path);
    }

    /// <summary>Klasörleri, üsttekiler önce gelecek şekilde sıralar. Kendini çağıran bir işlev çok derin klasörde yığını taşırırdı.</summary>
    /// <param name="enters">Yolu verilen klasörün altındakiler de istensin mi?</param>
    private static List<(SpaceFolder Folder, string Path, int Parent)> List(SpaceFolder root, Predicate<string> enters)
    {
        List<(SpaceFolder Folder, string Path, int Parent)> folders = [(root, "", -1)];
        for (int i = 0; i < folders.Count; i++)
        {
            (SpaceFolder folder, string path, _) = folders[i];
            if (enters(path))
            {
                int parent = i;
                folders.AddRange(folder.Entries.OfType<SpaceFolder>().Select(child => (child, Path.Join(path, child.Name), parent)));
            }
        }

        return folders;
    }

    /// <summary>Bu diskin eski haritaları, en eskisi başta. Aynı harfle takılmış başka bir diskinkiler sayılmaz.</summary>
    private IEnumerable<PastMap> Read(SpaceMap map) =>
        (JsonFile.Read(PathOf(map.Drive), CoreJson.Compact.IReadOnlyListPastMap) ?? [])
            .Where(old => old.TotalBytes == map.Drive.TotalBytes && old.MadeAt < map.MadeAt)
            .OrderBy(old => old.MadeAt);

    private string PathOf(DriveUsage drive) => Path.Combine(paths.AppHome, $"harita-{drive.Name[0]}{(isElevated ? "-yonetici" : "")}.json");
}
