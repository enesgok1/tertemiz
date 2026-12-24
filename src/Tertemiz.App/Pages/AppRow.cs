using System.Windows.Input;
using Tertemiz.App.Controls;
using Tertemiz.App.Mvvm;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Programs;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

/// <summary>Programlar sayfasındaki bir satır: kurulu program, oyun ya da yardımcı parça.</summary>
public sealed class AppRow
{
    /// <summary>Bu kadar gündür açılmayan program "uzun süredir açılmadı" sayılır.</summary>
    private const int UnusedDays = 90;

    private readonly string _searchText;

    /// <param name="knowsRuns">Açılış zamanları okunabildi mi? Okunamadıysa her satırda "bilinmiyor" yazmaz, sayfa başta söyler.</param>
    /// <param name="largest">Listedeki en büyük boyut; çubuklar ona göre çizilir.</param>
    public AppRow(InstalledApp app, bool knowsRuns, long largest, IComputer computer, Prompts prompts, Func<AppRow, Task> uninstall)
    {
        ArgumentNullException.ThrowIfNull(app);
        App = app;
        DateTime now = DateTime.Now;
        IsUnused = app.LastRun is { } run && (now - run).TotalDays > UnusedDays;
        Details = string.Join(" · ", DescribeParts(app, knowsRuns, now));
        Share = largest == 0 ? 0 : (double)(app.Size ?? 0) / largest;
        _searchText = TextFold.Compact($"{app.Name} {app.Publisher}");
        Uninstall = new AsyncCommand(() => uninstall(this));
        if (app.Folder is { } folder)
        {
            ShowInFolder = PathCommands.Show(folder, computer, prompts);
            CopyLocation = PathCommands.Copy(folder, computer, prompts);
        }
    }

    public InstalledApp App { get; }

    public string Name => App.Name;

    public string Icon => App.Kind switch
    {
        AppKind.Game => Glyphs.Game,
        AppKind.Component => Glyphs.Chip,
        _ => Glyphs.Apps,
    };

    /// <summary>Yayımcısı ve son açılışı, tek satırda.</summary>
    public string Details { get; }

    /// <summary>Boyutu; bilinmiyorsa boş (nedeni <see cref="Details"/> içinde yazar).</summary>
    public string Size => App.Size is { } size ? Format.Size(size) : "";

    /// <summary>Listenin en büyüğüne göre boyutu, 0 ile 1 arası.</summary>
    public double Share { get; }

    /// <summary>Üç aydan uzun süredir açılmadığı biliniyor. Açılışı bilinmeyen program için yanlıştır.</summary>
    public bool IsUnused { get; }

    public string? BadgeText => IsUnused ? "Uzun süredir açılmadı" : null;

    public string? Caution => App.IsAntiCheat ? "Oyun korumasıyla ilgili: kaldırırsan onu isteyen oyunlar açılmayabilir." : null;

    public ICommand Uninstall { get; }

    /// <summary>Klasörü bilinmiyorsa null.</summary>
    public ICommand? ShowInFolder { get; }

    public ICommand? CopyLocation { get; }

    /// <param name="compactQuery"><see cref="TextFold.Compact"/> biçiminde aranan.</param>
    public bool Matches(string compactQuery) => _searchText.Contains(compactQuery, StringComparison.Ordinal);

    private static IEnumerable<string> DescribeParts(InstalledApp app, bool knowsRuns, DateTime now)
    {
        if (app.Kind == AppKind.Component)
        {
            yield return "Yardımcı parça";
        }

        if (app.Publisher is { } publisher)
        {
            yield return publisher;
        }

        if (app.LastRun is { } run)
        {
            yield return $"Son açılış: {Format.Ago(run, now)}";
        }
        else if (knowsRuns && app.Kind != AppKind.Component)
        {
            yield return "Son açılışı bilinmiyor";
        }

        if (app.Size is null)
        {
            yield return "Boyutu bilinmiyor";
        }
        else if (app.IsSizeEstimated)
        {
            yield return "Boyutu yaklaşık";
        }
    }
}

/// <summary>Başlat menüsünde kısayolu olmayan parçalar. Listenin sonunda, kapalı durur: çoğu başka programlara gerekir.</summary>
public sealed class ComponentSection(Action onExpandedChanged) : Observable
{
    public string CountText
    {
        get;
        private set => Set(ref field, value);
    } = "";

    public bool IsExpanded
    {
        get;
        set
        {
            if (Set(ref field, value))
            {
                onExpandedChanged();
            }
        }
    }

    public void Update(IReadOnlyCollection<AppRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        long bytes = rows.Sum(row => row.App.Size ?? 0);
        CountText = $"{Format.Number(rows.Count)} parça" + (bytes == 0 ? "" : $", {Format.Size(bytes)}");
    }
}
