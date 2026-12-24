using System.Windows.Input;
using Tertemiz.App.Mvvm;
using Tertemiz.Core.Settings;

namespace Tertemiz.App.Pages;

/// <summary>Kullanıcının "bir daha önerme" dediği öğe.</summary>
public sealed class IgnoredRow(IgnoredItem item, Action<IgnoredItem> restore)
{
    public IgnoredItem Item { get; } = item;

    /// <summary>Ekran okuyucu, hangi öğenin düğmesinde olduğunu da söyler.</summary>
    public string RestoreAnnouncement { get; } = $"Yeniden öner: {item.Title}";

    public ICommand Restore { get; } = new Command(() => restore(item));
}
