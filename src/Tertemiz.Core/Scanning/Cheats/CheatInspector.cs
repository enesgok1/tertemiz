using System.IO.Compression;
using System.Text;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;
using Tertemiz.Core.Text;

namespace Tertemiz.Core.Scanning.Cheats;

/// <summary>Kanıtın gücü. Yalnızca "kesin" olanlar işaretli gelebilir.</summary>
internal enum Certainty
{
    Certain,
    Likely,
    Suspicious,
}

/// <summary>Bir dosyanın ya da klasörün neden hile izi sayıldığı.</summary>
/// <param name="Key">Aynı anahtarı taşıyan izler tek satırda toplanır.</param>
internal sealed record CheatTrace(string Key, string Title, string Reason, Certainty Certainty)
{
    public CheatTool? Tool { get; init; }

    public static CheatTrace For(CheatTool tool) => new(
        "hile:" + tool.Id,
        tool.Name,
        tool.IsAmbiguous
            ? "Adı bilinen bir hile aracıyla aynı. Başka bir programa ait olabilir; tanımıyorsan sil."
            : CheatCatalog.Reason(tool.Kind),
        tool.IsAmbiguous || tool.Kind == CheatKind.Site ? Certainty.Likely : Certainty.Certain)
    { Tool = tool };
}

