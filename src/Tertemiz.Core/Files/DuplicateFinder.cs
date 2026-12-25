using System.Buffers;
using System.Collections.Concurrent;
using System.IO.Enumeration;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;

namespace Tertemiz.Core.Files;

/// <summary>Birebir aynı içeriğe sahip dosyalardan biri.</summary>
/// <param name="InProject">Bir projenin ya da kurulumsuz programın parçası: silinirse bütünü bozulabilir, kendiliğinden seçilmez.</param>
public sealed record DuplicateFile(FileStamp Stamp, DateTime LastActivity, bool InProject);

/// <summary>İçeriği birebir aynı dosyalar. En başta saklanması önerilen kopya durur.</summary>
public sealed record DuplicateGroup(IReadOnlyList<DuplicateFile> Files)
{
    public long FileSize => Files[0].Stamp.Length;

    /// <summary>Tek kopya bırakılırsa boşalacak yer.</summary>
    public long WastedBytes => FileSize * (Files.Count - 1);

    /// <summary>"Fazla kopyaları seç" düğmesinin işaretlediği dosyalar: saklanacak kopya ve projedekiler hariç.</summary>
    public IReadOnlyList<DuplicateFile> Extras => [.. Files.Where(file => !file.InProject).Skip(1)];

    /// <summary>Seçilen kopyaları temizlik listesine çevirir. En az bir kopya seçilmemiş olmalı.</summary>
    public IReadOnlyList<Finding> ToFindings(IReadOnlyCollection<DuplicateFile> selected)
    {
        FileStamp[] surviving = [.. Files.Except(selected).Select(file => file.Stamp)];
        if (surviving.Length == 0)
        {
            throw new ArgumentException("Bütün kopyalar seçilemez, en az biri kalmalı.", nameof(selected));
        }

        return
        [
            .. selected.Select(file => PersonalFile.Describe(
                FindingCategory.Duplicates, "kopya:", file.Stamp, file.LastActivity, new Explanation(
                    "Başka bir dosyanın birebir aynısı.", "Aynısı burada kalıyor: " + surviving[0].Path, "Yalnızca bu kopya gider, öteki yerinde kalır.")) with
            {
                Targets = [PersonalFile.Target(file.Stamp) with { SurvivingCopies = surviving }],
            }),
        ];
    }
}

/// <summary>
/// İçeriği birebir aynı dosyaları bulur. Sırayla boyutlarını, başlarını, sonlarını ve en son bütün içeriklerini
/// karşılaştırır; böylece yalnızca gerçekten kopya olabilecek dosyalar baştan sona okunur.
/// </summary>
public sealed partial class DuplicateFinder(KnownPaths paths, FileScope scope)
{
    /// <summary>Bundan küçük kopyaların kazandıracağı yer uğraşmaya değmez.</summary>
    public const long SmallestMinimum = 1024 * 1024;

    private const int SampleBytes = 64 * 1024;
    private const int ReadBytes = 1024 * 1024;

    private const string Counting = "Dosyalar sayılıyor";
    private const string Sampling = "Aynı boyuttaki dosyalara bakılıyor";
    private const string Comparing = "İçerikler karşılaştırılıyor";

