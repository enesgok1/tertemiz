using System.Globalization;
using System.Security;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;

namespace Tertemiz.Core.Inventory;

/// <summary>Steam ya da Epic üzerinden kurulu bir oyun.</summary>
/// <param name="AppId">Steam uygulama numarası; Epic oyunlarında null.</param>
public sealed record InstalledGame(string Name, string Folder, string? AppId)
{
    /// <summary>Oyunun kurulu olduğunu söyleyen kayıt dosyası; oyun kaldırılınca silinir.</summary>
    public string? Manifest { get; init; }

    /// <summary>En son oynandığı zaman; bilinmiyorsa null.</summary>
    public DateTime? LastPlayed { get; init; }
}

/// <summary>Steam'in bildiği kitaplık klasörleri.</summary>
/// <param name="AnyMissing">Listede olup şu an ulaşılamayan bir klasör var (ör. disk takılı değil).</param>
public sealed record SteamLibraryList(IReadOnlyList<string> Folders, bool AnyMissing);

/// <summary>Oyun kitaplıklarını kendi kayıt dosyalarından okur.</summary>
public static partial class GameLibraries
{
    /// <summary>Steam'in kurulu olduğu klasör; kurulu değilse null.</summary>
    public static string? FindSteam()
    {
        try
        {
            using RegistryKey? user = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            if (user?.GetValue("SteamPath") is string path && Directory.Exists(path))
            {
                return Path.GetFullPath(path);
            }
        }
        catch (Exception error) when (error is SecurityException or UnauthorizedAccessException or IOException)
        {
            // Kayıt okunamadıysa Steam kurulu değilmiş gibi davranılır.
        }

        return null;
    }

    /// <summary>Steam'in oyun kurduğu bütün kitaplık klasörleri (ana klasör dahil).</summary>
    public static SteamLibraryList SteamLibraries(string steamFolder)
    {
        var libraries = new List<string> { steamFolder };
        bool anyMissing = false;
        if (ReadText(Path.Combine(steamFolder, "steamapps", "libraryfolders.vdf")) is { } text)
        {
            foreach (Match match in LibraryPath().Matches(text))
            {
                string path = match.Groups[1].Value.Replace(@"\\", @"\", StringComparison.Ordinal);
                if (!Directory.Exists(path))
                {
                    anyMissing = true;
                }
                else if (!libraries.Exists(known => known.Equals(path, StringComparison.OrdinalIgnoreCase)))
                {
                    libraries.Add(path);
                }
            }
        }

        return new SteamLibraryList(libraries, anyMissing);
    }

    public static IReadOnlyList<InstalledGame> SteamGames(IEnumerable<string> libraries)
    {
        var games = new List<InstalledGame>();
        foreach (string apps in libraries.Select(library => Path.Combine(library, "steamapps")))
        {
            foreach (WalkEntry entry in DirectoryWalker.List(apps))
            {
                if (!entry.Name.StartsWith("appmanifest_", StringComparison.OrdinalIgnoreCase)
                    || !entry.Name.EndsWith(".acf", StringComparison.OrdinalIgnoreCase)
                    || ReadText(entry.Path) is not { } text)
                {
                    continue;
                }

                string? id = Value(text, "appid");
                string? name = Value(text, "name");
                string? folder = Value(text, "installdir");
                if (id is not null && name is not null && folder is not null)
                {
                    games.Add(new InstalledGame(name, Path.Combine(apps, "common", folder), id)
                    {
                        Manifest = entry.Path,
                        LastPlayed = ReadTime(Value(text, "LastPlayed")),
                    });
                }
            }
        }

        return games;
    }

    public static IReadOnlyList<InstalledGame> EpicGames(string programData)
    {
        var games = new List<InstalledGame>();
        string manifests = Path.Combine(programData, "Epic", "EpicGamesLauncher", "Data", "Manifests");
        foreach (WalkEntry entry in DirectoryWalker.List(manifests))
        {
            if (!entry.Name.EndsWith(".item", StringComparison.OrdinalIgnoreCase) || ReadText(entry.Path) is not { } text)
            {
                continue;
            }

            try
            {
                using JsonDocument json = JsonDocument.Parse(text);
                if (json.RootElement.TryGetProperty("DisplayName", out JsonElement name)
                    && json.RootElement.TryGetProperty("InstallLocation", out JsonElement folder)
                    && name.GetString() is { Length: > 0 } title
                    && folder.GetString() is { Length: > 3 } path)
                {
                    games.Add(new InstalledGame(title, path.Replace('/', '\\'), null) { Manifest = entry.Path });
                }
            }
            catch (JsonException)
            {
                // Bozuk kayıt dosyası atlanır.
            }
        }

        return games;
    }

    /// <summary>
    /// Unity oyununun şirket ve ürün adı ("Oyun_Data\app.info"). Oyun ayarlarını AppData\LocalLow\Şirket\Ürün'e yazar.
    /// </summary>
    public static IReadOnlyList<string> UnityNames(string dataFolder) =>
        ReadText(Path.Combine(dataFolder, "app.info"))?.Split('\n', StringSplitOptions.TrimEntries).Take(2).ToList() ?? [];

    private static string? Value(string text, string key)
    {
        Match match = Regex.Match(text, "\"" + key + "\"\\s+\"([^\"]*)\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return match.Success && match.Groups[1].Length > 0 ? match.Groups[1].Value : null;
    }

    /// <summary>1970'ten beri geçen saniye. Steam hiç açılmamış oyuna 0 yazar.</summary>
    private static DateTime? ReadTime(string? seconds) =>
        uint.TryParse(seconds, NumberStyles.None, CultureInfo.InvariantCulture, out uint value) && value > 0
            ? DateTimeOffset.FromUnixTimeSeconds(value).LocalDateTime
            : null;

    private static string? ReadText(string path)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    [GeneratedRegex("\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LibraryPath();
}
