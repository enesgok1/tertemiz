using System.IO;
using System.Windows.Input;
using Tertemiz.App.Controls;
using Tertemiz.App.Mvvm;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Space;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

public enum SpaceStage
{
    Reading,
    Drives,
    Mapping,
    Map,
    Failed,
}

/// <summary>Diskleri neyin doldurduğu: doluluk ve sağlık, Windows'un kendi tuttuğu yerler, klasör klasör yer haritası.</summary>
public sealed class SpacePageModel : PageModel
{
    private const string StorageSettings = "ms-settings:storagesense";
    private const string RestoreSettings = "SystemPropertiesProtection.exe";
    private const int GrowthCount = 5;

    private readonly IComputer _computer;
    private readonly Prompts _prompts;

    /// <summary>Kökten açık klasöre kadar olanlar; yollar diskin köküne göre.</summary>
    private readonly List<(SpaceFolder Folder, string Path)> _trail = [];
    private ComparedMap? _map;
    private WindowsSpace? _windows;
    private bool _wasRead;

    public SpacePageModel(IComputer computer, Prompts prompts)
        : base(PageKind.Space, "Yer haritası", Glyphs.PieChart)
    {
        _computer = computer;
        _prompts = prompts;
        Read = new AsyncCommand(ReadAsync);
        MapAgain = new AsyncCommand(() => MapAsync(_map!.Map.Drive));
        Up = new Command(GoUp);
        RestartElevated = new Command(() => _computer.RestartElevated(Kind));
    }

    public SpaceStage Stage
    {
        get;
        private set => Set(ref field, value);
    }

    public SearchStatus Status { get; } = new();

    public IReadOnlyList<SpaceDriveCard> Drives
    {
        get;
        private set => Set(ref field, value);
    } = [];

    /// <summary>Arızalanan ama hiçbir sürücü harfiyle eşleşmediği için kartı olmayan disk; yoksa null.</summary>
    public string? DiskWarning
    {
        get;
        private set => Set(ref field, value);
    }

    public IReadOnlyList<WindowsSpaceRow> WindowsRows
    {
        get;
        private set => Set(ref field, value);
    } = [];

    /// <summary>İlki <see cref="SpaceHead"/>, sonra klasör ve dosyalar, sonda tek tek gösterilmeyenler.</summary>
    public IReadOnlyList<object> Items
    {
        get;
        private set => Set(ref field, value);
    } = [];

    /// <summary>Açık klasörün tam yolu.</summary>
    public string Place { get; private set; } = "";

    /// <summary>"214 GB · 312.000 dosya" gibi.</summary>
    public string PlaceSummary { get; private set; } = "";

    public string? PlaceNote { get; private set; }

    public string UpText => _trail.Count > 1 ? "Üst klasöre çık" : "Disklere dön";

    /// <summary>Büyüyenler yalnızca diskin kökünde gösterilir.</summary>
    public bool IsAtRoot => _trail.Count == 1;

    public IReadOnlyList<GrowthRow> Growth { get; private set; } = [];

    public string GrowthSummary { get; private set; } = "";

    /// <summary>İzin olmadığı için bakılamayan klasörler varsa ve yönetici olmak buna yarayacaksa dolu.</summary>
    public string? AdminNotice { get; private set; }

    public ICommand Read { get; }

    public ICommand MapAgain { get; }

    public ICommand Up { get; }

    public ICommand RestartElevated { get; }

