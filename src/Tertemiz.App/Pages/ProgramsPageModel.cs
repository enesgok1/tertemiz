using System.Collections.ObjectModel;
using System.Windows.Input;
using Tertemiz.App.Controls;
using Tertemiz.App.Mvvm;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Programs;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

public enum ProgramsStage
{
    Reading,
    Ready,
    Failed,
}

public enum AppOrder
{
    Largest,
    Unused,
    Name,
}

/// <summary>Listenin ilk öğesi: sayfa başlığı, kaldırılmakta olanlar, arama kutusu. Liste kaydırılınca onlar da kayar.</summary>
public sealed record ProgramsHead(ProgramsPageModel Page);

/// <summary>Listenin son öğesi: burada olmayan uygulamaların yeri.</summary>
public sealed record ProgramsFoot(ProgramsPageModel Page);

/// <summary>Kurulu programlar ve oyunlar: kapladıkları yer, son açılışları, kaldırılmaları ve kaldırınca geride kalanlar.</summary>
public sealed class ProgramsPageModel : PageModel
{
    private const string WindowsAppList = "ms-settings:appsfeatures";

    private static readonly StringComparer ByName = StringComparer.Create(Format.Turkish, ignoreCase: true);

    private readonly IComputer _computer;
    private readonly Prompts _prompts;
    private readonly CleanupFlow _flow;
    private readonly ProgramsHead _head;
    private readonly ProgramsFoot _foot;
    private readonly ComponentSection _components;
    private List<AppRow> _rows = [];
    private bool _wasRead;

    public ProgramsPageModel(IComputer computer, Prompts prompts, CleanupFlow flow)
        : base(PageKind.Programs, "Programlar", Glyphs.Apps)
    {
        _computer = computer;
        _prompts = prompts;
        _flow = flow;
        _head = new ProgramsHead(this);
        _foot = new ProgramsFoot(this);
        _components = new ComponentSection(ShowRows);
        Order = new Choices<AppOrder>(
            [
                new(AppOrder.Largest, "En büyük"),
                new(AppOrder.Unused, "Uzun süredir açılmayan"),
                new(AppOrder.Name, "Ada göre"),
            ],
            AppOrder.Largest,
            _ => ShowRows());
        Read = new AsyncCommand(ReadAsync);
        RestartElevated = new Command(() => _computer.RestartElevated(Kind));
        OpenWindowsList = new Command(OpenWindowsAppList);
    }

    public ProgramsStage Stage
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>Okumanın ilerlemesi, 0 ile 1 arası.</summary>
    public double Progress
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>
    /// Sayfa başlığı, satırlar ve sayfa sonu. Liste yenisiyle değiştirilmez, yerinde güncellenir: arama kutusu da
    /// listenin içinde olduğundan yazarken odağını kaybederdi.
    /// </summary>
    public ObservableCollection<object> Items { get; } = [];

    /// <summary>"32 program ve 11 oyun, toplam 412 GB." gibi; liste boşsa null.</summary>
    public string? Summary
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>Uzun süredir açılmayanların sayısı ve boyutu; yoksa null.</summary>
    public string? UnusedSummary
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>Yönetici olarak açılırsa nelerin değişeceği; zaten öyleyse null.</summary>
    public string? AdminNotice => _computer.IsElevated
        ? null
        : "Tertemiz'i yönetici olarak açarsan programların son ne zaman açıldığı da görünür, "
            + "kaldırdığın programlardan kalanların hepsi silinebilir.";

    /// <summary>Yönetici olarak açıkken de açılış zamanları okunamıyorsa nedeni.</summary>
    public string? RunNotice
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>Kaldırılmakta olan ya da yeni kaldırılmış programlar, sonuncusu önde.</summary>
    public ObservableCollection<RemovalCard> Removals { get; } = [];

    public Choices<AppOrder> Order { get; }

    /// <summary>Arama kutusuna yazılan.</summary>
    public string Query
    {
        get;
        set
        {
            if (Set(ref field, value))
            {
                ShowRows();
            }
        }
    } = "";

    /// <summary>Arama kutusu ve sıralama; liste boşsa gizlenir.</summary>
    public bool HasApps
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>Aramaya uyan yok.</summary>
    public bool HasNoMatch
    {
        get;
        private set => Set(ref field, value);
    }

