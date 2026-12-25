using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;

namespace Tertemiz.Core.Scanning.Junk;

/// <summary>
/// Tarayıcı önbellekleri. Yalnızca adı burada açıkça yazılı önbellek klasörleri temizlenir;
/// geçmiş, çerez, şifre, yer imi, eklenti ve site verisi klasörlerine hiç bakılmaz.
/// </summary>
internal static class BrowserJunk
{
    /// <summary>Profil klasörünün içindeki yeniden oluşturulabilen klasörler.</summary>
    internal static readonly string[] ChromiumProfileCaches =
        ["Cache", "Code Cache", "GPUCache", "DawnCache", "DawnGraphiteCache", "DawnWebGPUCache", "Media Cache"];

    /// <summary>Bütün profillerin ortak kullandığı, yeniden oluşturulabilen klasörler.</summary>
    internal static readonly string[] ChromiumSharedCaches =
        ["ShaderCache", "GrShaderCache", "GraphiteDawnCache", "GPUPersistentCache", @"Crashpad\reports"];

    private sealed record Browser(string Id, string Name, string Process, string Folder);

    public static IEnumerable<JunkRule> Rules(KnownPaths paths)
    {
        string local = paths.LocalAppData;
        string roaming = paths.RoamingAppData;

        Browser[] chromium =
        [
            new("chrome", "Google Chrome", "chrome", Path.Combine(local, "Google", "Chrome", "User Data")),
            new("edge", "Microsoft Edge", "msedge", Path.Combine(local, "Microsoft", "Edge", "User Data")),
            new("brave", "Brave", "brave", Path.Combine(local, "BraveSoftware", "Brave-Browser", "User Data")),
            new("vivaldi", "Vivaldi", "vivaldi", Path.Combine(local, "Vivaldi", "User Data")),
            new("yandex", "Yandex", "browser", Path.Combine(local, "Yandex", "YandexBrowser", "User Data")),
            new("opera", "Opera", "opera", Path.Combine(local, "Opera Software", "Opera Stable")),
            new("opera-gx", "Opera GX", "opera", Path.Combine(local, "Opera Software", "Opera GX Stable")),
        ];

        foreach (Browser browser in chromium.Where(browser => Directory.Exists(browser.Folder)))
        {
            yield return Rule(browser, ChromiumSweeps(browser.Folder));
        }

        string profiles = Path.Combine(local, "Mozilla", "Firefox", "Profiles");
        if (Directory.Exists(profiles) && Directory.Exists(Path.Combine(roaming, "Mozilla", "Firefox")))
        {
            yield return Rule(
                new Browser("firefox", "Firefox", "firefox", profiles),
                from profile in DirectoryWalker.List(profiles)
                where profile.IsDirectory
                from name in (string[])["cache2", "startupCache", "thumbnails"]
                select new FolderSweep(Path.Combine(profile.Path, name)));
        }
    }

    /// <summary>Chromium düzenindeki bir klasörün (tarayıcı ya da gömülü tarayıcı) önbellekleri.</summary>
    internal static IEnumerable<FolderSweep> ChromiumSweeps(string userData)
    {
        IEnumerable<string> profiles = DirectoryWalker.List(userData)
            .Where(entry => entry.IsDirectory && IsProfile(entry.Name))
            .Select(entry => entry.Path)
            .Prepend(userData);

        return
        [
            .. from profile in profiles
               from name in ChromiumProfileCaches
               select new FolderSweep(Path.Combine(profile, name)),
            .. ChromiumSharedCaches.Select(name => new FolderSweep(Path.Combine(userData, name))),
        ];
    }

    private static bool IsProfile(string name) =>
        name is "Default" or "Guest Profile" or "System Profile" || name.StartsWith("Profile ", StringComparison.Ordinal);

    private static JunkRule Rule(Browser browser, IEnumerable<FolderSweep> sweeps) => new()
    {
        Id = "tarayici-" + browser.Id,
        Category = FindingCategory.BrowserCache,
        Title = browser.Name + " önbelleği",
        About = "Girdiğin sitelerin daha hızlı açılması için saklanan resim ve sayfa kopyaları.",
        Reason = "Bir daha girmeyeceğin sitelerinki de durur. Gerekenler internetten yeniden iner.",
        Effect = "Şifrelerin, geçmişin, yer imlerin ve açık oturumların yerinde kalır. Siteler ilk girişte biraz yavaş açılabilir.",
        Sweeps = [.. sweeps],
        BlockingProcesses = [browser.Process],
    };
}
