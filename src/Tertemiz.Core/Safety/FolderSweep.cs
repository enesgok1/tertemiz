using System.IO.Enumeration;

namespace Tertemiz.Core.Safety;

/// <summary>
/// "Şu klasörün içindeki şu dosyaları temizle" tarifi. Ölçme ve silme aynı süzgeci kullanır,
/// böylece ekranda görünen boyut ile silinen dosyalar birbirini tutar.
/// </summary>
public sealed record FolderSweep(string Root)
{
    /// <summary>Dosya adı kalıbı (ör. "*.log"). Boşsa bütün dosyalar.</summary>
    public string? Pattern { get; init; }

    /// <summary>Bu süreden daha yeni dosyalara dokunulmaz.</summary>
    public TimeSpan MinimumAge { get; init; } = TimeSpan.Zero;

    /// <summary>Alt klasörlere girilsin mi?</summary>
    public bool Recurse { get; init; } = true;

    /// <summary>Boş kalan alt klasörler de kaldırılsın mı? Kalıp verilmişse klasör düzenine dokunulmaz.</summary>
    internal bool RemovesFolders => Recurse && Pattern is null;

    internal DateTime CutoffUtc(DateTime nowUtc) => MinimumAge <= TimeSpan.Zero ? DateTime.MaxValue : nowUtc - MinimumAge;

    internal bool Matches(ReadOnlySpan<char> fileName, DateTime newestUtc, FileAttributes attributes, DateTime cutoffUtc) =>
        newestUtc < cutoffUtc
        && !DirectoryWalker.IsCloudOnly(attributes)
        && (Pattern is null || FileSystemName.MatchesSimpleExpression(Pattern, fileName));

    /// <summary>Silinecek dosyaları ölçer. Hiçbir şeyi değiştirmez.</summary>
    public FolderMeasure Measure(DateTime nowUtc, CancellationToken cancellation = default)
    {
        DateTime cutoff = CutoffUtc(nowUtc);
        if (!Directory.Exists(Root))
        {
            // Tarif tek bir dosyayı da gösterebilir (ör. C:\Windows\MEMORY.DMP).
            var file = new FileInfo(Root);
            return file.Exists
                ? new FolderMeasure(file.Length, 1, file.LastWriteTime)
                : FolderMeasure.Empty;
        }

        long bytes = 0;
        int files = 0;
        DateTime newest = DateTime.MinValue;
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = Recurse,
            IgnoreInaccessible = true,
            AttributesToSkip = 0,
        };

        try
        {
            var matching = new FileSystemEnumerable<(long Length, DateTime Newest)>(
                Root,
                static (ref FileSystemEntry entry) => (entry.Length, DirectoryWalker.NewestTimeUtc(ref entry)),
                options)
            {
                ShouldIncludePredicate = (ref FileSystemEntry entry) =>
                    !entry.IsDirectory
                    && Matches(entry.FileName, DirectoryWalker.NewestTimeUtc(ref entry), entry.Attributes, cutoff),
                ShouldRecursePredicate = static (ref FileSystemEntry entry) =>
                    (entry.Attributes & FileAttributes.ReparsePoint) == 0,
            };

            foreach ((long length, DateTime time) in matching)
            {
                if ((files & 0x3FF) == 0)
                {
                    cancellation.ThrowIfCancellationRequested();
                }

                bytes += length;
                files++;
                if (time > newest)
                {
                    newest = time;
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Klasör tarama sırasında silindi ya da okunamıyor: ölçülen kadarı gösterilir.
        }

        return new FolderMeasure(bytes, files, files == 0 ? null : newest.ToLocalTime());
    }
}