/// <summary>
/// Tek bir dosyaya ya da klasöre bakıp hile izi olup olmadığına karar verir. Yalnızca adlara ve dosya başlıklarına bakar;
/// hiçbir programı çalıştırmaz, giriş bilgisi dosyalarını açmaz.
/// </summary>
internal static class CheatInspector
{
    /// <summary>Çalışan, oyuna yüklenen ya da böyle dosyaları taşıyan türler. Belge ve video hiçbir zaman hile sayılmaz.</summary>
    private static readonly HashSet<string> RiskyExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".dll", ".sys", ".msi", ".bat", ".cmd", ".ps1", ".vbs", ".ahk", ".lua", ".jar", ".asi",
        ".zip", ".rar", ".7z", ".iso", ".ct", ".cetrainer",
    };

    private static readonly HashSet<string> SignableExtensions = new(StringComparer.OrdinalIgnoreCase) { ".exe", ".dll", ".sys", ".msi" };

    /// <summary>Nişan yardımı programlarının hazır ayar adları.</summary>
    private static readonly HashSet<string> AimPresets = new(StringComparer.Ordinal)
    {
        "legit", "semilegit", "rage", "semirage", "hvh", "blatant", "smooth", "soft", "hard", "ultrasoft", "ultrahard", "verysoft", "veryhard",
        "sert", "coksert", "ultrasert", "orta", "yumusak", "cokyumusak", "ultrayumusak",
    };

    private static readonly string[] PresetFolders = ["config", "configs", "cfg", "cfgs", "presets", "profiles", "settings", "ayarlar"];

    private static readonly string[] CredentialNames =
        ["credentials", "credential", "hwid", "license", "licence", "licensekey", "login", "auth", "authkey", "key", "token", "session"];

    /// <summary>Metin uzantıları bilerek yok: "license.txt" her programda bulunan sözleşme metnidir.</summary>
    private static readonly string[] CredentialExtensions = [".dat", ".bin", ".key", ".enc", ".db"];

    private const string RepositoryFolder = ".git";

    private static readonly HashSet<string> LogWords = new(StringComparer.Ordinal)
        { "veh", "hook", "hooks", "hooked", "inject", "injected", "injection", "syscall", "syscalls", "manualmap", "detour", "shellcode" };

    public static CheatTrace? Inspect(WalkEntry entry) => entry.IsDirectory ? InspectFolder(entry) : InspectFile(entry);

    private static CheatTrace? InspectFolder(WalkEntry folder)
    {
        if (CheatCatalog.Find(folder.Name) is { } tool)
        {
            return IsConfirmed(tool, folder.Path) ? CheatTrace.For(tool) : null;
        }

        NameRating rating = CheatWords.Rate(folder.Name);
        return rating.Score >= NameRating.Suspicious && !IsRepository(folder.Path) && HoldsRiskyFile(folder.Path)
            ? ForWords(folder.Name, folder.Name, rating)
            : null;
    }

    /// <summary>Genel bir ad (ör. "Solara") tek başına yetmez: klasörde çalışan bir dosya ya da araca özgü alt klasör aranır.</summary>
    public static bool IsConfirmed(CheatTool tool, string folder) =>
        !tool.IsAmbiguous
        || (tool.RequiredChild is { } child ? Directory.Exists(Path.Combine(folder, child)) : HoldsRiskyFile(folder));

    private static CheatTrace? InspectFile(WalkEntry file)
    {
        string extension = Path.GetExtension(file.Name);
        if (!RiskyExtensions.Contains(extension))
        {
            return null;
        }

        string name = Path.GetFileNameWithoutExtension(file.Name);
        if (CheatCatalog.Find(name) is { RequiredChild: null } tool)
        {
            return tool.IsAmbiguous && IsSigned(file.Path, extension) ? null : CheatTrace.For(tool);
        }

        NameRating rating = CheatWords.Rate(name);
        if (rating.Score >= NameRating.Suspicious)
        {
            return IsSigned(file.Path, extension) ? null : ForWords(name, file.Name, rating);
        }

        return extension.ToUpperInvariant() switch
        {
            ".CETRAINER" => CheatTrace.For(CheatCatalog.CheatEngine),
            ".CT" when ReadStart(file)?.Contains("<CheatTable", StringComparison.OrdinalIgnoreCase) == true => CheatTrace.For(CheatCatalog.CheatEngine),
            ".ZIP" when FindInArchive(file.Path) is { } inner => new CheatTrace(
                "hile:arsiv:" + file.Path.ToUpperInvariant(), file.Name,
                $"Arşivin içinde hile dosyasına benzeyen bir dosya var: {inner}", Certainty.Likely),
            ".EXE" when DisguisedProgram.HasRandomName(name) && DisguisedProgram.IsPacked(file.Path) && !IsSigned(file.Path, extension) =>
                new CheatTrace(
                    "hile:gizli:" + file.Path.ToUpperInvariant(), file.Name,
                    "Adı rastgele, içi gizlenmiş ve imzasız bir program. Hile yükleyicileri ve zararlı yazılımlar böyle dağıtılır.",
                    Certainty.Suspicious),
            _ => null,
        };
    }

    private static CheatTrace ForWords(string name, string title, NameRating rating)
    {
        string words = string.Join(", ", rating.Words);
        return rating.Score >= NameRating.Likely
            ? new CheatTrace("hile:ad:" + TextFold.Compact(name), title, $"Adında hilelerde geçen sözcükler var: {words}.", Certainty.Likely)
            : new CheatTrace("hile:ad:" + TextFold.Compact(name), title,
                $"Adı hile programlarını andırıyor: {words}. Kesin değil; tanımadığın bir dosyaysa sil.", Certainty.Suspicious);
    }

    /// <summary>Adı bir şey anlatmayan klasörlerin içindeki ipuçları.</summary>
    public static CheatTrace? InspectContents(WalkEntry folder)
    {
        List<WalkEntry> children = [.. DirectoryWalker.List(folder.Path)];
        bool hasCredentials = children.Exists(IsCredentialFile);

        IEnumerable<IEnumerable<WalkEntry>> presetPlaces =
        [
            children,
            .. children.Where(child => child.IsDirectory && !child.IsLink && PresetFolders.Contains(TextFold.Compact(child.Name)))
                .Select(child => DirectoryWalker.List(child.Path)),
        ];
        foreach (IEnumerable<WalkEntry> place in presetPlaces)
        {
            const int Enough = 3;
            List<WalkEntry> presets = [.. place.Where(IsAimPreset)];
            if (presets.Count >= Enough && (hasCredentials || presets.Exists(IsUnreadableJson)))
            {
                string names = string.Join(", ", presets.Take(Enough).Select(preset => Path.GetFileNameWithoutExtension(preset.Name)));
                return new CheatTrace(
                    "hile:klasor:" + folder.Path.ToUpperInvariant(), folder.Name,
                    $"İçindeki gizlenmiş ayar dosyaları nişan yardımı ayarlarına benziyor: {names}…", Certainty.Likely);
            }
        }

        return hasCredentials && HasHexName(folder.Name)
            ? new CheatTrace(
                "hile:klasor:" + folder.Path.ToUpperInvariant(), $"Rastgele adlı klasör ({folder.Name[..8]}…)",
                "Adı rastgele harf ve rakamdan oluşuyor, içinde giriş bilgisi dosyası var. Hile yükleyicileri böyle klasör açar "
                + "ama başka bir programın da olabilir.",
                Certainty.Suspicious)
            : null;
    }

    /// <summary>Oyuna kod yerleştiren araçların disk köküne bıraktığı tanılama kaydı mı?</summary>
    public static bool IsInjectionLog(WalkEntry file) =>
        !file.IsDirectory
        && Path.GetExtension(file.Name).ToUpperInvariant() is ".TXT" or ".LOG"
        && NameTokens.Of(Path.GetFileNameWithoutExtension(file.Name)).Overlaps(LogWords);

    private static bool IsAimPreset(WalkEntry file) =>
        !file.IsDirectory && AimPresets.Contains(TextFold.Compact(Path.GetFileNameWithoutExtension(file.Name)));

    private static bool IsCredentialFile(WalkEntry file) =>
        !file.IsDirectory
        && CredentialExtensions.Contains(Path.GetExtension(file.Name), StringComparer.OrdinalIgnoreCase)
        && CredentialNames.Contains(TextFold.Compact(Path.GetFileNameWithoutExtension(file.Name)));

    /// <summary>24 ve daha uzun, yalnızca 0-9 ve a-f'den oluşan ad: "ab3974edfd9b1116485ba884340b96f5".</summary>
    private static bool HasHexName(string name) =>
        name.Length is >= 24 and <= 64 && name.All(char.IsAsciiHexDigit) && name.Any(char.IsAsciiDigit) && name.Any(char.IsAsciiLetter);

    /// <summary>Uzantısı .json ama içi metin değil: ayarlar şifrelenmiş.</summary>
    private static bool IsUnreadableJson(WalkEntry file) =>
        file.Name.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
        && ReadStart(file) is { Length: > 0 } start
        && !start.StartsWith('\uFEFF')
        && !"{[\"".Contains(start.TrimStart().FirstOrDefault('{'), StringComparison.Ordinal);

    private static string? ReadStart(WalkEntry file)
    {
        const int Length = 256;
        try
        {
            using FileStream stream = File.OpenRead(file.Path);
            byte[] start = new byte[Length];
            return Encoding.UTF8.GetString(start, 0, stream.ReadAtLeast(start, Length, throwOnEndOfStream: false));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Arşivi açmadan içindeki dosya adlarına bakar.</summary>
    private static string? FindInArchive(string path)
    {
        try
        {
            using ZipArchive archive = ZipFile.OpenRead(path);
            return archive.Entries.Select(entry => entry.Name).FirstOrDefault(IsCheatFileName);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or NotSupportedException)
        {
            return null;
        }
    }

    private static bool IsCheatFileName(string fileName)
    {
        if (!RiskyExtensions.Contains(Path.GetExtension(fileName)))
        {
            return false;
        }

        string name = Path.GetFileNameWithoutExtension(fileName);
        return CheatCatalog.Find(name) is { IsAmbiguous: false } tool
            ? !CheatCatalog.MayBeWanted(tool.Kind)
            : CheatWords.Rate(name).Score >= NameRating.Likely;
    }

    private static bool HoldsRiskyFile(string folder)
    {
        const int SearchLimit = 4000;
        return DirectoryWalker.Walk(folder).Take(SearchLimit)
            .Any(entry => !entry.IsDirectory && RiskyExtensions.Contains(Path.GetExtension(entry.Name)));
    }

    /// <summary>Git deposunun işareti olan ".git" klasörü mü?</summary>
    public static bool IsRepositoryMark(WalkEntry entry) => entry.IsDirectory && entry.Name == RepositoryFolder;

    /// <summary>Git deposu: indirilmiş bir araç değil, üzerinde çalışılan bir proje.</summary>
    private static bool IsRepository(string folder) => Directory.Exists(Path.Combine(folder, RepositoryFolder));

    private static bool IsSigned(string path, string extension) => SignableExtensions.Contains(extension) && FileSignature.Read(path).IsValid;
}