    public ICommand Read { get; }

    public ICommand RestartElevated { get; }

    public ICommand OpenWindowsList { get; }

    /// <summary>Boyut ölçmek birkaç saniye sürebildiği için yalnızca ilk açılışta okunur; sonrası "Yenile" düğmesinde.</summary>
    public override async Task ShowAsync()
    {
        if (!_wasRead)
        {
            _wasRead = true;
            await ReadAsync();
        }
    }

    private async Task ReadAsync()
    {
        Stage = ProgramsStage.Reading;
        Progress = 0;
        try
        {
            AppList list = await _computer.ReadAppsAsync(new Progress<double>(ratio => Progress = ratio));
            long largest = list.Apps.Select(app => app.Size ?? 0).DefaultIfEmpty().Max();
            _rows = [.. list.Apps.Select(app => new AppRow(app, list.KnowsRuns, largest, _computer, _prompts, UninstallAsync))];
            RunNotice = _computer.IsElevated && !list.KnowsRuns && _rows.Count > 0
                ? "Bu bilgisayarda Windows, programların ne zaman açıldığını kaydetmiyor. Son açılış yalnızca Steam oyunlarında yazıyor."
                : null;
            ShowRows();
            Stage = ProgramsStage.Ready;
        }
        catch
        {
            Stage = ProgramsStage.Failed;
            throw;
        }
    }

    /// <summary>Aramaya ve sıralamaya göre satırları dizer. Ararken yardımcı parçalar da ötekilerin arasında görünür.</summary>
    private void ShowRows()
    {
        string query = TextFold.Compact(Query);
        AppRow[] found = [.. Sort(_rows.Where(row => row.Matches(query)))];
        ILookup<bool, AppRow> byKind = found.ToLookup(row => row.App.Kind == AppKind.Component);
        AppRow[] components = [.. byKind[true]];

        List<object> wanted = [_head];
        if (query.Length > 0)
        {
            wanted.AddRange(found);
        }
        else
        {
            wanted.AddRange(byKind[false]);
            if (components.Length > 0)
            {
                _components.Update(components);
                wanted.Add(_components);
                wanted.AddRange(_components.IsExpanded ? components : []);
            }
        }

        wanted.Add(_foot);
        Update(Items, wanted);
        HasApps = _rows.Count > 0;
        HasNoMatch = HasApps && found.Length == 0;
        Summarize();
    }

    private IEnumerable<AppRow> Sort(IEnumerable<AppRow> rows) => (Order.Value switch
    {
        AppOrder.Largest => rows.OrderByDescending(row => row.App.Size ?? -1),

        // Ne zaman açıldığı bilinmeyen program eski sayılmaz, sona kalır.
        AppOrder.Unused => rows.OrderBy(row => row.App.LastRun ?? DateTime.MaxValue),
        _ => rows.OrderBy(_ => 0),
    }).ThenBy(row => row.Name, ByName);

    private void Summarize()
    {
        AppRow[] apps = [.. _rows.Where(row => row.App.Kind != AppKind.Component)];
        int games = apps.Count(row => row.App.Kind == AppKind.Game);
        string[] counts =
        [
            .. apps.Length > games ? [$"{Format.Number(apps.Length - games)} program"] : (string[])[],
            .. games > 0 ? [$"{Format.Number(games)} oyun"] : (string[])[],
        ];
        Summary = apps.Length == 0
            ? null
            : $"{string.Join(" ve ", counts)}, {(apps.All(row => row.App.Size is not null) ? "" : "boyutu bilinenler ")}toplam {SizeOf(apps)}.";

        AppRow[] unused = [.. apps.Where(row => row.IsUnused)];
        UnusedSummary = unused.Length == 0
            ? null
            : $"{Format.Number(unused.Length)} tanesi 3 aydan uzun süredir açılmadı; {SizeOf(unused)} yer kaplıyor.";

        static string SizeOf(IEnumerable<AppRow> rows) => Format.Size(rows.Sum(row => row.App.Size ?? 0));
    }

