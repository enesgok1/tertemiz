using System.Collections.ObjectModel;
using Tertemiz.App.Mvvm;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Files;
using Tertemiz.Core.Model;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

/// <summary>Birbirinin aynısı olan dosyalar, tek kartta. Biri her zaman işaretsiz kalır.</summary>
public sealed class DuplicateGroupCard : Observable
{
    private readonly Action _onSelectionChanged;
    private DuplicateGroup _group;

    public DuplicateGroupCard(DuplicateGroup group, IComputer computer, Prompts prompts, Action onSelectionChanged)
    {
        ArgumentNullException.ThrowIfNull(group);
        _group = group;
        _onSelectionChanged = onSelectionChanged;
        Rows = [.. group.Files.Select((file, index) => new DuplicateRow(file, index == 0, computer, prompts, OnRowChanged))];
        Name = Rows[0].Name;
        Icon = FileRow.IconOf(FileKinds.Of(Name));
    }

    public string Name { get; }

    public string Icon { get; }

    public ObservableCollection<DuplicateRow> Rows { get; }

    /// <summary>Tek kopya bırakılırsa boşalacak yer.</summary>
    public long WastedBytes => _group.WastedBytes;

    public string WastedText => $"{Format.Size(WastedBytes)} fazla";

    /// <summary>"3 aynı dosya, her biri 2 GB" gibi.</summary>
    public string CountText => $"{Format.Number(Rows.Count)} aynı dosya, her biri {Format.Size(_group.FileSize)}";

    internal void SelectExtras()
    {
        foreach (DuplicateRow row in Rows)
        {
            row.IsSelected = _group.Extras.Contains(row.File);
        }
    }

    internal IEnumerable<(FileRow Row, Finding Finding)> ReadSelected()
    {
        DuplicateRow[] selected = [.. Rows.Where(row => row.IsSelected)];
        return selected.Zip<FileRow, Finding>(_group.ToFindings([.. selected.Select(row => row.File)]));
    }

    internal void Remove(DuplicateRow row)
    {
        Rows.Remove(row);
        _group = new DuplicateGroup([.. Rows.Select(left => left.File)]);
        ProtectLastCopy();
        Raise(nameof(CountText));
        Raise(nameof(WastedText));
    }

    private void OnRowChanged()
    {
        ProtectLastCopy();
        _onSelectionChanged();
    }

    /// <summary>Kalan tek işaretsiz satır artık işaretlenemez: bütün kopyalar birden silinemez.</summary>
    private void ProtectLastCopy()
    {
        DuplicateRow[] kept = [.. Rows.Where(row => !row.IsSelected)];
        foreach (DuplicateRow row in Rows)
        {
            row.IsLastCopy = kept is [DuplicateRow last] && row == last;
        }
    }
}

/// <summary>Kopyalardan biri. Adları çoğu kez aynı olduğu için klasörü öne çıkar.</summary>
public sealed class DuplicateRow(DuplicateFile file, bool isSuggested, IComputer computer, Prompts prompts, Action onSelectionChanged)
    : FileRow(file.Stamp, file.LastActivity, isSelectable: true, computer, prompts, onSelectionChanged)
{
    public DuplicateFile File { get; } = file;

    /// <summary>"tatil (1).mp4 · Son hareket: 6 ay önce" gibi.</summary>
    public string Details => $"{Name} · {ActivityText}";

    public string? BadgeText => isSuggested ? "Bu kalsın" : File.InProject ? "Projenin parçası" : null;

    public bool IsLastCopy
    {
        get;
        set
        {
            if (Set(ref field, value))
            {
                IsSelectable = !value;
            }
        }
    }

    /// <summary>Ekran okuyucunun satır için okuduğu.</summary>
    public string Announcement => string.Join(", ", new[] { Folder, Name, BadgeText }.OfType<string>());
}
