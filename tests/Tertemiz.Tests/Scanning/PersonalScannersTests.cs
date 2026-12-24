using Tertemiz.Core.Inventory;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Scanning;
using Tertemiz.Core.Scanning.Personal;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Scanning;

public sealed class PersonalScannersTests : IDisposable
{
    private const int Megabyte = 1024 * 1024;

    private readonly Sandbox _pc = new();

    public void Dispose() => _pc.Dispose();

    private string Download(string path, int size = Megabyte, double ageDays = 60) =>
        Sandbox.File(Path.Combine(_pc.Paths.Downloads, path), size, ageDays);

    private IReadOnlyList<Finding> Scan(InventorySources? sources = null, ScanOptions? options = null) =>
        Scans.Run(new OldDownloadsScanner(), _pc, sources, options);

    [Fact]
    public void Eski_kurulum_arşiv_ve_disk_görüntüsü_işaretsiz_önerilir()
    {
        Download("ChromeSetup.exe");
        Download("fotoğraflar.zip");
        Download("linux.iso");

        IReadOnlyList<Finding> findings = Scan();

        Assert.Equal(["ChromeSetup.exe", "fotoğraflar.zip", "linux.iso"], findings.Select(finding => finding.Title).Order());
        Assert.All(findings, finding =>
        {
            Assert.Equal(FindingCategory.OldDownloads, finding.Category);
            Assert.Equal(RemovalMethod.RecycleBin, finding.Method);
            Assert.Equal(RiskLevel.Review, finding.Risk);
            Assert.False(finding.Recommended);
        });
    }

    [Fact]
    public void Yeni_küçük_ve_başka_türden_dosyalar_önerilmez()
    {
        Download("yeni.exe", ageDays: 5);
        Download("küçük.zip", size: 1000);
        Download("ödev.docx");
        Download("tatil.mp4");

        Assert.Empty(Scan());
    }

    [Fact]
    public void Yaş_sınırı_ayardan_gelir()
    {
        Download("orta.exe", ageDays: 60);

        Assert.Empty(Scan(options: new ScanOptions { DownloadAgeDays = 90 }));
    }

    [Fact]
    public void Kullanılan_taşınabilir_program_önerilmez()
    {
        string tool = Download("rufus.exe");
        Sandbox.Shortcut(Path.Combine(_pc.Paths.Desktop, "Rufus.lnk"), tool);

        Assert.Empty(Scan());
    }

    [Fact]
    public void Çalışan_program_önerilmez()
    {
        string tool = Download("arac.exe");

        Assert.Empty(Scan(new InventorySources { Processes = new RunningProcesses(["arac"], [tool]) }));
    }

    [Fact]
    public void Alt_klasördeki_programın_parçası_önerilmez_kurulum_dosyası_önerilir()
    {
        Download(@"Taşınabilir\program.exe");
        Download(@"Sürücü\Setup.exe");

        Assert.Equal("Setup.exe", Assert.Single(Scan()).Title);
    }

    [Fact]
    public void Arşivin_açılmış_hali_yanındaysa_söylenir()
    {
        Download("müzik.zip");
        Sandbox.File(Path.Combine(_pc.Paths.Downloads, "müzik", "şarkı.mp3"));

        Assert.Contains("yanındaki klasöre çıkarılmış", Assert.Single(Scan()).Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Geri_Dönüşüm_Kutusu_doluysa_kalıcı_silineceği_söylenerek_önerilir()
    {
        Finding finding = Assert.Single(Scans.Run(new RecycleBinScanner(() => (5L * Megabyte, 1234)), _pc));

        Assert.Equal(5 * Megabyte, finding.Size);
        Assert.Equal(RemovalMethod.Permanent, finding.Method);
        Assert.False(finding.Recommended);
        Assert.NotNull(finding.Warning);
        Assert.Contains("1.234 öğe", finding.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Boş_kutu_önerilmez() => Assert.Empty(Scans.Run(new RecycleBinScanner(() => (0, 0)), _pc));

    [Fact]
    public void Her_başlığın_açıklaması_vardır()
    {
        foreach (FindingCategory category in Enum.GetValues<FindingCategory>())
        {
            Assert.NotEmpty(CategoryInfo.For(category).Description);
        }
    }
}