    [GeneratedRegex(@"( ?\(\d{1,2}\)|[-_ ](kopya|copy)( ?\(\d{1,2}\))?)$|^(copy of|kopyası) ", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CopyMark { get; }

    /// <summary>Kullanıcı klasör seçmediyse aranan yerler: kişisel klasörler ve Windows'un kurulu olmadığı diskler.</summary>
    public static IReadOnlyList<string> DefaultFolders(KnownPaths paths) =>
    [
        .. new[] { paths.Desktop, paths.Documents, paths.Downloads, paths.Pictures, paths.Videos, paths.Music }
            .Concat(paths.FixedDrives.Where(drive => drive != paths.SystemDrive))
            .Where(Directory.Exists),
    ];

    /// <param name="minimumBytes">Bundan küçük dosyalara bakılmaz; en az <see cref="SmallestMinimum"/>.</param>
    public IReadOnlyList<DuplicateGroup> Find(
        IReadOnlyList<string> folders,
        long minimumBytes = SmallestMinimum,
        IProgress<SearchProgress>? progress = null,
        CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(folders);
        ArgumentOutOfRangeException.ThrowIfLessThan(minimumBytes, SmallestMinimum);
        var ticker = new FileTicker(progress, Counting);

        List<Candidate> files = SameKey(List(folders, minimumBytes, ticker, cancellation), file => file.Length);
        files = SameKey(Sample(files, atEnd: false, ticker, progress, cancellation), file => (file.Length, file.Fingerprint));
        files = SameKey(Sample(files, atEnd: true, ticker, progress, cancellation), file => (file.Length, file.Fingerprint));
        files = Read(files, ticker, progress, cancellation);

        var projects = new ProjectFolders(paths);
        return
        [
            .. files.GroupBy(file => (file.Length, file.Fingerprint))
                // Aynı dosyanın ikinci adı (hard link) kopya değildir, silinmesi yer açmaz.
                .Select(group => group.DistinctBy(file => (object?)FileHandle.GetFileId(file.Path) ?? file.Path).ToList())
                .Where(group => group.Count > 1)
                .Select(group => new DuplicateGroup(Order(group, projects)))
                .OrderByDescending(group => group.WastedBytes),
        ];
    }

    private List<Candidate> List(
        IReadOnlyList<string> folders, long minimumBytes, FileTicker ticker, CancellationToken cancellation)
    {
        // İç içe verilen klasörler iki kez gezilmesin.
        string[] roots =
        [
            .. folders.Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(folder => !folders.Any(other =>
                    !other.Equals(folder, StringComparison.OrdinalIgnoreCase) && PathGuard.IsSameOrInside(folder, other))),
        ];
        return
        [
            .. FolderCrawler.Crawl<List<Candidate>>(
                roots,
                recurse: true,
                folder => scope.CanEnter(folder) && !scope.IsProgramData(folder),
                (ref FileSystemEntry entry, List<Candidate> found) =>
                {
                    ticker.Tick();
                    // Yalnızca bulutta duran dosya okunursa indirilir, o yüzden hiç açılmaz.
                    if (entry.Length >= minimumBytes && (entry.Attributes & FileAttributes.ReparsePoint) == 0
                        && !DirectoryWalker.IsCloudOnly(entry.Attributes))
                    {
                        found.Add(new Candidate(entry.ToFullPath(), entry.Length));
                    }
                },
                cancellation).SelectMany(found => found),
        ];
    }

    /// <summary>Anahtarı en az bir dosyayla daha aynı olanlar. Yol sırasıyla döner: plakalı disk daha az gidip gelir.</summary>
    private static List<Candidate> SameKey<TKey>(IEnumerable<Candidate> files, Func<Candidate, TKey> key) =>
        [.. files.GroupBy(key).Where(group => group.Skip(1).Any()).SelectMany(group => group).OrderBy(file => file.Path, StringComparer.OrdinalIgnoreCase)];

    /// <summary>Dosyaların yalnızca başını ya da sonunu okur. Farklı videolar aynı boyutta olsa da burada ayrılır.</summary>
    private static List<Candidate> Sample(
        List<Candidate> files, bool atEnd, FileTicker ticker, IProgress<SearchProgress>? progress, CancellationToken cancellation)
    {
        var result = new ConcurrentBag<Candidate>();
        int done = 0;
        Parallel.ForEach(
            files,
            new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = cancellation },
            file =>
            {
                if ((file.Stamp ?? FileStamp.Read(file.Path)) is { } stamp && stamp.Length == file.Length
                    && SampleHash(file.Path, atEnd ? stamp.Length - SampleBytes : 0) is { } hash)
                {
                    result.Add(file with { Stamp = stamp, Fingerprint = file.Fingerprint + hash });
                }

                int count = Interlocked.Increment(ref done);
                if (count % 64 == 0)
                {
                    progress?.Report(new SearchProgress(Sampling, (double)count / files.Count, ticker.Files));
                }
            });
        return [.. result];
    }

    private static string? SampleHash(string path, long offset)
    {
        byte[] buffer = ArrayPool<byte>.Shared.Rent(SampleBytes);
        try
        {
            using SafeFileHandle file = Open(path, FileOptions.RandomAccess);
            int count = RandomAccess.Read(file, buffer.AsSpan(0, SampleBytes), offset);
            return Convert.ToHexString(SHA256.HashData(buffer.AsSpan(0, count)));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Açılamayan dosya karşılaştırılamaz; kopya diye de önerilmez.
            return null;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>Kalan adayları baştan sona okur. Her diskten aynı anda tek dosya okunur; yavaş diskler boğulmasın.</summary>
    private static List<Candidate> Read(
        List<Candidate> files, FileTicker ticker, IProgress<SearchProgress>? progress, CancellationToken cancellation)
    {
        long total = files.Sum(file => file.Length);
        long read = 0;
        var result = new ConcurrentBag<Candidate>();
        void Advance(int bytes)
        {
            cancellation.ThrowIfCancellationRequested();
            long done = Interlocked.Add(ref read, bytes);
            const long ReportEvery = 32L * ReadBytes;
            if (done / ReportEvery != (done - bytes) / ReportEvery)
            {
                progress?.Report(new SearchProgress(Comparing, (double)done / total, ticker.Files));
            }
        }

        Parallel.ForEach(
            files.GroupBy(file => Path.GetPathRoot(file.Path), StringComparer.OrdinalIgnoreCase),
            new ParallelOptions { CancellationToken = cancellation },
            drive =>
            {
                foreach (Candidate file in drive)
                {
                    // Okurken değişen dosya elenir: karşılaştırma eski haline ait olurdu.
                    if (FullHash(file.Path, Advance) is { } hash && file.Stamp!.IsUnchanged())
                    {
                        result.Add(file with { Fingerprint = hash });
                    }
                }
            });
        return [.. result];
    }

    private static string? FullHash(string path, Action<int> advance)
    {
        byte[] buffer = ArrayPool<byte>.Shared.Rent(ReadBytes);
        try
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            using SafeFileHandle file = Open(path, FileOptions.SequentialScan);
            long position = 0;
            while (RandomAccess.Read(file, buffer.AsSpan(0, ReadBytes), position) is > 0 and int count)
            {
                hash.AppendData(buffer, 0, count);
                position += count;
                advance(count);
            }

            return Convert.ToHexString(hash.GetHashAndReset());
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static SafeFileHandle Open(string path, FileOptions options) =>
        File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, options);

    /// <summary>Saklanmaya en uygun kopyayı başa alır; projelerdeki kopyalar sona gelir.</summary>
    private List<DuplicateFile> Order(List<Candidate> group, ProjectFolders projects) =>
    [
        .. group.Select(file => new DuplicateFile(file.Stamp!, LastActivity(file.Path), projects.Contain(file.Path)))
            .OrderBy(file => file.InProject)
            .ThenBy(file => Untidiness(file.Stamp.Path))
            .ThenBy(file => file.LastActivity)
            .ThenBy(file => file.Stamp.Path.Length)
            .ThenBy(file => file.Stamp.Path, StringComparer.OrdinalIgnoreCase),
    ];

    private static DateTime LastActivity(string path) => DirectoryWalker.NewestTimeUtc(new FileInfo(path)).ToLocalTime();

    /// <summary>"Bu dosya fazlalık mı?" puanı: İndirilenler'deki, adında "(1)" ya da "Kopya" geçen, masaüstünde duran.</summary>
    private int Untidiness(string path)
    {
        int score = 0;
        if (PathGuard.IsSameOrInside(path, paths.Downloads))
        {
            score += 4;
        }

        if (CopyMark.IsMatch(Path.GetFileNameWithoutExtension(path)))
        {
            score += 2;
        }

        if (PathGuard.IsSameOrInside(path, paths.Desktop))
        {
            score++;
        }

        return score;
    }

    private sealed record Candidate(string Path, long Length)
    {
        public FileStamp? Stamp { get; init; }

        /// <summary>Önce başın ve sonun, son aşamada bütün içeriğin özeti.</summary>
        public string? Fingerprint { get; init; }
    }
}
