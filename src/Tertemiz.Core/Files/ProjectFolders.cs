using Tertemiz.Core.Platform;

namespace Tertemiz.Core.Files;

/// <summary>
/// Dosyaları birbirine bağlı klasörleri tanır: yazılım projeleri ve kurulum gerektirmeyen program ya da oyunlar.
/// Böyle bir klasörde aynı içerik iki ayrı adla bilerek durabilir; biri silinirse bütünü bozulur.
/// </summary>
internal sealed class ProjectFolders(KnownPaths paths)
{
    private static readonly HashSet<string> Marks = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git", "package.json", "composer.json", "pyproject.toml", "requirements.txt", "Cargo.toml", "go.mod", "pom.xml",
        "build.gradle", "CMakeLists.txt", "Makefile", "project.godot", "ProjectSettings",
    };

    private static readonly HashSet<string> ProjectFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        ".sln", ".slnx", ".csproj", ".vcxproj", ".uproject", ".aep", ".prproj", ".drp",
    };

    /// <summary>Yanında bir .exe varsa klasörün program olduğunu gösteren dosyalar.</summary>
    private static readonly HashSet<string> ProgramParts = new(StringComparer.OrdinalIgnoreCase) { ".dll", ".pak", ".pck" };

    private readonly Dictionary<string, bool> _known = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>İndirilenler gibi karışık klasörlerde duran bir .exe ile .dll, oradaki her şeyi "program" yapmaz.</summary>
    private readonly HashSet<string> _mixed = new(
        [paths.UserProfile, paths.Desktop, paths.Documents, paths.Downloads, paths.Pictures, paths.Videos, paths.Music, .. paths.FixedDrives],
        StringComparer.OrdinalIgnoreCase);

    /// <summary>Dosyanın üst klasörlerinden biri proje ya da program klasörü mü?</summary>
    public bool Contain(string path)
    {
        if (Path.GetDirectoryName(path) is not { } folder)
        {
            return false;
        }

        if (!_known.TryGetValue(folder, out bool inProject))
        {
            inProject = (!_mixed.Contains(folder) && IsProject(folder)) || Contain(folder);
            _known[folder] = inProject;
        }

        return inProject;
    }

    private static bool IsProject(string folder)
    {
        bool hasProgram = false;
        bool hasPart = false;
        try
        {
            foreach (string entry in Directory.EnumerateFileSystemEntries(folder))
            {
                string extension = Path.GetExtension(entry);
                if (Marks.Contains(Path.GetFileName(entry)) || ProjectFiles.Contains(extension))
                {
                    return true;
                }

                hasProgram |= extension.Equals(".exe", StringComparison.OrdinalIgnoreCase);
                hasPart |= ProgramParts.Contains(extension);
                if (hasProgram && hasPart)
                {
                    return true;
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Okunamayan klasör için en güvenlisi: içindekiler kendiliğinden seçilmesin.
            return true;
        }

        return false;
    }
}
