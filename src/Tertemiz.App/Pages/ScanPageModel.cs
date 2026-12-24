using System.Collections.ObjectModel;
using System.Windows.Input;
using Tertemiz.App.Controls;
using Tertemiz.App.Mvvm;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Cleaning;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Scanning;
using Tertemiz.Core.Settings;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

public enum ScanStage
{
    Ready,
    Scanning,
    Results,
}

/// <summary>Ana sayfa: tarar, bulduklarını başlıklar altında gösterir, seçilenleri siler.</summary>
public sealed class ScanPageModel : PageModel
{
    private readonly IComputer _computer;
    private readonly Prompts _prompts;
    private readonly CleanupFlow _flow;
    private CancellationTokenSource? _stop;

    public ScanPageModel(IComputer computer, Prompts prompts, CleanupFlow flow)
        : base(PageKind.Scan, "Temizlik", Glyphs.Broom)
    {
        _computer = computer;
        _prompts = prompts;
        _flow = flow;
        Selection = new Selection(DeleteSelectedAsync);
        Scan = new AsyncCommand(ScanAsync);
        Stop = new Command(() => _stop?.Cancel());
        RestartElevated = new Command(() => _computer.RestartElevated(Kind));
    }

    public ScanStage Stage
    {
        get;
        private set => Set(ref field, value);
    }

    public ICommand Scan { get; }

    public ICommand Stop { get; }

    public ICommand RestartElevated { get; }

    public IReadOnlyList<DriveCard> Drives
    {
        get;
        private set => Set(ref field, value);
    } = [];

    /// <summary>"Son temizlik: dün, 12,4 GB boşaldı" gibi; hiç temizlik yapılmadıysa null.</summary>
    public string? LastCleanup
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>Tarama sürerken yapılan iş.</summary>
    public string Activity
    {
        get;
        private set => Set(ref field, value);
    } = "";

    public double Progress
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>Tarama sürerken o ana kadar bulunan.</summary>
    public string FoundSoFar
    {
        get;
        private set => Set(ref field, value);
    } = "";

    public ObservableCollection<FindingGroup> Groups { get; } = [];

    /// <summary>Bulunanların toplam boyutu.</summary>
    public string Total
    {
        get;
        private set => Set(ref field, value);
    } = "";

    public string Summary
    {
        get;
        private set => Set(ref field, value);
    } = "";

    /// <summary>Hiçbir şey bulunamadı ya da hepsi temizlendi.</summary>
    public bool IsClean
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>Başka şeyler bulundu ama hile kalıntısı yok; bu ayrıca söylenir.</summary>
    public bool HasNoCheats
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>Yönetici izni olmadığı için silinemeyecekler.</summary>
    public string? AdminNotice
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>Taranamayan bölümler.</summary>
    public string? FailureNotice
    {
        get;
        private set => Set(ref field, value);
    }

    public Selection Selection { get; }

    private IEnumerable<FindingRow> Rows => Groups.SelectMany(group => group.Rows);

    public override async Task ShowAsync()
    {
        await Task.WhenAll(ReadDrivesAsync(), ReadLastCleanupAsync(), RefreshOpenProgramsAsync());
    }

    public async Task ScanAsync()
    {
        if (Stage == ScanStage.Scanning)
        {
            return;
        }

        using var stop = new CancellationTokenSource();
        _stop = stop;
        ScanStage before = Stage;
        ShowProgress(new ScanProgress("Hazırlanıyor", 0, 1, 0, 0));
        Stage = ScanStage.Scanning;
        try
        {
            ShowResults(await _computer.ScanAsync(new Progress<ScanProgress>(ShowProgress), stop.Token));
            await RefreshOpenProgramsAsync();
        }
        catch (OperationCanceledException)
        {
            // Durdurulunca önceki sonuçlar varsa onlara dönülür.
            Stage = before;
        }
        catch
        {
            Stage = before;
            throw;
        }
        finally
        {
            _stop = null;
        }
    }

    /// <summary>Biten bir taramayı gösterir. Hatırlatma, kendi yaptığı taramayı da buradan açar.</summary>
    public void ShowResults(ScanResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        Groups.Clear();
        foreach (IGrouping<FindingCategory, Finding> category in result.Findings.GroupBy(finding => finding.Category).OrderBy(category => category.Key))
        {
            IEnumerable<Finding> findings = category.Key == FindingCategory.Cheats
                ? category.OrderBy(FindingRow.CertaintyOf).ThenByDescending(finding => finding.Size)
                : category;
            Groups.Add(new FindingGroup(CategoryInfo.For(category.Key), findings.Select(CreateRow)));
        }

        FailureNotice = result.FailedActivities.Count == 0
            ? null
            : $"Bazı bölümler tamamlanamadı: {string.Join(", ", result.FailedActivities)}. Yeniden taramayı dene.";
        Refresh();
        Stage = ScanStage.Results;
    }

    private FindingRow CreateRow(Finding finding) => new(finding, _computer, _prompts, IgnoreRow, UpdateSelection);

