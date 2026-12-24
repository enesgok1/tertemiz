using Tertemiz.App.Controls;
using Tertemiz.App.Mvvm;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Files;
using Tertemiz.Core.Model;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

/// <summary>Disklerde en çok yer kaplayan dosyalar.</summary>
public sealed class LargeFilesPageModel(IComputer computer, Prompts prompts, CleanupFlow flow)
    : FileSearchModel(PageKind.LargeFiles, "Büyük dosyalar", Glyphs.Disk, computer, prompts, flow)
{
    private const long Mega = 1L << 20;

    private long _searchedBytes;

    public Choices<long> Minimum { get; } = new([new(100 * Mega, "100 MB"), new(500 * Mega, "500 MB"), new(1024 * Mega, "1 GB")], 500 * Mega);

    /// <summary>Liste sınıra dayandıysa bunu söyler.</summary>
    public string? LimitNotice
    {
        get;
        private set => Set(ref field, value);
    }

    protected override IEnumerable<FileRow> Rows => Files;

    private IEnumerable<LargeFileRow> Files => Items.OfType<LargeFileRow>();

    protected override async Task<IEnumerable<object>> FindAsync(IProgress<SearchProgress> progress, CancellationToken cancellation)
    {
        _searchedBytes = Minimum.Value;
        IReadOnlyList<LargeFile> files = await Computer.FindLargeFilesAsync(_searchedBytes, progress, cancellation);
        LimitNotice = files.Count < LargeFileFinder.Limit
            ? null
            : $"Yalnızca en büyük {Format.Number(LargeFileFinder.Limit)} dosya listelendi.";
        return files.Select(file => new LargeFileRow(file, Computer, Prompts, UpdateSelection));
    }

    protected override IReadOnlyList<(FileRow Row, Finding Finding)> ReadSelected() =>
        [.. Files.Where(row => row.IsSelected).Select(row => (row, row.File.ToFinding()))];

    protected override void Remove(FileRow row) => Items.Remove(row);

    protected override string Summarize()
    {
        LargeFileRow[] rows = [.. Files];
        long largest = rows.Select(row => row.Bytes).DefaultIfEmpty().Max();
        foreach (LargeFileRow row in rows)
        {
            row.Share = (double)row.Bytes / largest;
        }

        LargeFileRow[] deletable = [.. rows.Where(row => row.IsSelectable)];
        return $"{Format.Size(_searchedBytes)} ve üstü {Format.Number(rows.Length)} dosya, toplam {Size(rows)}."
            + (deletable.Length == rows.Length ? "" : $" Buradan silebileceklerin: {Format.Number(deletable.Length)} dosya, {Size(deletable)}.");
    }

    private static string Size(IEnumerable<LargeFileRow> rows) => Format.Size(rows.Sum(row => row.Bytes));
}

/// <summary>Listedeki bir büyük dosya. Oyunlara, programlara ve Windows'a ait olanlar yalnızca bilgi verir.</summary>
public sealed class LargeFileRow(LargeFile file, IComputer computer, Prompts prompts, Action onSelectionChanged)
    : FileRow(file.Stamp, file.LastActivity, file.KeepReason is null, computer, prompts, onSelectionChanged)
{
    public LargeFile File { get; } = file;

    public string Icon => IconOf(File.Kind);

    public string Size => Format.Size(Bytes);

    /// <summary>"Video · Son hareket: 6 ay önce" gibi.</summary>
    public string Details => $"{FileKinds.Name(File.Kind)} · {ActivityText}";

    public string? KeepReason => File.KeepReason;

    /// <summary>En büyük dosyaya göre boyutu, 0 ile 1 arası.</summary>
    public double Share
    {
        get;
        set => Set(ref field, value);
    }

    /// <summary>Ekran okuyucunun satır için okuduğu.</summary>
    public string Announcement => $"{Name}, {Size}, {FileKinds.Name(File.Kind)}";
}
