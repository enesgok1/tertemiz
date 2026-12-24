using System.Collections.ObjectModel;
using Tertemiz.App.Controls;
using Tertemiz.App.Mvvm;
using Tertemiz.Core.Model;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

/// <summary>Sonuçlardaki bir başlık ve altındaki satırlar.</summary>
public sealed class FindingGroup : Observable
{
    private readonly CategoryInfo _info;

    public FindingGroup(CategoryInfo info, IEnumerable<FindingRow> rows)
    {
        ArgumentNullException.ThrowIfNull(info);
        _info = info;
        Rows = [.. rows];
        IsExpanded = info.Category == FindingCategory.Cheats;
    }

    public FindingCategory Category => _info.Category;

    public string Title => _info.Title;

    public string Description => _info.Description;

    public string Icon => Category switch
    {
        FindingCategory.Cheats => Glyphs.Bug,
        FindingCategory.Leftovers => Glyphs.History,
        FindingCategory.BrokenEntries => Glyphs.BrokenLink,
        FindingCategory.SystemJunk => Glyphs.Windows,
        FindingCategory.BrowserCache => Glyphs.Browser,
        FindingCategory.AppCache => Glyphs.Apps,
        FindingCategory.ShaderCache => Glyphs.Chip,
        FindingCategory.DeveloperCache => Glyphs.Code,
        FindingCategory.OldDownloads => Glyphs.Download,
        _ => Glyphs.Bin,
    };

    public ObservableCollection<FindingRow> Rows { get; }

    public long Size => Rows.Sum(row => row.Finding.Size);

    /// <summary>"12 öğe" ya da "12 öğe, 3 seçili".</summary>
    public string CountText
    {
        get;
        private set => Set(ref field, value);
    } = "";

    /// <summary>Boyutu; kayıt gibi yer kaplamayanlarda boş.</summary>
    public string SizeText
    {
        get;
        private set => Set(ref field, value);
    } = "";

    /// <summary>En büyük başlığa göre boyutu, 0 ile 1 arası.</summary>
    public double Share
    {
        get;
        private set => Set(ref field, value);
    }

    public bool IsExpanded
    {
        get;
        set => Set(ref field, value);
    }

    public bool IsSelectable => Rows.Any(row => row.IsSelectable);

    /// <summary>Hepsi seçiliyse doğru, hiçbiri değilse yanlış, bir kısmıysa null.</summary>
    public bool? IsSelected
    {
        get
        {
            int selected = Rows.Count(row => row.IsSelected);
            return selected == 0 ? false : selected == Rows.Count(row => row.IsSelectable) ? true : null;
        }

        set
        {
            foreach (FindingRow row in Rows)
            {
                row.IsSelected = value == true;
            }
        }
    }

    /// <summary>Ekran okuyucunun başlık için okuduğu.</summary>
    public string Announcement => string.Join(", ", new[] { Title, SizeText, CountText }.Where(text => text.Length > 0));

    public void Refresh(long largest)
    {
        long size = Size;
        SizeText = size == 0 ? "" : Format.Size(size);
        Share = largest == 0 ? 0 : (double)size / largest;
        RefreshSelection();
    }

    public void RefreshSelection()
    {
        int selected = Rows.Count(row => row.IsSelected);
        CountText = $"{Format.Number(Rows.Count)} öğe" + (selected == 0 ? "" : $", {Format.Number(selected)} seçili");
        Raise(nameof(IsSelected));
        Raise(nameof(IsSelectable));
        Raise(nameof(Announcement));
    }
}
