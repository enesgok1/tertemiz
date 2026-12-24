using System.Windows.Input;
using Tertemiz.App.Controls;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Files;
using Tertemiz.Core.Model;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

/// <summary>Kullanıcının kendi dosyasını gösteren satır. Hiçbir zaman işaretli gelmez.</summary>
public abstract class FileRow : SelectableRow
{
    private const int FolderLength = 90;

    private readonly FileStamp _stamp;
    private readonly DateTime _lastActivity;

    protected FileRow(
        FileStamp stamp, DateTime lastActivity, bool isSelectable, IComputer computer, Prompts prompts, Action onSelectionChanged)
        : base(isSelectable, isSelected: false, onSelectionChanged)
    {
        _stamp = stamp;
        _lastActivity = lastActivity;
        ShowInFolder = PathCommands.Show(stamp.Path, computer, prompts);
        CopyLocation = PathCommands.Copy(stamp.Path, computer, prompts);
    }

    public string Path => _stamp.Path;

    public long Bytes => _stamp.Length;

    public string Name => System.IO.Path.GetFileName(Path);

    public string Folder => Format.ShortenPath(System.IO.Path.GetDirectoryName(Path) ?? Path, FolderLength);

    public ICommand ShowInFolder { get; }

    public ICommand CopyLocation { get; }

    /// <summary>"Son hareket: 6 ay önce" gibi.</summary>
    protected string ActivityText => $"Son hareket: {Format.Ago(_lastActivity, DateTime.Now)}";

    internal static string IconOf(FileKind kind) => kind switch
    {
        FileKind.Video => Glyphs.Video,
        FileKind.Audio => Glyphs.Audio,
        FileKind.Picture => Glyphs.Picture,
        FileKind.Archive => Glyphs.Archive,
        FileKind.Installer => Glyphs.Apps,
        FileKind.DiskImage => Glyphs.Disc,
        FileKind.VirtualDisk => Glyphs.Disk,
        FileKind.AiModel => Glyphs.AiModel,
        FileKind.Backup => Glyphs.Backup,
        _ => Glyphs.File,
    };
}
