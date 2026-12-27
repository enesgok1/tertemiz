using Tertemiz.App.Controls;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Model;
using Tertemiz.Core.Scanning;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

/// <summary>Yalnızca hile kalıntılarını arar. Sayfa ilk açıldığında arama kendiliğinden başlar.</summary>
public sealed class CheatsPageModel(IComputer computer, Prompts prompts, CleanupFlow flow)
    : ScanPageModel(PageKind.Cheats, CategoryInfo.For(FindingCategory.Cheats).Title, Glyphs.Bug, computer, prompts, flow)
{
    /// <summary>Durdurulan ya da hata veren arama, pencere her öne geldiğinde yeniden başlamasın.</summary>
    private bool _hasStarted;

    public override string ReadyTitle => "Hile kalıntılarını bulalım";

    public override string ReadyText =>
        "Oyun hileleri, hile yüklemeye yarayan araçlar ve bunların geride bıraktıkları aranır. Sen onaylamadan hiçbir şey silinmez.";

    public override string ScanText => "Hileleri ara";

    public override string CleanTitle => FailureNotice is null ? "Hile kalıntısı bulunamadı" : "Arama tamamlanamadı";

    public override string CleanText => FailureNotice is null
        ? "Bilinen hileler ve hileye benzeyen dosyalar arandı. Adı değiştirilmiş bir hile gözden kaçmış olabilir."
        : "Hile kalıntısı olup olmadığı bilinmiyor.";

    public override async Task ShowAsync()
    {
        if (_hasStarted)
        {
            await RefreshOpenProgramsAsync();
            return;
        }

        _hasStarted = true;
        await ScanAsync();
    }

    protected override Task<ScanResult> FindAsync(IProgress<ScanProgress> progress, CancellationToken cancellation) =>
        Computer.FindCheatsAsync(progress, cancellation);

    /// <summary>Hileler az yer kaplar; burada önemli olan boyutları değil, kaç tane oldukları.</summary>
    protected override (string Total, string Summary) Describe(int count, long bytes) =>
        ($"{Format.Number(count)} öğe", "Hile kalıntısı ya da hileye benzeyen dosya" + (bytes == 0 ? "" : $", toplam {Format.Size(bytes)}"));
}
