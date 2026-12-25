using System.Collections.Concurrent;
using System.IO.Enumeration;

namespace Tertemiz.Core.Safety;

/// <summary>
/// Büyük klasör ağaçlarını birden çok iş parçacığıyla gezer: bir milyon dosyalık önbellekler (uv, npm) tek tek
/// gezilince tarama bir dakikayı buluyordu. Bağlantıların içine girmez, okunamayan klasörü atlar.
/// </summary>
internal static class FolderCrawler
{
    /// <summary>Bu kadar klasöre kadar tek iş parçacığı yeter; yardımcı başlatmak daha uzun sürerdi.</summary>
    private const int SoloFolders = 64;

    private static readonly int Workers = Math.Clamp(Environment.ProcessorCount / 2, 2, 8);

    private static readonly EnumerationOptions OneFolder = new()
    {
        RecurseSubdirectories = false,

        // Okunamayan klasör boş gibi görünmesin, hata versin.
        IgnoreInaccessible = false,
        AttributesToSkip = 0,
        ReturnSpecialDirectories = false,
        BufferSize = 64 * 1024,
    };

    /// <summary>Görülen her dosya için çağrılır. Toplayıcı yalnızca o iş parçacığınındır, kilit gerekmez.</summary>
    public delegate void FileVisitor<in TCollector>(ref FileSystemEntry entry, TCollector collector);

    /// <summary>Alt klasöre girilsin mi? Klasörün tam yolu verilir.</summary>
    public delegate bool FolderFilter(string folder);

    /// <summary>Tek klasörü baştan sona okur; girilecek alt klasörleri <paramref name="children"/> listesine ekler.</summary>
    public delegate void FolderVisitor<TFolder, in TCollector>(TFolder folder, TCollector collector, List<TFolder> children);

    /// <summary>Köklerin altındaki dosyaları gezer. Dönen toplayıcıların hepsi birlikte sonucu oluşturur.</summary>
    /// <param name="unreadable">Okunamayan (izin verilmeyen) her klasör için çağrılır.</param>
    public static IReadOnlyCollection<TCollector> Crawl<TCollector>(
        IEnumerable<string> roots,
        bool recurse,
        FolderFilter? enter,
        FileVisitor<TCollector> visit,
        CancellationToken cancellation,
        Action<TCollector>? unreadable = null)
        where TCollector : new() =>
        CrawlFolders<string, TCollector>(
            roots,
            (folder, collector, children) =>
            {
                using var reader = new FolderReader<TCollector>(folder, visit, collector, recurse ? children : null);
                reader.MoveNext();
                if (enter is not null)
                {
                    children.RemoveAll(child => !enter(child));
                }
            },
            cancellation,
            unreadable);

    /// <summary>Klasörleri tek tek gezer; içindekileri okumak ziyaretçinin işidir.</summary>
    /// <typeparam name="TFolder">Klasörü anlatan bilgi: çoğu yerde yalnızca tam yolu.</typeparam>
    /// <param name="unreadable">Ziyaretçinin okuyamadığı her klasör için çağrılır.</param>
    public static IReadOnlyCollection<TCollector> CrawlFolders<TFolder, TCollector>(
        IEnumerable<TFolder> roots,
        FolderVisitor<TFolder, TCollector> visit,
        CancellationToken cancellation,
        Action<TCollector>? unreadable = null)
        where TCollector : new()
    {
        var pending = new ConcurrentStack<TFolder>(roots);

        // Sırada bekleyen ve o an okunan klasörler. Sıfıra inince gezilecek yer kalmamıştır.
        int open = pending.Count;

        bool ReadNext(TCollector collector)
        {
            if (!pending.TryPop(out TFolder? folder))
            {
                return false;
            }

            var children = new List<TFolder>();
            try
            {
                visit(folder, collector, children);
            }
            catch (DirectoryNotFoundException)
            {
                // Gezerken silinen klasör: o ana kadar görülenler yeterli.
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                unreadable?.Invoke(collector);
            }

            foreach (TFolder child in children)
            {
                Interlocked.Increment(ref open);
                pending.Push(child);
            }

            Interlocked.Decrement(ref open);
            return true;
        }

        var first = new TCollector();
        for (int i = 0; i < SoloFolders; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            if (!ReadNext(first))
            {
                return [first];
            }
        }

        var collectors = new ConcurrentBag<TCollector> { first };
        Parallel.For(0, Workers, new ParallelOptions { MaxDegreeOfParallelism = Workers, CancellationToken = cancellation }, (_, loop) =>
        {
            var collector = new TCollector();
            collectors.Add(collector);
            var wait = default(SpinWait);

            // Biri beklenmeyen bir hatayla durursa sayaç sıfıra inmez; ötekiler de çıkmalı, yoksa tarama kilitlenirdi.
            while (Volatile.Read(ref open) > 0 && !loop.ShouldExitCurrentIteration)
            {
                cancellation.ThrowIfCancellationRequested();
                if (ReadNext(collector))
                {
                    wait.Reset();
                }
                else
                {
                    wait.SpinOnce();
                }
            }
        });
        return collectors;
    }

    /// <summary>Tek klasörü baştan sona okur: dosyaları ziyaretçiye, alt klasörleri listeye verir.</summary>
    private sealed class FolderReader<TCollector>(
        string folder, FileVisitor<TCollector> visit, TCollector collector, List<string>? children)
        : FileSystemEnumerator<bool>(folder, OneFolder)
    {
        protected override bool ShouldIncludeEntry(ref FileSystemEntry entry)
        {
            if (!entry.IsDirectory)
            {
                visit(ref entry, collector);
            }
            else if ((entry.Attributes & FileAttributes.ReparsePoint) == 0)
            {
                children?.Add(entry.ToFullPath());
            }

            // Hiçbir giriş "sonuç" sayılmaz; böylece tek MoveNext çağrısı bütün klasörü okur.
            return false;
        }

        protected override bool TransformEntry(ref FileSystemEntry entry) => true;
    }
}
