using System.Windows.Input;
using Tertemiz.App.Controls;
using Tertemiz.App.Mvvm;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Security;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

public enum ProtectionStage
{
    Reading,
    Ready,
    Failed,
}

/// <summary>
/// Hile ya da crack kurulurken kapatılan güvenlik ayarları açık mı, Defender daha önce virüs yakalamış mı?
/// Hiçbir ayarı kendiliğinden değiştirmez.
/// </summary>
public sealed class ProtectionPageModel : PageModel
{
    private const string WindowsSecurity = "windowsdefender://threat/";

    private readonly IComputer _computer;
    private readonly Prompts _prompts;
    private IReadOnlyList<ProtectionCheck> _checks = [];

    public ProtectionPageModel(IComputer computer, Prompts prompts)
        : base(PageKind.Protection, "Koruma", Glyphs.Shield)
    {
        _computer = computer;
        _prompts = prompts;
        Threats = new ThreatHistoryModel(computer, prompts);
        Read = new AsyncCommand(ShowAsync);
        OpenWindowsSecurity = new Command(() =>
        {
            if (!_computer.Open(WindowsSecurity))
            {
                _prompts.Notify("Windows Güvenliği açılamadı. Başlat menüsünden açmayı dene.");
            }
        });
    }

    public ProtectionStage Stage
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>"4 ayara bakman iyi olur, 2 tanesi önemli." gibi; her şey yolundaysa null.</summary>
    public string? Summary
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>Kapalı ya da okunamayan ayarlar, en önemlisi üstte.</summary>
    public IReadOnlyList<ProtectionRow> Problems
    {
        get;
        private set => Set(ref field, value);
    } = [];

    public IReadOnlyList<ProtectionRow> Good
    {
        get;
        private set
        {
            if (Set(ref field, value))
            {
                Raise(nameof(GoodText));
            }
        }
    } = [];

    public string GoodText => $"{Format.Number(Good.Count)} ayar";

    public bool IsGoodExpanded
    {
        get;
        set => Set(ref field, value);
    }

    /// <summary>Microsoft Defender'ın daha önce yakaladıkları.</summary>
    public ThreatHistoryModel Threats { get; }

    public ICommand Read { get; }

    public ICommand OpenWindowsSecurity { get; }

    /// <summary>Kullanıcı ayarı Windows'ta değiştirip dönünce sayfa kendiliğinden güncellensin diye her gelişte okunur.</summary>
    public override Task ShowAsync() => Task.WhenAll(ReadChecksAsync(), ReadThreatsAsync());

    private async Task ReadThreatsAsync()
    {
        await Threats.ReadAsync();
        UpdateAlert();
    }

    private async Task ReadChecksAsync()
    {
        try
        {
            IReadOnlyList<ProtectionCheck> checks = await _computer.CheckProtectionAsync();

            // Değişen bir şey yoksa satırlar yeniden kurulmaz: klavye odağı ve kaydırma yeri yerinde kalır.
            if (checks.Count != _checks.Count || !checks.Zip(_checks, AreSame).All(same => same))
            {
                Show(checks);
            }

            Stage = ProtectionStage.Ready;
        }
        catch
        {
            Stage = ProtectionStage.Failed;
            throw;
        }
    }

    private void Show(IReadOnlyList<ProtectionCheck> checks)
    {
        _checks = checks;
        ProtectionRow[] rows = [.. checks.Select(check => new ProtectionRow(check, _computer, _prompts, ReadChecksAsync))];
        Problems = [.. rows.Where(row => row.Level != ProtectionLevel.Good)];
        Good = [.. rows.Where(row => row.Level == ProtectionLevel.Good)];

        int important = checks.Count(check => check.Level == ProtectionLevel.Danger);
        int others = checks.Count(check => check.Level == ProtectionLevel.Attention);
        int unknown = Problems.Count - important - others;
        UpdateAlert();
        Summary = (important, others) switch
        {
            (0, 0) => unknown == 0 ? null : $"{Format.Number(unknown)} ayar okunamadı, geri kalanı yolunda.",
            (0, _) => $"{Format.Number(others)} ayara bakman iyi olur.",
            (_, 0) => $"{Format.Number(important)} önemli sorun var.",
            _ => $"{Format.Number(important + others)} ayara bakman iyi olur, {Format.Number(important)} tanesi önemli.",
        };
    }

    private void UpdateAlert()
    {
        int important = _checks.Count(check => check.Level == ProtectionLevel.Danger) + Threats.ActiveCount;
        Alert = important == 0 ? null : $"{Format.Number(important)} önemli sorun";
    }

    /// <summary>Kayıtların listeleri başvuruyla karşılaştırıldığı için içerikleri ayrıca karşılaştırılır.</summary>
    private static bool AreSame(ProtectionCheck first, ProtectionCheck second) =>
        first with { Exclusions = [], Hosts = [] } == second with { Exclusions = [], Hosts = [] }
        && first.Exclusions.SequenceEqual(second.Exclusions)
        && first.Hosts.Select(host => (host.Line, host.Text)).SequenceEqual(second.Hosts.Select(host => (host.Line, host.Text)));
}
