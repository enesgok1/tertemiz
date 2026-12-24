using Tertemiz.Core.Model;

namespace Tertemiz.Core.Files;

/// <summary>Kişisel dosyaların ortak kuralı: hep Geri Dönüşüm Kutusu'na gider ve hiçbir zaman kendiliğinden seçilmez.</summary>
internal static class PersonalFile
{
    public static Finding Describe(FindingCategory category, string keyPrefix, FileStamp stamp, DateTime lastActivity, string reason) => new()
    {
        Key = keyPrefix + stamp.Path.ToUpperInvariant(),
        Category = category,
        Title = Path.GetFileName(stamp.Path),
        Reason = reason,
        Location = stamp.Path,
        LastActivity = lastActivity,
        Risk = RiskLevel.Review,
        Targets = [Target(stamp)],
    };

    public static PathsTarget Target(FileStamp stamp) => new(
        [new ScopedPath(stamp.Path, Path.GetPathRoot(stamp.Path)!, stamp.Length) { Stamp = stamp }], RemovalMethod.RecycleBin);
}
