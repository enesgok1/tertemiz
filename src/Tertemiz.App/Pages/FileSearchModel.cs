using System.Collections.ObjectModel;
using System.Windows.Input;
using Tertemiz.App.Mvvm;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Files;
using Tertemiz.Core.Model;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

public enum SearchStage
{
    Ready,
    Searching,
    Results,
}

/// <summary>Sonuç listesinin ilk satırı: sayfanın başlığı ve özeti de listeyle birlikte kayar.</summary>
public sealed record ListHead(FileSearchModel Page);

/// <summary>
/// Kullanıcının başlattığı uzun dosya aramaları: büyük dosyalar ve kopyalar. Önce seçenekler, sonra ilerleme,
/// sonra sonuçlar görünür. Binlerce sonuç çıkabildiği için listenin yalnızca ekrandaki kadarı çizilir.
/// </summary>
public abstract class FileSearchModel : PageModel
{
    private readonly CleanupFlow _flow;
    private CancellationTokenSource? _stop;
    private bool _isSelecting;

    protected FileSearchModel(PageKind kind, string title, string icon, IComputer computer, Prompts prompts, CleanupFlow flow)
        : base(kind, title, icon)
    {
        Computer = computer;
        Prompts = prompts;
        _flow = flow;
        Selection = new Selection(DeleteSelectedAsync);
        Search = new AsyncCommand(SearchAsync);
        Stop = new Command(() => _stop?.Cancel());
        Restart = new Command(() => Stage = SearchStage.Ready);
    }

    public SearchStage Stage
    {
        get;
        private set => Set(ref field, value);
    }

    public ICommand Search { get; }

    public ICommand Stop { get; }

    /// <summary>Sonuçlardan seçeneklere döner.</summary>
    public ICommand Restart { get; }

    /// <summary>Arama sürerken yapılan iş.</summary>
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

    /// <summary>Dosyalar sayılıyor; toplam henüz belli olmadığı için oran gösterilemez.</summary>
    public bool IsCounting
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>"120.000 dosyaya bakıldı" gibi.</summary>
    public string FilesSeen
    {
        get;
        private set => Set(ref field, value);
    } = "";

    /// <summary>İlki <see cref="ListHead"/>, kalanı sonuçlar.</summary>
    public ObservableCollection<object> Items
    {
        get;
        private set => Set(ref field, value);
    } = [];

    /// <summary>Sonuçların kısa özeti; sonuç yoksa <c>null</c>.</summary>
    public string? Summary
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>Hiçbir şey bulunamadı ya da hepsi silindi.</summary>
    public bool IsEmpty
    {
        get;
        private set => Set(ref field, value);
    }

    public Selection Selection { get; }

    protected IComputer Computer { get; }

    protected Prompts Prompts { get; }

    protected abstract IEnumerable<FileRow> Rows { get; }

    /// <summary>Arama başlayabilir mi? Başlayamazsa nedenini kendisi söyler.</summary>
    protected virtual bool CanStart() => true;

    /// <summary>Arar ve bulunanları satıra ya da karta çevirir.</summary>
    protected abstract Task<IEnumerable<object>> FindAsync(IProgress<SearchProgress> progress, CancellationToken cancellation);

    protected abstract IReadOnlyList<(FileRow Row, Finding Finding)> ReadSelected();

    protected abstract void Remove(FileRow row);

    /// <summary>Satırlar değişince kartları ve oranları yeniler, özet cümlesini döner.</summary>
    protected abstract string Summarize();

    /// <summary>İşaretler değişti; şeritteki toplamı yeniler.</summary>
    protected void UpdateSelection()
    {
        if (_isSelecting)
        {
            return;
        }

        FileRow[] selected = [.. Rows.Where(row => row.IsSelected)];
        Selection.Update(selected.Length, selected.Sum(row => row.Bytes));
    }

    /// <summary>Çok sayıda satırın işaretini birden değiştirir; toplam her satırda değil, sonda bir kez hesaplanır.</summary>
    protected void ChangeSelection(Action change)
    {
        ArgumentNullException.ThrowIfNull(change);
        _isSelecting = true;
        change();
        _isSelecting = false;
        UpdateSelection();
    }

    private async Task SearchAsync()
    {
        if (!CanStart())
        {
            return;
        }

        using var stop = new CancellationTokenSource();
        _stop = stop;
        ShowProgress(new SearchProgress("Hazırlanıyor", null, 0));
        Stage = SearchStage.Searching;
        try
        {
            Items = [new ListHead(this), .. await FindAsync(new Progress<SearchProgress>(ShowProgress), stop.Token)];
            Refresh();
            Stage = SearchStage.Results;
        }
        catch (OperationCanceledException)
        {
            Stage = SearchStage.Ready;
        }
        catch
        {
            Stage = SearchStage.Ready;
            throw;
        }
        finally
        {
            _stop = null;
        }
    }

    private async Task DeleteSelectedAsync()
    {
        if (await _flow.DeleteAsync(ReadSelected(), Remove))
        {
            Refresh();
        }
    }

    private void Refresh()
    {
        string summary = Summarize();
        IsEmpty = Items.Count == 1;
        Summary = IsEmpty ? null : summary;
        UpdateSelection();
    }

    private void ShowProgress(SearchProgress progress)
    {
        Activity = progress.Activity + "…";
        IsCounting = progress.Ratio is null;
        Progress = progress.Ratio ?? 0;
        FilesSeen = progress.Files == 0 ? "" : $"{Format.Number(progress.Files)} dosyaya bakıldı";
    }
}
