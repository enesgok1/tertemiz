namespace Tertemiz.Core.Model;

/// <summary>Sonuç başlıklarının kullanıcıya görünen adı ve açıklaması.</summary>
public sealed record CategoryInfo(FindingCategory Category, string Title, string Description)
{
    public static IReadOnlyList<CategoryInfo> All { get; } =
    [
        new(FindingCategory.Cheats, "Hile kalıntıları",
            "Oyun hileleri, hile yüklemeye yarayan araçlar ve bunların geride bıraktıkları."),
        new(FindingCategory.Leftovers, "Eski program ve oyun kalıntıları",
            "Kaldırılmış programların arkasında bıraktığı klasörler."),
        new(FindingCategory.BrokenEntries, "Bozuk kısayollar ve kayıtlar",
            "Artık var olmayan bir programı açmaya çalışan simgeler ve Windows ayarları."),
        new(FindingCategory.SystemJunk, "Windows geçici dosyaları",
            "İşi bitmiş geçici dosyalar, hata raporları ve güncelleme artıkları."),
        new(FindingCategory.BrowserCache, "Tarayıcı önbellekleri",
            "Sitelerin yeniden indirilebilen kopyaları. Şifrelere, geçmişe ve açık oturumlara dokunulmaz."),
        new(FindingCategory.AppCache, "Program ve oyun önbellekleri",
            "Steam, Discord gibi programların yeniden oluşturabildiği dosyalar."),
        new(FindingCategory.ShaderCache, "Ekran kartı önbelleği",
            "Oyunların görüntüyü hızlı çizmek için hazırladığı dosyalar. Silinirse oyunlar ilk açılışta kısa süre takılabilir."),
        new(FindingCategory.DeveloperCache, "Yazılım geliştirme önbellekleri",
            "Program yazmaya yarayan araçların indirdiği dosyalar. Gerekince internetten yeniden iner."),
        new(FindingCategory.OldDownloads, "Eski kurulum dosyaları",
            "İndirilenler klasöründe uzun süredir duran kurulum ve sıkıştırılmış dosyalar."),
        new(FindingCategory.RecycleBin, "Geri Dönüşüm Kutusu",
            "Daha önce sildiğin ama hâlâ yer kaplayan dosyalar."),
        new(FindingCategory.LargeFiles, "Büyük dosyalar",
            "Disklerinde en çok yer kaplayan dosyalar."),
        new(FindingCategory.Duplicates, "Kopya dosyalar",
            "İçeriği birebir aynı olan dosyalar."),
    ];

    public static CategoryInfo For(FindingCategory category) => All.First(info => info.Category == category);
}
