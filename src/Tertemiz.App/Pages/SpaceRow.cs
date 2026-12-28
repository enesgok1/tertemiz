using System.Windows.Input;
using Tertemiz.App.Controls;
using Tertemiz.App.Mvvm;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Space;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

/// <summary>Haritada açık olan klasörün başlığı; listeyle birlikte kayar.</summary>
public sealed record SpaceHead(SpacePageModel Page);

/// <summary>Haritadaki klasör ya da dosya. Yalnızca bilgi verir, buradan bir şey silinmez.</summary>
/// <param name="path">Tam yolu.</param>
/// <param name="share">Klasördeki en büyük öğeye göre boyutu, 0 ile 1 arası.</param>
/// <param name="growth">Önceki haritadan beri büyümesi; bilinmiyorsa 0.</param>
/// <param name="open">Klasörün içine girer; dosyada null.</param>
public sealed class SpaceRow(SpaceEntry entry, string path, double share, long growth, Action? open, IComputer computer, Prompts prompts)
{
    public string Name { get; } = entry.Name;

    public string Size { get; } = Format.Size(entry.Bytes);

    public string Icon { get; } = entry is SpaceFolder ? Glyphs.Folder : Glyphs.File;

    public string? Note { get; } = computer.DescribePlace(path);

    public string? GrowthText { get; } =
        growth >= SpaceHistory.Noticeable ? $"Önceki haritaya göre {Format.Size(growth)} büyüdü." : null;

    public double Share { get; } = share;

    public bool IsFolder { get; } = open is not null;

    public ICommand? Open { get; } = open is null ? null : new Command(open);

    public ICommand ShowInFolder { get; } = PathCommands.Show(path, computer, prompts);

    public ICommand CopyLocation { get; } = PathCommands.Copy(path, computer, prompts);

    /// <summary>Ekran okuyucunun satır için okuduğu.</summary>
    public string Announcement => $"{Name}, {Size}";
}

/// <summary>Tek tek gösterilmeyenlerin toplamı: küçükler ve dosyalarda görünmeyen yer.</summary>
public sealed record SpaceRest(string Title, string Size, string Text);

/// <summary>Önceki haritadan beri büyüyen klasör; tıklanınca haritada açılır.</summary>
public sealed record GrowthRow(string Path, string Size, ICommand Open)
{
    /// <summary>Ekran okuyucunun okuduğu.</summary>
    public string Announcement => $"{Path}, {Size} büyüdü";
}
