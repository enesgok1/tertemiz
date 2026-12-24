using Tertemiz.App.Mvvm;
using Tertemiz.Core.Cleaning;
using Tertemiz.Core.Model;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

/// <summary>Geçmişteki bir temizlikte kaldırılan tek şey.</summary>
/// <param name="Details">Türü ve nasıl kaldırıldığı.</param>
/// <param name="Size">Kayıt defteri kaydı gibi yer kaplamayan bir şeyse null.</param>
public sealed record PastItem(string Title, string Details, string? Size);

/// <summary>Geçmişteki bir temizlik; açılınca dökümü görünür.</summary>
public sealed class PastCleanupRow : Observable
{
    /// <summary>Kopya temizliğinde yüzlerce dosya silinebilir; en büyükleri yeter.</summary>
    private const int ItemLimit = 20;

    public PastCleanupRow(PastCleanup cleanup)
    {
        ArgumentNullException.ThrowIfNull(cleanup);
        Title = Format.DateAndTime(cleanup.CompletedAt);
        string?[] details =
        [
            $"{Format.Number(cleanup.Items.Count)} öğe",
            Amount(RemovalMethod.Permanent, "boşaldı"),
            Amount(RemovalMethod.Quarantine, "karantinaya alındı"),
            Amount(RemovalMethod.RecycleBin, "Geri Dönüşüm Kutusu'na taşındı"),
        ];
        Details = string.Join(" · ", details.OfType<string>());
        Items =
        [
            .. cleanup.Items.OrderByDescending(item => item.Bytes).Take(ItemLimit).Select(item => new PastItem(
                item.Title,
                $"{CategoryInfo.For(item.Category).Title} · {Describe(item.Method)}",
                item.Bytes == 0 ? null : Format.Size(item.Bytes))),
        ];
        MoreText = cleanup.Items.Count > ItemLimit ? $"{Format.Number(cleanup.Items.Count - ItemLimit)} öğe daha" : null;

        string? Amount(RemovalMethod method, string verb) =>
            cleanup.BytesFor(method) is > 0 and long bytes ? $"{Format.Size(bytes)} {verb}" : null;
    }

    /// <summary>Tarihi ve saati.</summary>
    public string Title { get; }

    /// <summary>"2 öğe · 3 GB boşaldı · 8 KB karantinaya alındı" gibi.</summary>
    public string Details { get; }

    /// <summary>En büyüğü başta.</summary>
    public IReadOnlyList<PastItem> Items { get; }

    public string? MoreText { get; }

    public bool IsExpanded
    {
        get;
        set => Set(ref field, value);
    }

    private static string Describe(RemovalMethod method) => method switch
    {
        RemovalMethod.Quarantine => "karantinaya alındı",
        RemovalMethod.RecycleBin => "Geri Dönüşüm Kutusu'na taşındı",
        _ => "kalıcı silindi",
    };
}
