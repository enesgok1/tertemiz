using Tertemiz.Core.Platform;
using Tertemiz.Core.Storage;

namespace Tertemiz.Core.Space;

/// <summary>Bir diskin bir günkü doluluğu.</summary>
/// <param name="TotalBytes">Diskin boyutu. Aynı harfle takılan başka bir disk bundan anlaşılır.</param>
internal sealed record DailyUsage(DateOnly Day, string Drive, long TotalBytes, long UsedBytes);

/// <summary>Bir diskin doluluğunun değişimi.</summary>
/// <param name="Days">Karşılaştırılan gün üzerinden geçen süre.</param>
/// <param name="Bytes">Dolduysa artı, boşaldıysa eksi.</param>
public sealed record UsageChange(int Days, long Bytes);

/// <summary>
/// Disklerin doluluğunu günde bir kez yazar: "son 30 günde ne kadar doldu" ancak böyle bilinir. Yalnızca bu bilgisayarda,
/// uygulamanın kendi klasöründe durur; sürücü harfi ve boyuttan başka bir şey tutmaz.
/// </summary>
public sealed class UsageLog(KnownPaths paths)
{
    /// <summary>Doluluk, en az bu kadar gün önceki en yakın kayıtla karşılaştırılır.</summary>
    internal const int ComparedDays = 30;

    private const int KeptDays = 100;

    private readonly string _path = Path.Combine(paths.AppHome, "doluluk.json");

    /// <summary>Günün ilk doluluğunu yazar; o gün için zaten kayıt varsa dokunmaz.</summary>
    public void Record(IReadOnlyList<DriveUsage> drives, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(drives);
        IReadOnlyList<DailyUsage> days = Read();
        DailyUsage[] added =
        [
            .. drives
                .Where(drive => !days.Any(day => day.Day == today && IsSameDrive(day, drive)))
                .Select(drive => new DailyUsage(today, drive.Name, drive.TotalBytes, drive.UsedBytes)),
        ];
        if (added.Length > 0)
        {
            // Bilgisayarın saati bir ara ileri alındıysa gelecekte kalan kayıtlar da atılır.
            JsonFile.Write(
                _path,
                [.. days.Where(day => day.Day > today.AddDays(-KeptDays) && day.Day <= today), .. added],
                CoreJson.Readable.IReadOnlyListDailyUsage);
        }
    }

    /// <summary>Diskin doluluğu ne kadar değişti? En az bir gün önceki bir kayıt yoksa null.</summary>
    public UsageChange? FindChange(DriveUsage drive, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(drive);
        DailyUsage[] days = [.. Read().Where(day => day.Day < today && IsSameDrive(day, drive)).OrderBy(day => day.Day)];
        return (days.LastOrDefault(day => day.Day <= today.AddDays(-ComparedDays)) ?? days.FirstOrDefault()) is { } before
            ? new UsageChange(today.DayNumber - before.Day.DayNumber, drive.UsedBytes - before.UsedBytes)
            : null;
    }

    private IReadOnlyList<DailyUsage> Read() => JsonFile.Read(_path, CoreJson.Readable.IReadOnlyListDailyUsage) ?? [];

    private static bool IsSameDrive(DailyUsage day, DriveUsage drive) =>
        day.TotalBytes == drive.TotalBytes && day.Drive.Equals(drive.Name, StringComparison.OrdinalIgnoreCase);
}
