using System.Windows.Input;
using Tertemiz.App.Controls;
using Tertemiz.App.Mvvm;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Security;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

/// <summary>Microsoft Defender'ın yakaladığı bir tehdit. Yalnızca gösterilir; ne yapılacağına Windows Güvenliği'nde karar verilir.</summary>
public sealed class ThreatRow
{
    public ThreatRow(CaughtThreat threat, IComputer computer, Prompts prompts)
    {
        ArgumentNullException.ThrowIfNull(threat);
        Title = threat.Kind;
        Detail = $"{(threat.Time is { } time ? Format.DateAndTime(time) : "Tarihi bilinmiyor")} · {threat.Name}";
        (BadgeText, Tone) = threat switch
        {
            { IsActive: true } => ("Hâlâ etkin", Tone.Danger),
            { Outcome: ThreatOutcome.Allowed } => ("İzin verilmiş", Tone.Warn),
            { Outcome: ThreatOutcome.Cleaned } => ("Temizlendi", Tone.Good),
            { Outcome: ThreatOutcome.Removed } => ("Silindi", Tone.Good),
            { Outcome: ThreatOutcome.Quarantined } => ("Windows karantinasında", Tone.Good),
            { Outcome: ThreatOutcome.Blocked } => ("Engellendi", Tone.Good),
            { Remaining.Count: > 0 } => ("Dosya duruyor", Tone.Warn),
            { Files.Count: > 0 } => ("Dosya artık yok", Tone.Neutral),
            _ => ("Sonucu bilinmiyor", Tone.Neutral),
        };

        string? file = threat.Remaining.Concat(threat.Files).FirstOrDefault();
        Place = threat.Files.Count > 1 ? $"{file} ve {Format.Number(threat.Files.Count - 1)} dosya daha" : file;
        if (threat.Outcome == ThreatOutcome.Allowed)
        {
            Note = "Buna bir ara izin verilmiş. İzin duruyorsa Windows bunu durdurmaz; Windows Güvenliği'ndeki “İzin verilen tehditler”e bak.";
        }
        else if (threat.Outcome != ThreatOutcome.Cleaned && threat.Remaining.Count > 0)
        {
            Note = "Aynı yerde hâlâ bu adla bir dosya var. Açma; ne olduğunu bilmiyorsan Windows Güvenliği'nden tarat.";
        }

        if (threat.Remaining.Count > 0)
        {
            ShowInFolder = PathCommands.Show(threat.Remaining[0], computer, prompts);
        }
    }

    public string Title { get; }

    public string Detail { get; }

    public string BadgeText { get; }

    public Tone Tone { get; }

    /// <summary>Bulunduğu dosya. İnternetten indirildiyse adresi gösterilmez; bir komutta yakalandıysa null.</summary>
    public string? Place { get; }

    public string? Note { get; }

    /// <summary>Dosya yerinde değilse null.</summary>
    public ICommand? ShowInFolder { get; }

    public bool NeedsLook => Tone is Tone.Warn or Tone.Danger || Note is not null;
}

/// <summary>Koruma sayfasındaki "Virüs geçmişi".</summary>
public sealed class ThreatHistoryModel(IComputer computer, Prompts prompts) : Observable
{
    private const int RowLimit = 50;
    private const string Unreadable = "Okunamadı. Başka bir virüs programı kullanıyorsan ya da Microsoft Defender kapalıysa kayıtlara ulaşılamaz.";

    private IReadOnlyList<CaughtThreat> _threats = [];

    /// <summary>En yenisi üstte.</summary>
    public IReadOnlyList<ThreatRow> Rows
    {
        get;
        private set => Set(ref field, value);
    } = [];

    public string? MoreText
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>Başlığın altındaki yazı: "6 kayıt, sonuncusu dün."</summary>
    public string Summary
    {
        get;
        private set => Set(ref field, value);
    } = "Okunuyor…";

    /// <summary>Windows'a göre hâlâ etkin olan tehdit varsa sayfanın en üstünde yazan uyarı.</summary>
    public string? ActiveNotice
    {
        get;
        private set => Set(ref field, value);
    }

    public int ActiveCount { get; private set; }

    /// <summary>Kendiliğinden yalnızca bakılması gereken bir kayıt varsa açılır.</summary>
    public bool IsExpanded
    {
        get;
        set => Set(ref field, value);
    }

    public async Task ReadAsync()
    {
        IReadOnlyList<CaughtThreat>? threats;
        try
        {
            threats = await computer.ReadThreatsAsync();
        }
        catch
        {
            Show([]);
            Summary = Unreadable;
            throw;
        }

        // Değişen bir şey yoksa satırlar yeniden kurulmaz: klavye odağı ve kaydırma yeri yerinde kalır.
        if (threats is null || threats.Count != _threats.Count || !threats.Zip(_threats, AreSame).All(same => same))
        {
            Show(threats ?? []);
        }

        Summary = threats switch
        {
            null => Unreadable,
            [] => "Microsoft Defender'ın kayıtlarında yakalanmış virüs yok. Başka bir virüs programının kayıtları burada görünmez.",
            _ => Describe(threats, DateTime.Now),
        };
    }

    private void Show(IReadOnlyList<CaughtThreat> threats)
    {
        _threats = threats;
        Rows = [.. threats.Take(RowLimit).Select(threat => new ThreatRow(threat, computer, prompts))];
        MoreText = threats.Count > RowLimit ? $"{Format.Number(threats.Count - RowLimit)} eski kayıt daha var." : null;
        IsExpanded |= Rows.Any(row => row.NeedsLook);
        ActiveCount = threats.Count(threat => threat.IsActive);
        ActiveNotice = ActiveCount switch
        {
            0 => null,
            1 => "Microsoft Defender'a göre bu bilgisayarda hâlâ etkin bir tehdit var. Windows Güvenliği'ni açıp önerdiği işlemi başlat.",
            _ => $"Microsoft Defender'a göre bu bilgisayarda hâlâ etkin {Format.Number(ActiveCount)} tehdit var. "
                + "Windows Güvenliği'ni açıp önerdiği işlemleri başlat.",
        };
    }

    private string Describe(IReadOnlyList<CaughtThreat> threats, DateTime now)
    {
        string count = $"{Format.Number(threats.Count)} kayıt";
        string last = threats.FirstOrDefault(threat => threat.Time is not null)?.Time is { } time ? $", sonuncusu {Format.Ago(time, now)}" : "";
        int look = Rows.Count(row => row.NeedsLook);
        return look == 0 ? $"{count}{last}." : $"{count}{last}. {Format.Number(look)} tanesine bakman iyi olur.";
    }

    /// <summary>Kayıtların listeleri başvuruyla karşılaştırıldığı için içerikleri ayrıca karşılaştırılır.</summary>
    private static bool AreSame(CaughtThreat first, CaughtThreat second) =>
        first with { Files = [], Remaining = [] } == second with { Files = [], Remaining = [] }
        && first.Files.SequenceEqual(second.Files)
        && first.Remaining.SequenceEqual(second.Remaining);
}
