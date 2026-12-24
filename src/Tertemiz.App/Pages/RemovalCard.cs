using System.Collections.ObjectModel;
using System.Windows.Input;
using Tertemiz.App.Controls;
using Tertemiz.App.Mvvm;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Model;
using Tertemiz.Core.Programs;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

public enum RemovalStage
{
    /// <summary>Programın kendi kaldırıcısı çalışıyor.</summary>
    Waiting,

    /// <summary>Program gitti, geride kalanlar aranıyor.</summary>
    Searching,

    /// <summary>Geride kalanlar listelendi.</summary>
    Found,

    /// <summary>Geride bir şey kalmadı.</summary>
    Clean,

    /// <summary>Geride kalanlar aranamadı.</summary>
    Failed,
}

/// <summary>Kaldırılmakta olan bir program: kaldırıcısının işi bitince geride kalanlar bulunur ve burada seçilip silinir.</summary>
public sealed class RemovalCard : Observable
{
    private readonly IComputer _computer;
    private readonly Prompts _prompts;
    private readonly CleanupFlow _flow;
    private readonly Action<RemovalCard> _onRemoved;
    private readonly Action<RemovalCard> _onClosed;
    private CancellationTokenSource? _stop;

    /// <param name="onRemoved">Program gerçekten kaldırılınca çağrılır.</param>
    /// <param name="onClosed">Kullanıcı kartı kapatınca ya da beklemeyi bırakınca çağrılır.</param>
    public RemovalCard(
        InstalledApp app, IComputer computer, Prompts prompts, CleanupFlow flow, Action<RemovalCard> onRemoved, Action<RemovalCard> onClosed)
    {
        ArgumentNullException.ThrowIfNull(app);
        App = app;
        _computer = computer;
        _prompts = prompts;
        _flow = flow;
        _onRemoved = onRemoved;
        _onClosed = onClosed;
        Selection = new Selection(DeleteSelectedAsync);
        Search = new AsyncCommand(() => RunAsync(SearchAsync));
        Close = new Command(() =>
        {
            _stop?.Cancel();
            _onClosed(this);
        });
        Text = DescribeWaiting(app.Uninstall);
    }

    public InstalledApp App { get; }

    public RemovalStage Stage
    {
        get;
        private set
        {
            if (Set(ref field, value))
            {
                Raise(nameof(Title));
                Raise(nameof(Icon));
                Raise(nameof(IsWorking));
                Raise(nameof(CloseText));
            }
        }
    }

    public string Title => Stage == RemovalStage.Waiting ? $"{App.Name} kaldırılıyor" : $"{App.Name} kaldırıldı";

    public string Icon => Stage switch
    {
        RemovalStage.Clean => Glyphs.Check,
        RemovalStage.Found => Glyphs.Broom,
        RemovalStage.Failed => Glyphs.Warning,
        _ => Glyphs.Bin,
    };

    /// <summary>Şu an ne olduğu ya da ne bulunduğu.</summary>
    public string Text
    {
        get;
        private set => Set(ref field, value);
    }

    public bool IsWorking => Stage is RemovalStage.Waiting or RemovalStage.Searching;

    public string CloseText => Stage switch
    {
        RemovalStage.Waiting or RemovalStage.Searching => "Beklemeyi bırak",
        RemovalStage.Found => "Kalsın",
        _ => "Kapat",
    };

    /// <summary>Geride kalanlar. Hepsi işaretsiz gelir.</summary>
    public ObservableCollection<FindingRow> Rows { get; } = [];

    /// <summary>Tek satır varsa "hepsini seç" kutusu gereksizdir.</summary>
    public bool HasManyRows => Rows.Count > 1;

    public bool IsSelectable => Rows.Any(row => row.IsSelectable);

    public bool? IsSelected
    {
        get => SelectableRow.StateOf(Rows);
        set
        {
            foreach (FindingRow row in Rows)
            {
                row.IsSelected = value == true;
            }
        }
    }

    public Selection Selection { get; }

    /// <summary>Arama hata verdiyse yeniden arar.</summary>
    public ICommand Search { get; }

    public ICommand Close { get; }

    /// <summary>Kaldırıcının bitmesini bekler, sonra geride kalanları arar. Kart kapatılırsa sessizce biter.</summary>
    public Task RunAsync() => RunAsync(async cancellation =>
    {
        await _computer.WaitUntilRemovedAsync(App, cancellation);
        _onRemoved(this);
        await SearchAsync(cancellation);
    });

    private async Task RunAsync(Func<CancellationToken, Task> work)
    {
        using var stop = new CancellationTokenSource();
        _stop = stop;
        try
        {
            await work(stop.Token);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // Kullanıcı kartı kapattı.
        }
        finally
        {
            _stop = null;
        }
    }

    private async Task SearchAsync(CancellationToken cancellation)
    {
        Stage = RemovalStage.Searching;
        Text = "Geride kalan dosya ve kayıtlar aranıyor…";
        try
        {
            foreach (Finding finding in await _computer.FindAppLeftoversAsync(App, cancellation))
            {
                Rows.Add(new FindingRow(finding, _computer, _prompts, IgnoreRow, Refresh));
            }
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            Stage = RemovalStage.Failed;
            Text = "Geride kalanlar aranırken bir sorun çıktı.";
            throw;
        }

        Stage = Rows.Count == 0 ? RemovalStage.Clean : RemovalStage.Found;
        Text = "Geride bir şey kalmadı.";
        Refresh();
    }

    private async Task DeleteSelectedAsync()
    {
        await _flow.DeleteAsync([.. Rows.Where(row => row.IsSelected).Select(row => (row, row.Finding))], row => Rows.Remove(row));
        Refresh();
    }

    private void IgnoreRow(FindingRow row)
    {
        int index = Rows.IndexOf(row);
        Rows.RemoveAt(index);
        Refresh();
        row.StopSuggesting(() =>
        {
            Rows.Insert(Math.Min(index, Rows.Count), row);
            Stage = RemovalStage.Found;
            Refresh();
        });
    }

    /// <summary>Satırlar ya da işaretler değişince yazıları yeniler.</summary>
    private void Refresh()
    {
        if (Rows.Count > 0)
        {
            long bytes = Rows.Sum(row => row.Finding.Size);
            Text = $"Geride {Format.Number(Rows.Count)} parça kaldı{(bytes == 0 ? "" : $", toplam {Format.Size(bytes)}")}. "
                + "Silmek istediklerini seç; seçmediklerine dokunulmaz.";
        }
        else if (Stage == RemovalStage.Found)
        {
            Stage = RemovalStage.Clean;
            Text = "Geride başka bir şey kalmadı.";
        }

        FindingRow[] selected = [.. Rows.Where(row => row.IsSelected)];
        Selection.Update(selected.Length, selected.Sum(row => row.Finding.Size));
        Raise(nameof(HasManyRows));
        Raise(nameof(IsSelectable));
        Raise(nameof(IsSelected));
    }

    private static string DescribeWaiting(UninstallStart uninstall) => uninstall.Route switch
    {
        UninstallRoute.Steam => "Steam'in oyunu kaldırması bekleniyor.",
        UninstallRoute.Epic => "Oyunu Epic Games Launcher'ın kitaplığından kaldırman bekleniyor.",
        UninstallRoute.WindowsList => "Programı Windows'un uygulama listesinden kaldırman bekleniyor.",
        _ => "Kaldırıcının bitmesi bekleniyor.",
    } + " Ardından geride kalanlar aranacak. Vazgeçtiysen beklemeyi bırak.";
}
