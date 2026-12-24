using System.IO.Enumeration;

namespace Tertemiz.Core.Safety;

/// <summary>Bir klasörün ölçüsü.</summary>
/// <param name="Newest">İçindeki en yeni dosyanın tarihi (yerel saat). Klasör boşsa null.</param>
public sealed record FolderMeasure(long Bytes, int Files, DateTime? Newest)
{
    public static FolderMeasure Empty { get; } = new(0, 0, null);
}

/// <summary>Klasör içinde görülen dosya ya da klasör.</summary>
public readonly record struct WalkEntry(string Path, string Name, long Length, DateTime NewestUtc, FileAttributes Attributes, bool IsDirectory)
{
    /// <summary>Junction, sembolik bağ ya da bulut dosyası: içine girilmez.</summary>
    public bool IsLink => (Attributes & FileAttributes.ReparsePoint) != 0;

    /// <summary>OneDrive'da duran, bilgisayarda yer kaplamayan dosya. Okunursa indirilir, o yüzden dokunulmaz.</summary>
    public bool IsCloudOnly => DirectoryWalker.IsCloudOnly(Attributes);
}

/// <summary>Dosya ölçüme ya da temizliğe girsin mi?</summary>
internal delegate bool FileFilter(ReadOnlySpan<char> fileName, DateTime newestUtc, FileAttributes attributes);

/// <summary>Klasörleri bağlantıların içine girmeden, erişilemeyen yerleri atlayarak gezer.</summary>
public static class DirectoryWalker
{
    private const FileAttributes RecallOnOpen = (FileAttributes)0x0004_0000;
    private const FileAttributes RecallOnDataAccess = (FileAttributes)0x0040_0000;

    private static readonly EnumerationOptions Recursive = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = 0,
        ReturnSpecialDirectories = false,
    };

    private static readonly EnumerationOptions TopLevel = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = true,
        AttributesToSkip = 0,
        ReturnSpecialDirectories = false,
    };

    internal static bool IsCloudOnly(FileAttributes attributes) =>
        (attributes & (RecallOnOpen | RecallOnDataAccess | FileAttributes.Offline)) != 0;

    /// <summary>
    /// Dosyanın yaşı. Arşivden çıkan dosyanın değiştirilme tarihi yıllar öncesini gösterebilir;
    /// oluşturulma tarihiyle birlikte en yenisi alınır ki yeni açılmış dosya "eski" sayılmasın.
    /// Tarihi bozuk (9999'dan sonrasını gösteren) dosya da yeni sayılır: yaşına güvenip silinemez.
    /// </summary>
    internal static DateTime NewestTimeUtc(ref FileSystemEntry entry)
    {
        try
        {
            return Newest(entry.LastWriteTimeUtc.UtcDateTime, entry.CreationTimeUtc.UtcDateTime);
        }
        catch (ArgumentOutOfRangeException)
        {
            return DateTime.UtcNow;
        }
    }

    /// <inheritdoc cref="NewestTimeUtc(ref FileSystemEntry)"/>
    internal static DateTime NewestTimeUtc(FileInfo file)
    {
        try
        {
            return Newest(file.LastWriteTimeUtc, file.CreationTimeUtc);
        }
        catch (ArgumentOutOfRangeException)
        {
            return DateTime.UtcNow;
        }
    }

    private static DateTime Newest(DateTime written, DateTime created) => created > written ? created : written;

    /// <summary>Klasörün hemen altındakileri verir. Klasör yoksa ya da okunamıyorsa boş döner.</summary>
    public static IEnumerable<WalkEntry> List(string folder) => Enumerate(folder, TopLevel, null);

    /// <summary>Klasörün altındaki her şeyi verir. <paramref name="enter"/> yanlış dönerse o alt klasöre girilmez.</summary>
    public static IEnumerable<WalkEntry> Walk(string folder, Func<string, string, bool>? enter = null) =>
        Enumerate(folder, Recursive, enter);

    private static IEnumerable<WalkEntry> Enumerate(string folder, EnumerationOptions options, Func<string, string, bool>? enter)
    {
        if (!Directory.Exists(folder))
        {
            return [];
        }

        try
        {
            return SkipReadErrors(new FileSystemEnumerable<WalkEntry>(folder, ToEntry, options)
            {
                ShouldRecursePredicate = (ref FileSystemEntry entry) =>
                    (entry.Attributes & FileAttributes.ReparsePoint) == 0
                    && (enter is null || enter(entry.Directory.ToString(), entry.FileName.ToString())),
            });
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>Gezinirken çıkan okuma hatasında (sökülen disk, silinen klasör) o ana kadar bulunanlarla yetinir.</summary>
    internal static IEnumerable<T> SkipReadErrors<T>(IEnumerable<T> source)
    {
        using IEnumerator<T> enumerator = source.GetEnumerator();
        while (true)
        {
            bool found;
            try
            {
                found = enumerator.MoveNext();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                found = false;
            }

            if (!found)
            {
                yield break;
            }

            yield return enumerator.Current;
        }
    }

    private static WalkEntry ToEntry(ref FileSystemEntry entry) => new(
        entry.ToFullPath(),
        entry.FileName.ToString(),
        entry.IsDirectory ? 0 : entry.Length,
        NewestTimeUtc(ref entry),
        entry.Attributes,
        entry.IsDirectory);

    /// <summary>Klasörün toplam boyutunu ve en yeni dosyasını bulur. Bağlantıların içi sayılmaz.</summary>
    public static FolderMeasure Measure(string folder, CancellationToken cancellation = default) =>
        Measure(folder, recurse: true, static (_, _, attributes) => !IsCloudOnly(attributes), cancellation);

    /// <summary>Yalnızca süzgece uyan dosyaları ölçer.</summary>
    internal static FolderMeasure Measure(string folder, bool recurse, FileFilter include, CancellationToken cancellation)
    {
        if (!Directory.Exists(folder))
        {
            return FolderMeasure.Empty;
        }

        IReadOnlyCollection<Total> totals = FolderCrawler.Crawl<Total>(
            [folder],
            recurse,
            enter: null,
            (ref FileSystemEntry entry, Total total) =>
            {
                DateTime newest = NewestTimeUtc(ref entry);
                if (include(entry.FileName, newest, entry.Attributes))
                {
                    total.Bytes += entry.Length;
                    total.Files++;
                    total.Newest = Newest(total.Newest, newest);
                }
            },
            cancellation);

        int files = totals.Sum(total => total.Files);
        return new FolderMeasure(
            totals.Sum(total => total.Bytes), files, files == 0 ? null : totals.Max(total => total.Newest).ToLocalTime());
    }

    private sealed class Total
    {
        public long Bytes;
        public int Files;
        public DateTime Newest = DateTime.MinValue;
    }
}
