using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;

namespace Tertemiz.Core.Scanning.Junk;

/// <summary>Yazılım araçlarının indirme önbellekleri. Hepsi internetten yeniden iner; o yüzden hazır işaretli gelmez.</summary>
internal static class DeveloperJunk
{
    public static IEnumerable<JunkRule> Rules(KnownPaths paths)
    {
        string local = paths.LocalAppData;
        string home = paths.UserProfile;

        yield return Tool("npm", "npm", Path.Combine(local, "npm-cache", "_cacache"), Path.Combine(local, "npm-cache", "_npx"));
        yield return Tool("yarn", "Yarn", Path.Combine(local, "Yarn", "Cache"));
        yield return Tool("pnpm", "pnpm", Path.Combine(local, "pnpm-cache"));
        yield return Tool("pip", "pip", Path.Combine(local, "pip", "cache"));
        yield return Tool("uv", "uv", Path.Combine(local, "uv", "cache")) with
        {
            Warning = "Bir kısmını Python projelerin de kullanıyor olabilir. Projelere zarar gelmez ama boşalan yer biraz daha az olabilir.",
        };
        yield return Tool("nuget", "NuGet", Path.Combine(home, ".nuget", "packages"), Path.Combine(local, "NuGet", "v3-cache"));
        yield return Tool("gradle", "Gradle", Path.Combine(home, ".gradle", "caches"));
        yield return Tool("cargo", "Cargo", Path.Combine(home, ".cargo", "registry", "cache"), Path.Combine(home, ".cargo", "registry", "src"));
        yield return Tool("go", "Go", Path.Combine(local, "go-build"));
        yield return Tool("node-gyp", "node-gyp", Path.Combine(local, "node-gyp", "Cache"));
        yield return Tool("electron", "Electron", Path.Combine(local, "electron", "Cache"), Path.Combine(local, "electron-builder", "Cache"));
        yield return Tool("playwright", "Playwright tarayıcı", Path.Combine(local, "ms-playwright"));
        yield return Tool("unity", "Unity paket", Path.Combine(local, "Unity", "cache"));
        yield return Tool("unreal", "Unreal Engine", Path.Combine(local, "UnrealEngine", "Common", "DerivedDataCache"));
        yield return Tool("huggingface", "Hugging Face model", Path.Combine(home, ".cache", "huggingface", "hub")) with
        {
            Reason = "Yapay zekâ programlarının indirdiği modeller. Silinirse kullandığında internetten yeniden iner.",
            Warning = "Modeller büyüktür, yeniden inmesi uzun sürebilir.",
        };
    }

    private static JunkRule Tool(string id, string name, params string[] folders) => new()
    {
        Id = "gelistirici-" + id,
        Category = FindingCategory.DeveloperCache,
        Title = name + " önbelleği",
        Reason = "İndirilmiş paket kopyaları. Silinirse bir sonraki kurulumda internetten yeniden iner.",
        Sweeps = [.. folders.Select(folder => new FolderSweep(folder))],
        Risk = RiskLevel.Review,
        Recommended = false,
    };
}
