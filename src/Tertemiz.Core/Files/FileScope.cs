using Tertemiz.Core.Inventory;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;

namespace Tertemiz.Core.Files;

/// <summary>
/// Büyük dosya ve kopya aramasının sınırları. Windows'un, kurulu programların ve oyunların içi gezilmez:
/// oradaki bir dosyayı tek başına silmek programı bozar.
/// </summary>
public sealed class FileScope
{
    /// <summary>Nerede olursa olsun içine girilmeyen klasörler: yazılım projelerinin ve oyun kitaplıklarının parçaları.</summary>
    private static readonly HashSet<string> SkippedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git", ".svn", "node_modules", ".venv", "venv", "site-packages", "__pycache__", "steamapps", "XboxGames", "WindowsApps",
    };

    /// <summary>Disk kökünde duran Windows ve oyun klasörleri.</summary>
    private static readonly string[] SkippedAtDriveRoot =
    [
        "$Recycle.Bin", "$SysReset", "$WinREAgent", "$Windows.~BT", "$Windows.~WS", "Config.Msi", "PerfLogs", "Recovery",
        "System Volume Information", "Windows.old", "Battle.net", "EA Games", "Epic Games", "GOG Games", "Riot Games", "Ubisoft",
    ];

    private readonly HashSet<string> _skipped = new(StringComparer.OrdinalIgnoreCase);
    private readonly KnownPaths _paths;
    private readonly PathGuard _guard;
    private readonly string _users;
    private readonly string _public;
    private readonly string _appData;

    public FileScope(KnownPaths paths, PathGuard guard, InventorySources sources)
    {
        ArgumentNullException.ThrowIfNull(paths);
        ArgumentNullException.ThrowIfNull(guard);
        ArgumentNullException.ThrowIfNull(sources);
        _paths = paths;
        _guard = guard;
        _users = Path.GetDirectoryName(paths.UserProfile)!;
        _public = Path.Combine(_users, "Public");
        _appData = Path.Combine(paths.UserProfile, "AppData");

        _skipped.UnionWith(
            [paths.Windows, paths.ProgramFiles, paths.ProgramFilesX86, paths.AppHome, paths.ElevatedAppHome]);
        _skipped.UnionWith(paths.FixedDrives.SelectMany(drive => SkippedAtDriveRoot.Select(name => Path.Combine(drive, name))));
        _skipped.UnionWith(sources.Games.Select(game => game.Folder));

        // Bazı programlar kurulum yeri olarak "D:\" ya da kullanıcı klasörünü yazar; o zaman bütün disk atlanırdı.
        _skipped.UnionWith(sources.Programs
            .Select(program => PathGuard.Normalize(program.InstallLocation))
            .OfType<string>()
            .Where(folder => guard.CanSweep(folder).Allowed));
    }

    /// <summary>Arama bu klasöre girsin mi?</summary>
    public bool CanEnter(string folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        return !SkippedNames.Contains(Path.GetFileName(folder)) && !_skipped.Contains(folder) && !IsOtherUser(folder);
    }

    /// <summary>Bir programın kendi verisini tuttuğu yer mi? (AppData, ProgramData, kullanıcı klasöründeki ".ad" klasörleri)</summary>
    public bool IsProgramData(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (PathGuard.IsSameOrInside(path, _appData) || PathGuard.IsSameOrInside(path, _paths.ProgramData))
        {
            return true;
        }

        string profile = _paths.UserProfile;
        return path.Length > profile.Length + 1 && PathGuard.IsSameOrInside(path, profile) && path[profile.Length + 1] == '.';
    }

    /// <summary>Dosya neden silmeye sunulmuyor? Sunuluyorsa null.</summary>
    public string? KeepReason(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (_paths.FixedDrives.Contains(Path.GetDirectoryName(path), StringComparer.OrdinalIgnoreCase))
        {
            switch (Path.GetFileName(path).ToUpperInvariant())
            {
                case "HIBERFIL.SYS":
                    return "Windows'un uyku dosyası. Hazırda bekletme kapatılırsa kendiliğinden silinir.";
                case "PAGEFILE.SYS" or "SWAPFILE.SYS":
                    return "Windows'un sanal belleği. Bilgisayarın çalışması için gerekli.";
            }
        }

        if (IsProgramData(path))
        {
            return "Bir programın verisi. Küçültmek için o programın kendi ayarına bak.";
        }

        return _guard.CanRemove(path, Path.GetPathRoot(path) ?? path).Reason;
    }

    /// <summary>Kullanıcının seçtiği klasörde arama yapılabilir mi?</summary>
    public bool CanSearch(string folder)
    {
        if (PathGuard.Normalize(folder) is not { } target || IsProgramData(target))
        {
            return false;
        }

        for (string? current = target; current is not null; current = Path.GetDirectoryName(current))
        {
            if (!CanEnter(current))
            {
                return false;
            }
        }

        return true;
    }

    private bool IsOtherUser(string folder) =>
        Path.GetDirectoryName(folder.AsSpan()).Equals(_users, StringComparison.OrdinalIgnoreCase)
        && !folder.Equals(_paths.UserProfile, StringComparison.OrdinalIgnoreCase)
        && !folder.Equals(_public, StringComparison.OrdinalIgnoreCase);
}