    private async Task DeleteSelectedAsync()
    {
        FindingRow[] selected = [.. Rows.Where(row => row.IsSelected)];
        if (await _flow.RunAsync([.. selected.Select(row => row.Finding)]) is not { } report)
        {
            return;
        }

        Dictionary<string, CleanupOutcome> outcomes = report.Outcomes.ToDictionary(outcome => outcome.Finding.Key);
        foreach (FindingRow row in selected)
        {
            if (!outcomes.TryGetValue(row.Finding.Key, out CleanupOutcome? outcome))
            {
                continue;
            }

            if (outcome.Status is CleanupStatus.Done or CleanupStatus.Partial)
            {
                Remove(row);
            }
            else
            {
                row.Problem = outcome.Message;
                row.IsSelected = false;
            }
        }

        Refresh();
        await ShowAsync();
    }

    private void IgnoreRow(FindingRow row)
    {
        var ignored = new IgnoredItem(row.Finding.Key, row.Title);
        List<IgnoredItem> list = _computer.Settings.Ignored;
        list.Add(ignored);
        _computer.SaveSettings();

        (FindingGroup group, int index) = Remove(row);
        Refresh();
        _prompts.Notify($"Bir daha önerilmeyecek: {row.Title}", "Geri al", () =>
        {
            list.Remove(ignored);
            _computer.SaveSettings();
            Restore(group, index, row);
        });
    }

    private (FindingGroup Group, int Index) Remove(FindingRow row)
    {
        FindingGroup group = Groups.First(candidate => candidate.Rows.Contains(row));
        int index = group.Rows.IndexOf(row);
        group.Rows.RemoveAt(index);
        if (group.Rows.Count == 0)
        {
            Groups.Remove(group);
        }

        return (group, index);
    }

    private void Restore(FindingGroup group, int index, FindingRow row)
    {
        // Bu arada yeniden tarandıysa eski sonuç geri konmaz; öğe zaten bir sonraki taramada çıkar.
        if (Stage != ScanStage.Results || (Groups.Count > 0 && !Groups.Contains(group) && Groups.Any(other => other.Category == group.Category)))
        {
            return;
        }

        if (!Groups.Contains(group))
        {
            Groups.Insert(Groups.TakeWhile(other => other.Category < group.Category).Count(), group);
        }

        group.Rows.Insert(Math.Min(index, group.Rows.Count), row);
        Refresh();
    }

    /// <summary>Satırlar değişince başlıkları, toplamı ve uyarıları yeniler.</summary>
    private void Refresh()
    {
        long largest = Groups.Select(group => group.Size).DefaultIfEmpty().Max();
        foreach (FindingGroup group in Groups)
        {
            group.Refresh(largest);
        }

        FindingRow[] rows = [.. Rows];
        IsClean = rows.Length == 0;
        HasNoCheats = rows.Length > 0 && Groups.All(group => group.Category != FindingCategory.Cheats);
        Total = Format.Size(rows.Sum(row => row.Finding.Size));
        Summary = $"{Format.Number(rows.Length)} öğe bulundu";

        FindingRow[] locked = [.. rows.Where(row => !row.IsSelectable)];
        AdminNotice = locked.Length == 0
            ? null
            : $"{Format.Number(locked.Length)} öğe ({Format.Size(locked.Sum(row => row.Finding.Size))}) yönetici izni istiyor. "
                + "Tertemiz'i yönetici olarak açarsan onları da silebilirsin.";
        UpdateSelection();
    }

    private void UpdateSelection()
    {
        foreach (FindingGroup group in Groups)
        {
            group.RefreshSelection();
        }

        FindingRow[] selected = [.. Rows.Where(row => row.IsSelected)];
        Selection.Update(selected.Length, selected.Sum(row => row.Finding.Size));
    }

    private void ShowProgress(ScanProgress progress)
    {
        Activity = progress.Activity + "…";
        Progress = progress.Ratio;
        FoundSoFar = progress.FoundCount == 0
            ? "Henüz bir şey bulunmadı"
            : $"Şu ana kadar: {Format.Number(progress.FoundCount)} öğe, {Format.Size(progress.FoundBytes)}";
    }

    private async Task ReadDrivesAsync() => Drives = [.. (await _computer.ReadDrivesAsync()).Select(drive => new DriveCard(drive))];

    private async Task ReadLastCleanupAsync()
    {
        CleanupHistory history = await _computer.ReadHistoryAsync();
        if (history.Recent is not [PastCleanup last, ..])
        {
            LastCleanup = null;
            return;
        }

        long freed = last.BytesFor(RemovalMethod.Permanent);
        LastCleanup = $"Son temizlik: {Format.Ago(last.CompletedAt, DateTime.Now)}"
            + (freed == 0 ? "" : $", {Format.Size(freed)} boşaldı")
            + $". Bugüne kadar toplam {Format.Size(history.TotalFreedBytes)}.";
    }

    /// <summary>Kullanıcı tarayıcısını kapatıp döndüyse "program açık" uyarısı kalkar.</summary>
    private async Task RefreshOpenProgramsAsync()
    {
        if (Groups.Count == 0)
        {
            return;
        }

        RunningProcesses running = await _computer.ReadRunningProgramsAsync();
        foreach (FindingRow row in Rows)
        {
            row.IsProgramOpen = row.Finding.IsBlockedBy(running);
        }
    }
}
