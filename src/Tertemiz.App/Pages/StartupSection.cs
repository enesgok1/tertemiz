using Tertemiz.App.Mvvm;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

/// <summary>Aynı öneriyi alan programlar.</summary>
public sealed class StartupSection(string title, string description, string icon, bool isExpanded, IReadOnlyList<StartupRow> rows) : Observable
{
    public string Title { get; } = title;

    public string Description { get; } = description;

    public string Icon { get; } = icon;

    public IReadOnlyList<StartupRow> Rows { get; } = rows;

    public string CountText { get; } = $"{Format.Number(rows.Count)} program";

    public bool IsExpanded
    {
        get;
        set => Set(ref field, value);
    } = isExpanded;

    /// <summary>Ekran okuyucunun başlık için okuduğu.</summary>
    public string Announcement => $"{Title}, {CountText}";
}
