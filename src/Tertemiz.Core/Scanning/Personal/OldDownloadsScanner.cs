using Tertemiz.Core.Files;
using Tertemiz.Core.Model;
using Tertemiz.Core.Safety;
using Tertemiz.Core.Scanning.Cheats;
using Tertemiz.Core.Text;

namespace Tertemiz.Core.Scanning.Personal;

/// <summary>İndirilenler klasöründe unutulmuş kurulum, arşiv ve disk görüntüsü dosyaları.</summary>
public sealed class OldDownloadsScanner : IScanner
{
    private const long MinimumBytes = 1024 * 1024;

    private const string Archive = "İçinde başka dosyalar taşıyan sıkıştırılmış bir dosya (zip, rar gibi).";

    public string Activity => "İndirilenler klasörüne bakılıyor";

    public IEnumerable<Finding> Scan(ScanContext context, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(context);
        var findings = new List<Finding>();
        foreach (WalkEntry entry in DirectoryWalker.List(context.Paths.Downloads))
        {
            cancellation.ThrowIfCancellationRequested();
            if (!entry.IsDirectory)
            {
                Add(entry, inFolder: false);
            }
            else if (!entry.IsLink)
            {
                List<WalkEntry> children = [.. DirectoryWalker.List(entry.Path)];
                if (!children.Exists(CheatInspector.IsRepositoryMark))
                {
                    children.ForEach(child => Add(child, inFolder: true));
                }
            }
        }

        return findings;

        void Add(WalkEntry entry, bool inFolder)
        {
            if (!entry.IsDirectory && !entry.IsLink && !entry.IsCloudOnly && entry.Length >= MinimumBytes
                && entry.NewestUtc < context.NowUtc.AddDays(-context.Options.DownloadAgeDays)
                && Explain(entry, inFolder) is { } why
                && !context.Inventory.IsReferenced(entry.Path)
                && FileStamp.Read(entry.Path) is { } stamp)
            {
                findings.Add(PersonalFile.Describe(
                    FindingCategory.OldDownloads, "indirilen:", stamp, entry.NewestUtc.ToLocalTime(), why));
            }
        }
    }

    /// <summary>Dosya nedir, neden gereksiz sayılıyor? Kurulum, arşiv ya da disk görüntüsü değilse null.</summary>
    private static Explanation? Explain(WalkEntry entry, bool inFolder) => FileKinds.Of(entry.Name) switch
    {
        // Alt klasördeki exe, arşivden çıkarılmış bir programın parçası olabilir: tek başına silinirse program bozulur.
        FileKind.Installer when !inFolder || LooksLikeSetup(entry.Name) => new(
            "İndirdiğin bir kurulum dosyası. Çift tıklayınca program kurar.",
            "Uzun süredir duruyor. Programı kurduysan artık gerekmez.",
            "Kurduğun program çalışmaya devam eder. Yeniden kurmak istersen dosyayı tekrar indirmen gerekir."),
        FileKind.Archive when Directory.Exists(Path.ChangeExtension(entry.Path, null)) => new(
            Archive, "İçi yanındaki klasöre çıkarılmış, aynı dosyalar iki kez yer kaplıyor olabilir.", "Yanındaki klasör ve içindekiler yerinde kalır."),
        FileKind.Archive => new(
            Archive, "Uzun süredir duruyor. İçindekileri çıkardıysan artık gerekmez.", "İçindekileri çıkarmadıysan onlar da gider."),
        FileKind.DiskImage => new(
            "Bir diskin tek dosyada toplanmış kopyası. Çoğunlukla Windows ya da oyun kurmak için indirilir.",
            "Uzun süredir duruyor. Kurulumu bitirdiysen artık gerekmez.",
            "Kurduğun program ya da oyun çalışmaya devam eder. Yeniden gerekirse tekrar indirmen gerekir."),
        _ => null,
    };

    private static bool LooksLikeSetup(string name) =>
        TextFold.Words(name).Exists(word => word is "setup" or "install" or "installer" or "kurulum" or "msi" or "msix");
}