    /// <summary>Okuma birkaç saniye sürebildiği için yalnızca ilk açılışta yapılır; sonrası "Yenile" düğmesinde.</summary>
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
        Stage = SpaceStage.Reading;
        try
        {
            SpaceOverview overview = await _computer.ReadSpaceAsync();
            Drives =
            [
                .. overview.Drives.Select(drive => new SpaceDriveCard(
                    drive,
                    overview.Disks.Where(disk => disk.Drives.Contains(drive.Usage.Name)).MaxBy(disk => disk.Condition),
                    MapAsync)),
            ];
            DiskHealth[] unseen =
            [
                .. overview.Disks.Where(disk => disk.Condition is DiskCondition.Failing or DiskCondition.WornOut
                    && !overview.Drives.Any(drive => disk.Drives.Contains(drive.Usage.Name))),
            ];
            DiskWarning = unseen.Length == 0
                ? null
                : $"Değiştirilmesi gerekebilecek disk: {string.Join(", ", unseen.Select(disk => disk.Model))}. Önemli dosyalarını yedekle.";
            _windows = overview.Windows;
            ShowWindows(overview.Windows.Hibernation.FileBytes > 0);
            Stage = SpaceStage.Drives;
        }
        catch
        {
            Stage = SpaceStage.Failed;
            throw;
        }
    }

    /// <param name="hasHibernation">Dosyası olmasa da satır gösterilsin mi? Az önce kapatan kullanıcı geri açabilsin.</param>
    private void ShowWindows(bool hasHibernation)
    {
        (long old, Hibernation hibernation, long? restore) = _windows!;
        var rows = new List<WindowsSpaceRow>();
        if (old >= SpaceHistory.Noticeable)
        {
            rows.Add(new WindowsSpaceRow(
                "Eski Windows ve güncelleme dosyaları",
                Format.Size(old),
                "Son güncellemeden sonra bir sorun yaşamıyorsan silebilirsin; önceki sürüme dönüş yolu kapanır. Açılan ekranda \"Geçici dosyalar\"a gir.",
                "Depolama ayarlarını aç",
                Glyphs.OpenOutside,
                OpenWindows(StorageSettings)));
        }

        if (hasHibernation)
        {
            rows.Add(DescribeHibernation(hibernation));
        }

        if (restore != 0)
        {
            rows.Add(new WindowsSpaceRow(
                "Geri yükleme noktaları",
                restore is { } bytes ? Format.Size(bytes) : "Bilinmiyor",
                "Bir sorun çıkarsa Windows'u eski bir güne döndürmeye yarar. Açık kalması iyi olur; çok yer tutuyorsa ayırdığı yeri küçültebilirsin."
                    + (restore is null ? " Ne kadar yer kapladığını Windows yalnızca yöneticiye söyler." : ""),
                "Ayarlarını aç",
                Glyphs.OpenOutside,
                OpenWindows(RestoreSettings)));
        }

        WindowsRows = rows;
    }

    private WindowsSpaceRow DescribeHibernation(Hibernation state)
    {
        const string Title = "Hazırda bekletme dosyası";
        string size = Format.Size(state.FileBytes);
        if (state is { IsOn: false, FileBytes: 0 })
        {
            return new WindowsSpaceRow(
                Title, "Kapalı", "Yer kaplamıyor. Hızlı başlatmayı ya da hazırda bekletmeyi özlersen yeniden açabilirsin.",
                "Yeniden aç", Glyphs.Undo, new AsyncCommand(() => SetHibernationAsync(true)));
        }

        string text = state.IsOn
            ? "Windows'un hızlı açılması ve bilgisayarın hazırda bekletilmesi için kullanılır. Kapatırsan bu yer boşalır, açılış biraz uzayabilir."
            : "Hazırda bekletme kapalı ama dosyası kalmış. Silinmesinin bir zararı yok.";
        return _computer.IsElevated
            ? new WindowsSpaceRow(
                Title, size, text, state.IsOn ? "Kapat" : "Dosyayı sil", state.IsOn ? Glyphs.Power : Glyphs.Bin,
                new AsyncCommand(() => TurnOffHibernationAsync(state)))
            : new WindowsSpaceRow(
                Title, size, text + " Bunun için Tertemiz'in yönetici olarak açılması gerekir.",
                "Yönetici olarak yeniden başlat", Glyphs.Admin, RestartElevated);
    }

    private async Task TurnOffHibernationAsync(Hibernation state)
    {
        string size = Format.Size(state.FileBytes);
        Question question = state.IsOn
            ? new Question(
                "Hazırda bekletme kapatılsın mı?",
                $"Windows, {size} yer kaplayan dosyasını siler. Bilgisayar artık hazırda bekletilemez, hızlı başlatma da kapanır. İstediğinde buradan yeniden açabilirsin.",
                "Kapat")
            : new Question("Kalan dosya silinsin mi?", $"Windows'un artık kullanmadığı dosya silinir, {size} yer açılır.", "Dosyayı sil");
        if (await _prompts.AskAsync(question))
        {
            await SetHibernationAsync(false);
        }
    }

    private async Task SetHibernationAsync(bool isOn)
    {
        long before = _windows!.Hibernation.FileBytes;
        Hibernation after = await _computer.SetHibernationAsync(isOn);
        _windows = _windows with { Hibernation = after };
        ShowWindows(hasHibernation: true);
        _prompts.Notify((isOn, after) switch
        {
            (true, { IsOn: true }) => "Hazırda bekletme yeniden açıldı.",
            (true, _) => "Hazırda bekletme açılamadı. Bu bilgisayar desteklemiyor olabilir.",
            (false, { IsOn: false, FileBytes: 0 }) => $"{Format.Size(before)} yer açıldı.",
            _ => "Windows dosyayı silmedi. Bilgisayarı yeniden başlatıp tekrar dene.",
        });
    }

    private Command OpenWindows(string target) => new(() =>
    {
        if (!_computer.Open(target))
        {
            _prompts.Notify("Windows ayarları açılamadı.");
        }
    });

    private async Task MapAsync(DriveUsage drive)
    {
        SpaceStage before = Stage;
        Stage = SpaceStage.Mapping;
        try
        {
            bool isDone = await Status.RunAsync(async (progress, cancellation) =>
                ShowMap(await _computer.MapDriveAsync(drive, progress, cancellation)));
            Stage = isDone ? SpaceStage.Map : before;
        }
        catch (IOException)
        {
            Stage = before;
            _prompts.Notify($"{drive.Name} diski okunamadı. Takılı ve açık olduğundan emin olup tekrar dene.");
        }
        catch
        {
            Stage = before;
            throw;
        }
    }

    private void ShowMap(ComparedMap compared)
    {
        _map = compared;
        SpaceMap map = compared.Map;
        AdminNotice = map.UnreadableFolders == 0 || _computer.IsElevated
            ? null
            : $"{Format.Number(map.UnreadableFolders)} klasöre izin olmadığı için bakılamadı. Onları da saymak için Tertemiz'i yönetici olarak aç.";
        Growth = compared.Before is null
            ? []
            :
            [
                .. SpaceHistory.FindGrowth(map, compared.Before)
                    .Take(GrowthCount)
                    .Select(grown => new GrowthRow(FullPath(grown.Path), Format.Size(grown.Bytes), new Command(() => GoTo(grown.Path)))),
            ];
        GrowthSummary = compared.Before switch
        {
            null => "İlk harita bu. Sonraki haritada hangi klasörlerin büyüdüğünü burada göreceksin.",
            { } before when Growth.Count == 0 => $"Karşılaştırılan harita: {Format.Date(before.MadeAt)}. O günden beri belirgin büyüyen klasör yok.",
            { } before => $"Karşılaştırılan harita: {Format.Date(before.MadeAt)}.",
        };
        GoTo("");
    }

    /// <summary>Haritada verilen klasörü açar.</summary>
    private void GoTo(string path)
    {
        _trail.Clear();
        _trail.Add((_map!.Map.Root, ""));
        foreach (string name in path.Split('\\', StringSplitOptions.RemoveEmptyEntries))
        {
            (SpaceFolder folder, string above) = _trail[^1];
            _trail.Add((folder.Entries.OfType<SpaceFolder>().First(child => child.Name == name), Path.Join(above, name)));
        }

        ShowFolder();
    }

    private void GoUp()
    {
        if (_trail.Count > 1)
        {
            _trail.RemoveAt(_trail.Count - 1);
            ShowFolder();
        }
        else
        {
            Stage = SpaceStage.Drives;
        }
    }

    private void ShowFolder()
    {
        (SpaceFolder folder, string path) = _trail[^1];
        Place = FullPath(path);
        PlaceSummary = $"{Format.Size(folder.Bytes)} · {Format.Number(folder.Files)} dosya";
        PlaceNote = IsAtRoot ? null : _computer.DescribePlace(Place);
        long largest = folder.Entries.Select(entry => entry.Bytes).DefaultIfEmpty().Max();
        var items = new List<object> { new SpaceHead(this) };
        items.AddRange(folder.Entries.Select(entry =>
        {
            string inside = Path.Join(path, entry.Name);
            var child = entry as SpaceFolder;
            long growth = child is not null && _map!.Before is { } before ? SpaceHistory.GrowthOf(child, inside, before) : 0;
            return new SpaceRow(
                entry, FullPath(inside), (double)entry.Bytes / largest, growth, child is null ? null : () => GoTo(inside), _computer, _prompts);
        }));
        if (folder.SmallCount > 0)
        {
            items.Add(new SpaceRest(
                $"{Format.Number(folder.SmallCount)} küçük klasör ve dosya",
                Format.Size(folder.SmallBytes),
                $"Her biri {Format.Size(SpaceMapper.MinimumBytes)} boyutundan küçük olduğu için tek tek gösterilmez."));
        }

        if (IsAtRoot && _map!.Map.HiddenBytes >= SpaceMapper.MinimumBytes)
        {
            items.Add(new SpaceRest(
                "Dosyalarda görünmeyen yer",
                Format.Size(_map.Map.HiddenBytes),
                "Geri yükleme noktaları, diskin kendi kayıtları, güncellemeler için ayrılan yer ve bakılamayan klasörler."));
        }

        Items = items;
    }

    private string FullPath(string path) => _map!.Map.Drive.Name + '\\' + path;
}
