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
                && ReasonFor(entry, inFolder) is { } reason
                && !context.Inventory.IsReferenced(entry.Path)
                && FileStamp.Read(entry.Path) is { } stamp)
            {
                findings.Add(PersonalFile.Describe(
                    FindingCategory.OldDownloads, "indirilen:", stamp, entry.NewestUtc.ToLocalTime(), reason));
            }
        }
    }

    /// <summary>Dosya neden gereksiz sayılıyor? Kurulum, arşiv ya da disk görüntüsü değilse null.</summary>
    private static string? ReasonFor(WalkEntry entry, bool inFolder) => FileKinds.Of(entry.Name) switch
    {
        // Alt klasördeki exe, arşivden çıkarılmış bir programın parçası olabilir: tek başına silinirse program bozulur.
        FileKind.Installer when !inFolder || LooksLikeSetup(entry.Name) => "Kurulum dosyası. Programı kurduysan artık gerekmez.",
        FileKind.Archive when Directory.Exists(Path.ChangeExtension(entry.Path, null)) => "Arşiv dosyası. İçi yanındaki klasöre çıkarılmış.",
        FileKind.Archive => "Arşiv dosyası. İçindekileri çıkardıysan artık gerekmez.",
        FileKind.DiskImage => "Disk görüntüsü. Kurulumu bitirdiysen artık gerekmez.",
        _ => null,
    };

    private static bool LooksLikeSetup(string name) =>
        TextFold.Words(name).Exists(word => word is "setup" or "install" or "installer" or "kurulum" or "msi" or "msix");
}