    private async Task UninstallAsync(AppRow row)
    {
        InstalledApp app = row.App;
        if (!await _prompts.AskAsync(AskBefore(app)))
        {
            return;
        }

        // Hedef yoksa kullanıcı kendisi açar; Tertemiz yalnızca sonucu bekler.
        if (app.Uninstall.Target is not null && !await _computer.StartUninstallAsync(app))
        {
            _prompts.Notify($"Kaldırıcı açılmadı: {app.Name}", "Windows'un listesini aç", OpenWindowsAppList);
            return;
        }

        // Kullanıcı kaldırıcıyı kapatıp yeniden açtıysa zaten bekleniyordur.
        if (Removals.Any(card => card.App.Id == app.Id && card.Stage == RemovalStage.Waiting))
        {
            return;
        }

        var removal = new RemovalCard(app, _computer, _prompts, _flow, OnRemoved, card => Removals.Remove(card));
        Removals.Insert(0, removal);
        Follow(removal);
    }

    /// <summary>Kaldırıcının bitmesi dakikalar sürebilir; düğme o kadar meşgul kalmaz. Hata uygulamanın genel yakalayıcısına gider.</summary>
    private static async void Follow(RemovalCard removal) => await removal.RunAsync();

    private void OnRemoved(RemovalCard removal)
    {
        _rows.RemoveAll(row => row.App.Id == removal.App.Id);
        ShowRows();
    }

    private void OpenWindowsAppList()
    {
        if (!_computer.Open(WindowsAppList))
        {
            _prompts.Notify("Windows ayarları açılamadı.");
        }
    }

    /// <summary>Bazı kaldırıcılar hiçbir şey sormadan kaldırır; bu yüzden önce hep Tertemiz sorar.</summary>
    private static Question AskBefore(InstalledApp app)
    {
        (string how, string confirm) = app.Uninstall switch
        {
            { Route: UninstallRoute.Steam } => ("Steam açılacak; kaldırmayı orada onaylayacaksın.", "Steam'i aç"),
            { Route: UninstallRoute.Epic, Target: null } =>
                ("Tertemiz yönetici olarak açıkken Epic Games Launcher'ı açamaz. Onu kendin aç, oyunu kitaplığından kaldır.", "Beklemeye başla"),
            { Route: UninstallRoute.Epic } => ("Epic Games Launcher'ın kitaplığı açılacak; oyunu orada bulup kaldır.", "Kitaplığı aç"),
            { Route: UninstallRoute.WindowsList } => ("Windows'un uygulama listesi açılacak; programı orada bulup kaldır.", "Listeyi aç"),
            _ => ("Programın kendi kaldırıcısı açılacak. Bazı kaldırıcılar ayrıca sormaz, hemen kaldırır.", "Kaldırıcıyı aç"),
        };
        string? caution = app switch
        {
            { IsAntiCheat: true } => "Dikkat: Oyun korumasıyla ilgili. Kaldırırsan onu isteyen oyunlar açılmayabilir.",
            { Kind: AppKind.Component } => "Dikkat: Bu bir yardımcı parça. Başka programlar onu kullanıyorsa çalışmayabilir.",
            _ => null,
        };
        string detail = string.Join(Environment.NewLine + Environment.NewLine, new[]
        {
            caution,
            how,
            "Kaldırma bitince Tertemiz geride kalanları arayıp gösterir; sen seçmeden hiçbirini silmez.",
        }.OfType<string>());
        return new Question($"{app.Name} kaldırılsın mı?", detail, confirm, IsDestructive: false);
    }

    /// <summary>Listeyi istenen hale, kalan öğelere dokunmadan getirir.</summary>
    private static void Update(ObservableCollection<object> items, IReadOnlyList<object> wanted)
    {
        var kept = new HashSet<object>(wanted, ReferenceEqualityComparer.Instance);
        for (int index = items.Count - 1; index >= 0; index--)
        {
            if (!kept.Contains(items[index]))
            {
                items.RemoveAt(index);
            }
        }

        for (int index = 0; index < wanted.Count; index++)
        {
            object item = wanted[index];
            int current = items.IndexOf(item);
            if (current < 0)
            {
                items.Insert(index, item);
            }
            else if (current != index)
            {
                items.Move(current, index);
            }
        }
    }
}
