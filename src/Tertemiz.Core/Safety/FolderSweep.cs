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

    /// <summary>Tarif tek bir dosyayı da gösterebilir (ör. C:\Windows\MEMORY.DMP). Uymuyorsa ya da yoksa null.</summary>
    internal FileInfo? SingleFile(DateTime cutoffUtc)
    {
        var file = new FileInfo(Root);
        return file.Exists && Matches(file.Name, DirectoryWalker.NewestTimeUtc(file), file.Attributes, cutoffUtc) ? file : null;
    }

    /// <summary>Silinecek dosyaları ölçer. Hiçbir şeyi değiştirmez.</summary>
    public FolderMeasure Measure(DateTime nowUtc, CancellationToken cancellation = default)
    {
        DateTime cutoff = CutoffUtc(nowUtc);
        if (!Directory.Exists(Root))
        {
            return SingleFile(cutoff) is { } file
                ? new FolderMeasure(file.Length, 1, DirectoryWalker.NewestTimeUtc(file).ToLocalTime())
                : FolderMeasure.Empty;
        }

        return DirectoryWalker.Measure(
            Root, Recurse, (name, newestUtc, attributes) => Matches(name, newestUtc, attributes, cutoff), cancellation);
    }
}
