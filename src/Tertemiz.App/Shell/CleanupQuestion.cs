using Tertemiz.App.Controls;
using Tertemiz.Core.Cleaning;
using Tertemiz.Core.Model;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Shell;

/// <summary>Onay ekranındaki bir bölüm: sonu aynı olan öğeler ("Karantinaya alınacak" gibi).</summary>
/// <param name="Detail">Vazgeçilirse geri dönüşü var mı?</param>
/// <param name="Names">İlk birkaç öğenin adı ve kalanların sayısı.</param>
public sealed record PlanPart(string Icon, Tone Tone, string Title, string Detail, string Size, string Names);

/// <summary>Silmeden önce sorulan soru: ne silinecek, nereye gidecek, geri alınabilir mi?</summary>
public sealed class CleanupQuestion
{
    private const int ShownNames = 5;

    private CleanupQuestion(string title, string total, IReadOnlyList<PlanPart> parts, IReadOnlyList<string> warnings)
    {
        Title = title;
        Total = total;
        Parts = parts;
        Warnings = warnings;
    }

    public string Title { get; }

    public string Total { get; }

    public IReadOnlyList<PlanPart> Parts { get; }

    /// <summary>Öğelerin kendi uyarıları, ör. "Oyun kaydı içeriyor".</summary>
    public IReadOnlyList<string> Warnings { get; }

    /// <param name="quarantineDays">Karantinanın süresi; 0 ise sınırsız.</param>
    public static CleanupQuestion Create(CleanupPlan plan, int quarantineDays)
    {
        ArgumentNullException.ThrowIfNull(plan);
        Finding[] bin = [.. plan.Items.Where(item => item.Category == FindingCategory.RecycleBin)];
        PlanPart?[] parts =
        [
            Part(bin, Glyphs.Bin, Tone.Warn, "Geri Dönüşüm Kutusu boşaltılacak", "İçindeki dosyalar artık geri getirilemez."),
            Part(
                plan.TooBigForBin,
                Glyphs.Warning,
                Tone.Danger,
                "Kalıcı silinecek",
                "Geri Dönüşüm Kutusu'na sığmıyorlar. Sildikten sonra geri getiremezsin."),
            Part(
                [.. plan.For(RemovalMethod.Permanent).Except(bin).Except(plan.TooBigForBin)],
                Glyphs.Broom,
                Tone.Neutral,
                "Önbellek ve geçici dosyalar silinecek",
                "Programlar gerekince bunları yeniden oluşturur."),
            Part(
                plan.For(RemovalMethod.Quarantine),
                Glyphs.Shield,
                Tone.Good,
                "Karantinaya alınacak",
                quarantineDays == 0 ? "Sen silene kadar geri yükleyebilirsin." : $"{quarantineDays} gün boyunca geri yükleyebilirsin."),
            Part(
                plan.For(RemovalMethod.RecycleBin),
                Glyphs.Bin,
                Tone.Good,
                "Geri Dönüşüm Kutusu'na gidecek",
                "Vazgeçersen kutudan geri alabilirsin."),
        ];

        return new CleanupQuestion(
            $"{Format.Number(plan.Items.Count)} öğe silinsin mi?",
            Format.Size(plan.Items.Sum(item => item.Size)),
            [.. parts.OfType<PlanPart>()],
            [.. plan.Items.Where(item => item.Warning is not null).Select(item => $"{item.Title}: {item.Warning}")]);
    }

    private static PlanPart? Part(IReadOnlyList<Finding> items, string icon, Tone tone, string title, string detail) => items.Count == 0
        ? null
        : new PlanPart(
            icon,
            tone,
            title,
            detail,
            Format.Size(items.Sum(item => item.Size)),
            string.Join(", ", items.Take(ShownNames).Select(item => item.Title))
                + (items.Count > ShownNames ? $" ve {Format.Number(items.Count - ShownNames)} öğe daha" : ""));
}
