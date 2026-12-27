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
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

public enum ScanStage
{
    Ready,
    Scanning,
    Results,
}

/// <summary>Ana sayfa: tarar, bulduklarını başlıklar altında gösterir, seçilenleri siler. Hile sayfası da aynı akışı kullanır.</summary>
public class ScanPageModel : PageModel
{
    private readonly Prompts _prompts;
    private readonly CleanupFlow _flow;
    private CancellationTokenSource? _stop;

    public ScanPageModel(IComputer computer, Prompts prompts, CleanupFlow flow)
        : this(PageKind.Scan, "Temizlik", Glyphs.Broom, computer, prompts, flow)
    {
    }

    protected ScanPageModel(PageKind kind, string title, string icon, IComputer computer, Prompts prompts, CleanupFlow flow)
        : base(kind, title, icon)
    {
        Computer = computer;
        _prompts = prompts;
        _flow = flow;
        Selection = new Selection(DeleteSelectedAsync);
        Scan = new AsyncCommand(ScanAsync);
        Stop = new Command(() => _stop?.Cancel());
        RestartElevated = new Command(() => Computer.RestartElevated(Kind));
    }

    public ScanStage Stage
    {
        get;
        private set => Set(ref field, value);
    }

    public virtual string ReadyTitle => "Bilgisayarında neler birikmiş, bakalım";

    public virtual string ReadyText =>
        "Hile kalıntıları, kaldırılmış programların artıkları, önbellekler ve gereksiz dosyalar aranır. Sen onaylamadan hiçbir şey silinmez.";

    /// <summary>Taramayı başlatan düğmenin yazısı.</summary>
    public virtual string ScanText => "Taramayı başlat";

    /// <summary>Listede bir şey kalmayınca görünen başlık.</summary>
    public virtual string CleanTitle => "Bilgisayarın tertemiz";

    public virtual string CleanText => "Silinecek bir şey kalmadı.";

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

    protected IComputer Computer { get; }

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
            ShowResults(await FindAsync(new Progress<ScanProgress>(ShowProgress), stop.Token));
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

    protected virtual Task<ScanResult> FindAsync(IProgress<ScanProgress> progress, CancellationToken cancellation) =>
        Computer.ScanAsync(progress, cancellation);

    /// <summary>Sonuçların üstündeki büyük yazı ve altındaki özet.</summary>
    protected virtual (string Total, string Summary) Describe(int count, long bytes) =>
        (Format.Size(bytes), $"{Format.Number(count)} öğe bulundu");

    private FindingRow CreateRow(Finding finding) => new(finding, Computer, _prompts, IgnoreRow, UpdateSelection);

    private async Task DeleteSelectedAsync()
    {
        if (await _flow.DeleteAsync([.. Rows.Where(row => row.IsSelected).Select(row => (row, row.Finding))], row => Remove(row)))
        {
            Refresh();
            await ShowAsync();
        }
    }

    private void IgnoreRow(FindingRow row)
    {
        (FindingGroup group, int index) = Remove(row);
        Refresh();
        row.StopSuggesting(() => Restore(group, index, row));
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
        (Total, Summary) = Describe(rows.Length, rows.Sum(row => row.Finding.Size));
        Raise(nameof(CleanTitle));
        Raise(nameof(CleanText));

        FindingRow[] locked = [.. rows.Where(row => !row.IsSelectable)];
        long lockedBytes = locked.Sum(row => row.Finding.Size);
        AdminNotice = locked.Length == 0
            ? null
            : $"{Format.Number(locked.Length)} öğe{(lockedBytes == 0 ? "" : $" ({Format.Size(lockedBytes)})")} yönetici izni istiyor. "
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

    private async Task ReadDrivesAsync() => Drives = [.. (await Computer.ReadDrivesAsync()).Select(drive => new DriveCard(drive))];

    private async Task ReadLastCleanupAsync()
    {
        CleanupHistory history = await Computer.ReadHistoryAsync();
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
    protected async Task RefreshOpenProgramsAsync()
    {
        if (Groups.Count == 0)
        {
            return;
        }

        RunningProcesses running = await Computer.ReadRunningProgramsAsync();
        foreach (FindingRow row in Rows)
        {
            row.IsProgramOpen = row.Finding.IsBlockedBy(running);
        }
    }
}
