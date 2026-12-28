using System.Windows.Input;
using Tertemiz.App.Mvvm;
using Tertemiz.Core.Files;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

/// <summary>Durdurulabilen uzun dosya işinin ekrandaki durumu; <see cref="SearchingView"/> gösterir.</summary>
public sealed class SearchStatus : Observable
{
    private CancellationTokenSource? _stop;

    public SearchStatus()
    {
        Stop = new Command(() => _stop?.Cancel());
    }

    public ICommand Stop { get; }

    /// <summary>Şu an yapılan iş.</summary>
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

    /// <summary>İşi yürütür. Kullanıcı durdurursa yanlış döner.</summary>
    public async Task<bool> RunAsync(Func<IProgress<SearchProgress>, CancellationToken, Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        using var stop = new CancellationTokenSource();
        _stop = stop;
        Show(new SearchProgress("Hazırlanıyor", null, 0));
        try
        {
            await work(new Progress<SearchProgress>(Show), stop.Token);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
        finally
        {
            _stop = null;
        }
    }

    private void Show(SearchProgress progress)
    {
        Activity = progress.Activity + "…";
        IsCounting = progress.Ratio is null;
        Progress = progress.Ratio ?? 0;
        FilesSeen = progress.Files == 0 ? "" : $"{Format.Number(progress.Files)} dosyaya bakıldı";
    }
}
