using Tertemiz.Core.Model;

namespace Tertemiz.Core.Files;

/// <summary>Bir dosyanın ne olduğu, neden önerildiği ve silinince ne olacağı.</summary>
internal sealed record Explanation(string About, string Reason, string Effect);

/// <summary>Kişisel dosyaların ortak kuralı: hep Geri Dönüşüm Kutusu'na gider ve hiçbir zaman kendiliğinden seçilmez.</summary>
internal static class PersonalFile
{
    public static Finding Describe(FindingCategory category, string keyPrefix, FileStamp stamp, DateTime lastActivity, Explanation why) => new()
    {
        Key = keyPrefix + stamp.Path.ToUpperInvariant(),
        Category = category,
        Title = Path.GetFileName(stamp.Path),
        About = why.About,
        Reason = why.Reason,
        Effect = why.Effect,
        Location = stamp.Path,
        LastActivity = lastActivity,
        Risk = RiskLevel.Review,
        Targets = [Target(stamp)],
    };

    public static PathsTarget Target(FileStamp stamp) => new(
        [new ScopedPath(stamp.Path, Path.GetPathRoot(stamp.Path)!, stamp.Length) { Stamp = stamp }], RemovalMethod.RecycleBin);
}
