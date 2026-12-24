using Tertemiz.App.Pages;
using Tertemiz.Core.Model;
using Tertemiz.Core.Scanning;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Services;

/// <summary>
/// Hatırlatma: pencere açmadan tarar, söylemeye değer bir şey bulursa haber verir. Hiçbir şeyi silmez.
/// Oyun ya da film açıkken ne tarar ne haber verir, bitmesini bekler.
/// </summary>
internal sealed class Reminder(IComputer computer, INotifier notifier)
{
    /// <summary>Bundan az gereksiz dosya için kullanıcı rahatsız edilmez.</summary>
    internal const long WorthMentioning = 1L << 30;

    private static readonly TimeSpan LongestScan = TimeSpan.FromMinutes(30);

    /// <summary>Kullanıcının uygun olup olmadığına bu aralıkla bakılır.</summary>
    public TimeSpan CheckInterval { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>Kullanıcı bu süre boyunca uygun olmadıysa vazgeçilir; bir sonraki hatırlatma yeniden bakar.</summary>
    public TimeSpan LongestWait { get; init; } = TimeSpan.FromHours(12);

    /// <summary>Biten taramanın sonucu. Kullanıcı pencereyi açarsa yeniden taranmaz, bu gösterilir.</summary>
    public ScanResult? Result { get; private set; }

    /// <summary>Kullanıcı bulunanları görmek isterse doğru döner.</summary>
    public async Task<bool> RunAsync(CancellationToken cancellation)
    {
        if (!await WaitForAsync(attention => attention != Attention.Busy, cancellation))
        {
            return false;
        }

        Result = await computer.ScanAsync(new Progress<ScanProgress>(), cancellation).WaitAsync(LongestScan, cancellation);
        if (Describe(Result) is var (title, text))
        {
            // Haber ekrandayken oyun ya da film başlarsa çekilir, bitince yeniden gösterilir.
            while (await WaitForAsync(attention => attention == Attention.Available, cancellation))
            {
                if (await notifier.ShowAsync(title, text, cancellation) is { } isWanted)
                {
                    return isWanted;
                }
            }
        }

        return false;
    }

    /// <summary>Haberin başlığı ve metni; söylemeye değer bir şey yoksa null.</summary>
    internal static (string Title, string Text)? Describe(ScanResult result)
    {
        Finding[] cheats = [.. result.Findings.Where(finding => finding.Category == FindingCategory.Cheats)];
        int certain = cheats.Count(finding => FindingRow.CertaintyOf(finding) < 2);
        long junk = result.Findings.Where(finding => finding.Recommended).Sum(finding => finding.Size);
        string? pile = junk < WorthMentioning ? null : $"{Format.Size(junk)} gereksiz dosya birikti";
        const string Promise = "Sen onaylamadan bir şey silinmez.";

        return (certain, cheats.Length, pile) switch
        {
            (0, 0, null) => null,
            (0, 0, { } title) => (title, Promise),
            (0, _, _) => ($"{cheats.Length} şüpheli öğe bulundu", $"Hile kalıntısı olabilir. {Also(pile)}{Promise}"),
            _ => ("Hile kalıntısı bulundu", $"{certain} öğe hileye ait görünüyor. {Also(pile)}{Promise}"),
        };

        static string Also(string? pile) => pile is null ? "" : $"Ayrıca {pile}. ";
    }

    private async Task<bool> WaitForAsync(Func<Attention, bool> isGood, CancellationToken cancellation)
    {
        for (TimeSpan waited = TimeSpan.Zero; waited < LongestWait; waited += CheckInterval)
        {
            if (isGood(notifier.Attention))
            {
                return true;
            }

            await Task.Delay(CheckInterval, cancellation);
        }

        return false;
    }
}
