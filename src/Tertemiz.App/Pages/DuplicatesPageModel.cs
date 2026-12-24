using System.Collections.ObjectModel;
using System.Windows.Input;
using Tertemiz.App.Controls;
using Tertemiz.App.Mvvm;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Files;
using Tertemiz.Core.Model;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

/// <summary>Aranacak klasörlerden biri ve onu listeden çıkaran düğme.</summary>
public sealed record SearchFolder(string Path, ICommand Remove);

/// <summary>İçeriği birebir aynı olan dosyalar.</summary>
public sealed class DuplicatesPageModel : FileSearchModel
{
    private const long Mega = 1L << 20;

    public DuplicatesPageModel(IComputer computer, Prompts prompts, CleanupFlow flow)
        : base(PageKind.Duplicates, "Kopya dosyalar", Glyphs.Copy, computer, prompts, flow)
    {
        ArgumentNullException.ThrowIfNull(computer);
        AddFolder = new AsyncCommand(AddFolderAsync);
        SelectExtras = new Command(() => ChangeSelection(() =>
        {
            foreach (DuplicateGroupCard group in Groups)
            {
                group.SelectExtras();
            }
        }));
        ClearSelection = new Command(() => ChangeSelection(() =>
        {
            foreach (FileRow row in Rows)
            {
                row.IsSelected = false;
            }
        }));
        foreach (string folder in computer.DefaultSearchFolders)
        {
            Add(folder);
        }
    }

    public ObservableCollection<SearchFolder> Folders { get; } = [];

    public Choices<long> Minimum { get; } = new([new(Mega, "1 MB"), new(10 * Mega, "10 MB"), new(100 * Mega, "100 MB")], Mega);

    public ICommand AddFolder { get; }

    /// <summary>Her gruptan önerilen kopyayı bırakıp kalanları işaretler.</summary>
    public ICommand SelectExtras { get; }

    public ICommand ClearSelection { get; }

    protected override IEnumerable<FileRow> Rows => Groups.SelectMany(group => group.Rows);

    private IEnumerable<DuplicateGroupCard> Groups => Items.OfType<DuplicateGroupCard>();

    protected override bool CanStart()
    {
        if (Folders.Count > 0)
        {
            return true;
        }

        Prompts.Notify("Önce aranacak bir klasör ekle.");
        return false;
    }

    protected override async Task<IEnumerable<object>> FindAsync(IProgress<SearchProgress> progress, CancellationToken cancellation)
    {
        IReadOnlyList<DuplicateGroup> groups = await Computer.FindDuplicatesAsync(
            [.. Folders.Select(folder => folder.Path)], Minimum.Value, progress, cancellation);
        return groups.Select(group => new DuplicateGroupCard(group, Computer, Prompts, UpdateSelection));
    }

    protected override IReadOnlyList<(FileRow Row, Finding Finding)> ReadSelected() => [.. Groups.SelectMany(group => group.ReadSelected())];

    protected override void Remove(FileRow row)
    {
        var copy = (DuplicateRow)row;
        Groups.First(group => group.Rows.Contains(copy)).Remove(copy);
    }

    protected override string Summarize()
    {
        // Tek dosyası kalan grup artık kopya değildir.
        foreach (DuplicateGroupCard single in Groups.Where(group => group.Rows.Count < 2).ToArray())
        {
            Items.Remove(single);
        }

        DuplicateGroupCard[] groups = [.. Groups];
        return $"{Format.Number(groups.Length)} dosyanın fazla kopyaları {Format.Size(groups.Sum(group => group.WastedBytes))} yer kaplıyor.";
    }

    private async Task AddFolderAsync()
    {
        if (Computer.PickFolder() is not { } folder)
        {
            return;
        }

        if (Folders.Any(existing => string.Equals(existing.Path, folder, StringComparison.OrdinalIgnoreCase)))
        {
            Prompts.Notify("Bu klasör zaten listede.");
        }
        else if (!await Computer.CanSearchAsync(folder))
        {
            Prompts.Notify("Burada kopya aranmaz: Windows ve program klasörlerindeki aynı dosyaların hepsi gereklidir.");
        }
        else
        {
            Add(folder);
        }
    }

    private void Add(string folder)
    {
        SearchFolder? entry = null;
        entry = new SearchFolder(folder, new Command(() => Folders.Remove(entry!)));
        Folders.Add(entry);
    }
}
