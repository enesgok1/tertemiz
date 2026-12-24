using System.Windows.Input;
using Tertemiz.App.Mvvm;
using Tertemiz.App.Services;
using Tertemiz.Core.Cleaning;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Shell;

public enum CleanupStage
{
    Closed,
    Confirm,
    Running,
    Done,
}

/// <summary>
/// Silmenin tek yolu: hangi sayfadan gelirse gelsin önce ne olacağı sorulur, sonra ilerleme, sonra sonuç gösterilir.
/// Kullanıcı "Sil" demeden hiçbir şeye dokunulmaz.
/// </summary>
public sealed class CleanupFlow : Observable
{
    private const string RecycleBinFolder = "shell:RecycleBinFolder";

    private readonly IComputer _computer;
    private readonly Action _openQuarantine;

    /// <summary>Soru hazırlanırken de doğrudur; ekran ondan biraz sonra açılır.</summary>
    private bool _isBusy;
    private CleanupPlan? _plan;
    private TaskCompletionSource<bool>? _decision;
    private CancellationTokenSource? _stop;

    public CleanupFlow(IComputer computer, Action openQuarantine)
    {
        _computer = computer;
        _openQuarantine = openQuarantine;
        Accept = new Command(() => _decision?.TrySetResult(true));
        Stop = new Command(StopCleaning);
        ShowQuarantine = new Command(() =>
        {
            Close();
            _openQuarantine();
        });
        ShowRecycleBin = new Command(() => _computer.Open(RecycleBinFolder));
        Dismiss = new Command(Leave);
    }

    public CleanupStage Stage
    {
        get;
        private set
        {
            if (Set(ref field, value))
            {
                Raise(nameof(IsOpen));
            }
        }
    }

    public bool IsOpen => Stage != CleanupStage.Closed;

    public CleanupQuestion? Question
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>Onay ekranında, şu an açık olduğu için atlanacak programlar.</summary>
    public string? OpenPrograms
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>Şu an temizlenen.</summary>
    public string Current
    {
        get;
        private set => Set(ref field, value);
    } = "";

    public double Progress
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>"3 / 12 · 1,4 GB boşaldı" gibi.</summary>
    public string ProgressText
    {
        get;
        private set => Set(ref field, value);
    } = "";

    public CleanupSummary? Summary
    {
        get;
        private set => Set(ref field, value);
    }

    public ICommand Accept { get; }

    public ICommand Stop { get; }

    public ICommand ShowQuarantine { get; }

    public ICommand ShowRecycleBin { get; }

    /// <summary>Esc ve "Vazgeç": onayda vazgeçer, sürerken durdurur, sonuçta kapatır.</summary>
    public ICommand Dismiss { get; }

    /// <summary>
    /// Seçilen satırları sorar, onaylanırsa siler. Giden satır <paramref name="remove"/> ile listeden çıkarılır,
    /// kalanın nedeni kendi üstünde yazar. Vazgeçilirse yanlış döner.
    /// </summary>
    public async Task<bool> DeleteAsync<TRow>(IReadOnlyList<(TRow Row, Finding Finding)> selected, Action<TRow> remove)
        where TRow : SelectableRow
    {
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(remove);
        if (await RunAsync([.. selected.Select(pair => pair.Finding)]) is not { } report)
        {
            return false;
        }

        Dictionary<string, CleanupOutcome> outcomes = report.Outcomes.ToDictionary(outcome => outcome.Finding.Key);
        foreach ((TRow row, Finding finding) in selected)
        {
            if (!outcomes.TryGetValue(finding.Key, out CleanupOutcome? outcome))
            {
                // Durdurulduğu için sırası gelmedi.
                continue;
            }

            if (outcome.Status is CleanupStatus.Done or CleanupStatus.Partial)
            {
                remove(row);
            }
            else
            {
                row.Problem = outcome.Message;
                row.IsSelected = false;
            }
        }

        return true;
    }

    private async Task<CleanupReport?> RunAsync(IReadOnlyList<Finding> selected)
    {
        if (_isBusy || selected.Count == 0)
        {
            return null;
        }

        _isBusy = true;
        try
        {
            CleanupPlan plan = await _computer.PlanAsync(selected);
            _plan = plan;
            Question = CleanupQuestion.Create(plan, _computer.Settings.QuarantineDays);
            await RefreshOpenProgramsAsync();

            _decision = new TaskCompletionSource<bool>();
            Stage = CleanupStage.Confirm;
            if (!await _decision.Task)
            {
                Close();
                return null;
            }

            using var stop = new CancellationTokenSource();
            _stop = stop;
            Show(new CleanupProgress("", 0, plan.Items.Count, 0));
            Stage = CleanupStage.Running;
            CleanupReport report = await _computer.CleanAsync(plan, new Progress<CleanupProgress>(Show), stop.Token);
            _stop = null;
            Summary = new CleanupSummary(report);
            Stage = CleanupStage.Done;
            return report;
        }
        catch
        {
            // Beklenmeyen hata ekranı kilitli bırakmasın; hatanın kendisini uygulamanın genel yakalayıcısı anlatır.
            Close();
            throw;
        }
    }

    /// <summary>Kullanıcı uyarıyı görüp programı kapattıysa onay ekranı bunu fark eder.</summary>
    public async Task RefreshOpenProgramsAsync()
    {
        if (_plan is not { } plan)
        {
            return;
        }

        RunningProcesses running = await _computer.ReadRunningProgramsAsync();
        string[] blocked = [.. plan.Items.Where(item => item.IsBlockedBy(running)).Select(item => item.Title)];
        OpenPrograms = blocked.Length == 0
            ? null
            : $"Programı açık olduğu için atlanacak: {string.Join(", ", blocked)}. Şimdi kapatırsan onlar da temizlenir.";
    }

    private void Show(CleanupProgress progress)
    {
        Current = progress.Title;
        Progress = progress.Ratio;
        ProgressText = $"{Format.Number(progress.Completed)} / {Format.Number(progress.Total)}"
            + (progress.FreedBytes == 0 ? "" : $" · {Format.Size(progress.FreedBytes)} boşaldı");
    }

    private void StopCleaning()
    {
        _stop?.Cancel();
        Current = "Durduruluyor…";
    }

    private void Leave()
    {
        switch (Stage)
        {
            case CleanupStage.Confirm:
                _decision?.TrySetResult(false);
                break;
            case CleanupStage.Running:
                StopCleaning();
                break;
            case CleanupStage.Done:
                Close();
                break;
            default:
                break;
        }
    }

    private void Close()
    {
        Stage = CleanupStage.Closed;
        _isBusy = false;
        _plan = null;
        _decision = null;
        _stop = null;
        Question = null;
        OpenPrograms = null;
        Summary = null;
    }
}
