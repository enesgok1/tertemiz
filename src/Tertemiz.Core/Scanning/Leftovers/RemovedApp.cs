using Tertemiz.Core.Inventory;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Programs;
using Tertemiz.Core.Safety;
using Tertemiz.Core.Scanning.Broken;
using Tertemiz.Core.Text;

namespace Tertemiz.Core.Scanning.Leftovers;

/// <summary>Az önce kaldırılan program: geride kalan klasör ve kayıtların ona ait olup olmadığını söyler.</summary>
public sealed class RemovedApp
{
    /// <summary>Yayıncı adının sonundaki şirket türü; klasör adında bulunmaz.</summary>
    private static readonly HashSet<string> CompanyWords = new(StringComparer.Ordinal)
    {
        "ab", "ag", "as", "bv", "co", "company", "corp", "corporation", "gmbh", "inc", "incorporated", "kg", "limited", "llc", "ltd",
        "oy", "sa", "sarl", "sas", "spa", "srl", "sti",
    };

    private readonly InstalledApp _app;
    private readonly string _name;
    private readonly HashSet<string> _exactNames;

    public RemovedApp(InstalledApp app)
    {
        ArgumentNullException.ThrowIfNull(app);
        _app = app;
        _name = WithoutVersion(app.Name);
        _exactNames =
        [
            .. new[] { app.Name, _name, Path.GetFileName(app.Folder) ?? "", PublisherName(app.Publisher) }
                .Concat(app.ProgramNames)
                .Where(name => !NameMatcher.IsGeneric(name))
                .Select(TextFold.Compact),
        ];
        _exactNames.Remove("");
    }

    /// <summary>Programın kurulu olduğu klasör; bilinmiyorsa null.</summary>
    internal string? Folder => _app.Folder;

    /// <summary>
    /// Program kaldırıldıktan sonra geride kalanları arar. Yalnızca bu programa ait olanlar döner ve hiçbiri işaretli
    /// gelmez: içlerinde oyun kaydı ya da ayar olabilir.
    /// </summary>
    public static async Task<IReadOnlyList<Finding>> FindLeftoversAsync(
        KnownPaths paths, PathGuard guard, InstalledApp app, IReadOnlySet<string> ignoredKeys, CancellationToken cancellation = default)
    {
        var removed = new RemovedApp(app);
        var options = new ScanOptions { LeftoverAgeDays = 0, IgnoredKeys = ignoredKeys, Removed = removed };
        ScanResult result = await new ScanEngine(paths, guard, [new LeftoverScanner(), new BrokenEntriesScanner()])
            .RunAsync(options, cancellation: cancellation)
            .ConfigureAwait(false);
        return removed.Select(result.Findings);
    }

    internal IReadOnlyList<Finding> Select(IEnumerable<Finding> findings) =>
    [
        .. from finding in findings
           where finding.Category == FindingCategory.Leftovers || Mentions(finding)
           select finding with { Recommended = false },
    ];

    /// <summary>
    /// Klasör bu programın mı? Oyunların bir kısmı ayarını yapımcının klasörüne yazar (LocalLow\Yapımcı\Oyun): içinde
    /// yalnızca bu oyun varsa klasör onundur.
    /// </summary>
    internal bool Owns(WalkEntry folder, KnownPaths paths)
    {
        if (folder.Path.Equals(_app.Folder, StringComparison.OrdinalIgnoreCase) || OwnsName(folder.Name))
        {
            return true;
        }

        if (!Path.GetDirectoryName(folder.Path.AsSpan()).Equals(paths.LocalAppDataLow, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        List<WalkEntry> games = [.. DirectoryWalker.List(folder.Path).Where(child => child.IsDirectory)];
        return games.Count > 0 && games.TrueForAll(game => OwnsName(game.Name));
    }

    /// <summary>Benzerlik yetmez: başka bir programın klasörü "geride kalan" diye gösterilmemeli.</summary>
    internal bool OwnsName(string folderName)
    {
        const int MeaningfulLength = 5;
        if (NameMatcher.IsGeneric(folderName))
        {
            return false;
        }

        string compact = TextFold.Compact(folderName);
        string name = TextFold.Compact(_name);
        return _exactNames.Contains(compact)
            || (name.Length >= MeaningfulLength && compact.StartsWith(name, StringComparison.Ordinal))
            || (compact.Length >= MeaningfulLength && name.StartsWith(compact, StringComparison.Ordinal))
            || AppNames.Overlap(folderName, _name);
    }

    /// <summary>Bozuk kısayol, açılış kaydı, görev ya da hizmet bu programın klasörünü mü gösteriyor?</summary>
    private bool Mentions(Finding finding) =>
        TextFold.Compact(finding.Title) is var title && (title == TextFold.Compact(_app.Name) || title == TextFold.Compact(_name))
        || (_app.Folder is { } folder
            && ((finding.Location?.Contains(folder + "\\", StringComparison.OrdinalIgnoreCase) ?? false)
                || finding.Reason.Contains(folder + "\\", StringComparison.OrdinalIgnoreCase)));

    /// <summary>"7-Zip 23.01 (x64)" → "7-Zip".</summary>
    private static string WithoutVersion(string name) => string.Join(' ', name
        .Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .TakeWhile((word, index) => index == 0 || word is not ([>= '0' and <= '9' or '(' or '-', ..] or ['v' or 'V', >= '0' and <= '9', ..])));

    /// <summary>"Riot Games, Inc" → "riotgames".</summary>
    private static string PublisherName(string? publisher)
    {
        List<string> words = TextFold.Words(publisher ?? "");
        while (words.Count > 1 && CompanyWords.Contains(words[^1]))
        {
            words.RemoveAt(words.Count - 1);
        }

        return string.Concat(words);
    }
}
