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

        yield return Tool("npm", "npm",
            "JavaScript ile program yazanların kullandığı npm aracının indirdiği hazır kod parçaları.",
            Path.Combine(local, "npm-cache", "_cacache"), Path.Combine(local, "npm-cache", "_npx"));
        yield return Tool("yarn", "Yarn",
            "JavaScript ile program yazanların kullandığı Yarn aracının indirdiği hazır kod parçaları.",
            Path.Combine(local, "Yarn", "Cache"));
        yield return Tool("pnpm", "pnpm",
            "JavaScript ile program yazanların kullandığı pnpm aracının indirdiği hazır kod parçaları.",
            Path.Combine(local, "pnpm-cache"));
        yield return Tool("pip", "pip",
            "Python ile program yazanların kullandığı pip aracının indirdiği hazır kod parçaları.",
            Path.Combine(local, "pip", "cache"));
        yield return Tool("uv", "uv",
            "Python ile program yazanların kullandığı uv aracının indirdiği hazır kod parçaları.",
            Path.Combine(local, "uv", "cache")) with
        {
            Warning = "Bir kısmını Python projelerin de kullanıyor olabilir. Projelere zarar gelmez ama boşalan yer biraz daha az olabilir.",
        };
        yield return Tool("nuget", "NuGet",
            "C# ile program yazanların kullandığı NuGet aracının indirdiği hazır kod parçaları.",
            Path.Combine(home, ".nuget", "packages"), Path.Combine(local, "NuGet", "v3-cache"));
        yield return Tool("gradle", "Gradle",
            "Android ve Java programlarını derleyen Gradle aracının indirdiği ve hazırladığı dosyalar.",
            Path.Combine(home, ".gradle", "caches"));
        yield return Tool("cargo", "Cargo",
            "Rust ile program yazanların kullandığı Cargo aracının indirdiği hazır kod parçaları.",
            Path.Combine(home, ".cargo", "registry", "cache"), Path.Combine(home, ".cargo", "registry", "src"));
        yield return Tool("go", "Go",
            "Go ile yazılan programlar derlenirken hazırlanan ara dosyalar.",
            Path.Combine(local, "go-build"));
        yield return Tool("node-gyp", "node-gyp",
            "Bazı JavaScript araçlarını kurmak için indirilen yardımcı dosyalar.",
            Path.Combine(local, "node-gyp", "Cache"));
        yield return Tool("electron", "Electron",
            "Masaüstü programı yazmaya yarayan Electron aracının indirdiği dosyalar.",
            Path.Combine(local, "electron", "Cache"), Path.Combine(local, "electron-builder", "Cache"));
        yield return Tool("playwright", "Playwright tarayıcı",
            "Siteleri kendiliğinden deneyen Playwright aracının indirdiği tarayıcılar. Senin kullandığın tarayıcı değil.",
            Path.Combine(local, "ms-playwright"));
        yield return Tool("unity", "Unity paket",
            "Oyun yapma programı Unity'nin indirdiği ek parçalar.",
            Path.Combine(local, "Unity", "cache"));
        yield return Tool("unreal", "Unreal Engine",
            "Oyun yapma programı Unreal Engine'in projeler hızlı açılsın diye hazırladığı dosyalar.",
            Path.Combine(local, "UnrealEngine", "Common", "DerivedDataCache"));
        yield return Tool("huggingface", "Hugging Face model",
            "Yapay zekâ programlarının çalışmak için indirdiği büyük dosyalar.",
            Path.Combine(home, ".cache", "huggingface", "hub")) with
        {
            Reason = "Denediğin ama artık kullanmadığın yapay zekâ programlarınınki de burada durur.",
            Effect = "Programların yerinde kalır. Yapay zekâ programını yeniden kullanırsan dosyaları internetten iner.",
            Warning = "Dosyalar büyüktür, yeniden inmesi uzun sürebilir.",
        };
    }

    private static JunkRule Tool(string id, string name, string about, params string[] folders) => new()
    {
        Id = "gelistirici-" + id,
        Category = FindingCategory.DeveloperCache,
        Title = name + " önbelleği",
        About = about,
        Reason = "Bitmiş ya da bırakılmış projelerinki de birikir. Program yazmıyorsan işine yaramaz.",
        Effect = "Yazdığın kodlar yerinde kalır. Gerekenler yeniden iner ya da hazırlanır, bu biraz sürebilir.",
        Sweeps = [.. folders.Select(folder => new FolderSweep(folder))],
        Risk = RiskLevel.Review,
        Recommended = false,
    };
}
