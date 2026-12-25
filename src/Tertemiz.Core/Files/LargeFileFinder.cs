using System.IO.Enumeration;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;

namespace Tertemiz.Core.Files;

/// <summary>Çok yer kaplayan bir dosya.</summary>
/// <param name="KeepReason">Doluysa dosya bilgi için gösterilir, silmeye seçilemez.</param>
public sealed record LargeFile(FileStamp Stamp, DateTime LastActivity, FileKind Kind, string? KeepReason)
{
    public string Path => Stamp.Path;

    public long Size => Stamp.Length;

    /// <summary>Kullanıcı seçince temizlik listesine girecek öneri.</summary>
    public Finding ToFinding() =>
        PersonalFile.Describe(FindingCategory.LargeFiles, "buyuk:", Stamp, LastActivity, new Explanation(
            "Çok yer kaplayan bir dosya.", "Büyük dosyalar sayfasında sen seçtin.", "Dosya gider, bu dosyayı kullanan bir program varsa artık bulamaz."));
}

/// <summary>Disklerdeki en büyük dosyaları bulur. Dosyaların içini okumaz.</summary>
public sealed class LargeFileFinder(KnownPaths paths, FileScope scope)
{
    /// <summary>Listede gösterilecek en çok dosya.</summary>
    public const int Limit = 500;

    private const string Activity = "Büyük dosyalar aranıyor";

    public IReadOnlyList<LargeFile> Find(
        long minimumBytes, IProgress<SearchProgress>? progress = null, CancellationToken cancellation = default)
    {
        var ticker = new FileTicker(progress, Activity);
        IEnumerable<(string Path, long Length, DateTime NewestUtc)> found = FolderCrawler.Crawl<List<(string, long, DateTime)>>(
            paths.FixedDrives,
            recurse: true,
            scope.CanEnter,
            (ref FileSystemEntry entry, List<(string, long, DateTime)> files) =>
            {
                ticker.Tick();
                if (entry.Length >= minimumBytes && !DirectoryWalker.IsCloudOnly(entry.Attributes))
                {
                    files.Add((entry.ToFullPath(), entry.Length, DirectoryWalker.NewestTimeUtc(ref entry)));
                }
            },
            cancellation).SelectMany(files => files);

        return
        [
            .. from file in found.OrderByDescending(file => file.Length).Take(Limit)
               let stamp = FileStamp.Read(file.Path)
               where stamp is not null
               select new LargeFile(stamp, file.NewestUtc.ToLocalTime(), FileKinds.Of(file.Path), scope.KeepReason(file.Path)),
        ];
    }
}
