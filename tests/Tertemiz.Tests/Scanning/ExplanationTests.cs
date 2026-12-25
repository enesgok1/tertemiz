using Tertemiz.Core.Files;
using Tertemiz.Core.Inventory;
using Tertemiz.Core.Model;
using Tertemiz.Core.Scanning.Cheats;
using Tertemiz.Core.Scanning.Junk;
using Tertemiz.Core.Scanning.Leftovers;
using Tertemiz.Core.Scanning.Personal;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Scanning;

/// <summary>Her öneri "nedir, neden önerildi, silersem ne olur" sorularını bilgisayardan anlamayan birine cevaplar.</summary>
public sealed class ExplanationTests : IDisposable
{
    /// <summary>Kullanıcının bilmesi beklenmeyen sözcükler. Başlıkta geçebilir, açıklamada geçemez.</summary>
    private static readonly string[] Jargon =
    [
        "önbelle", "gölgelendirici", "döküm", "günlük", "paket", "cache", "tanılama", "enjektör", "kayıt defteri", "arşiv", "bellek",
        "hizmet", "yapılandırma",
    ];

    private readonly Sandbox _pc = new();

    public void Dispose() => _pc.Dispose();

    private static void AssertClear(string name, params string[] answers)
    {
        foreach (string answer in answers)
        {
            Assert.True(answer.Length > 0 && char.IsUpper(answer[0]) && answer[^1] == '.', $"{name}: tam cümle değil: \"{answer}\"");
            Assert.All(Jargon, word => Assert.False(
                answer.Contains(word, StringComparison.CurrentCultureIgnoreCase), $"{name}: \"{word}\" anlaşılmaz: \"{answer}\""));
        }

        Assert.Equal(answers.Length, answers.Distinct().Count());
    }

    [Fact]
    public void Gereksiz_dosyaların_her_türü_anlaşılır_biçimde_açıklanır()
    {
        Sandbox.File(Path.Combine(_pc.Paths.RoamingAppData, "discord", "Local Storage", "a"), 1);
        Sandbox.File(Path.Combine(_pc.Paths.RoamingAppData, "discord", "Code Cache", "a"), 1);
        SystemInventory inventory = Scans.Context(_pc, new InventorySources { SteamLibraries = [_pc.Paths.SystemDrive] }).Inventory;
        List<JunkRule> rules =
        [
            .. WindowsJunk.Rules(_pc.Paths), .. BrowserJunk.Rules(_pc.Paths), .. AppJunk.Rules(_pc.Paths, inventory), .. DeveloperJunk.Rules(_pc.Paths),
        ];

        Assert.Contains(rules, rule => rule.Id == "steam-golgelendirici");
        Assert.Contains(rules, rule => rule.Id == "uygulama-gomulu-discord");
        Assert.All(rules, rule => AssertClear(rule.Id, rule.About, rule.Reason, rule.Effect));
    }

    [Fact]
    public void Başlıkların_açıklaması_anlaşılır() =>
        Assert.All(CategoryInfo.All, info => AssertClear(info.Title, info.Description));

    [Fact]
    public void Her_hile_türü_anlaşılır_biçimde_açıklanır()
    {
        Assert.All(Enum.GetValues<CheatKind>(), kind =>
            AssertClear(kind.ToString(), CheatCatalog.About(kind), CheatCatalog.Reason(kind), CheatCatalog.Effect(kind)));
        Assert.All(CheatCatalog.Tools.Select(CheatTrace.For), trace => AssertClear(trace.Title, trace.About, trace.Reason, trace.Effect));
    }

    [Fact]
    public void Kalıntının_içinde_ne_olduğu_yazar()
    {
        string folder = Path.Combine(_pc.Paths.RoamingAppData, "SilinmisOyun");
        Sandbox.File(Path.Combine(folder, "Saves", "bir.sav"), 1000, ageDays: 200);
        Sandbox.File(Path.Combine(folder, "ayar.ini"), 1000, ageDays: 200);

        Finding finding = Assert.Single(Scans.Run(new LeftoverScanner(), _pc));

        AssertClear(finding.Title, finding.About, finding.Reason, finding.Effect);
        Assert.Contains("2 dosya", finding.About, StringComparison.Ordinal);
        Assert.Contains("oyun kaydı, ayar dosyası", finding.About, StringComparison.Ordinal);
        Assert.Contains("Oyuna geri dönersen", finding.Effect, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("kurulum.exe", "program kurar")]
    [InlineData("resimler.zip", "sıkıştırılmış")]
    [InlineData("windows.iso", "Bir diskin")]
    public void Eski_indirmenin_ne_olduğu_yazar(string name, string expected)
    {
        Sandbox.File(Path.Combine(_pc.Paths.Downloads, name), 2 * 1024 * 1024, ageDays: 400);

        Finding finding = Assert.Single(Scans.Run(new OldDownloadsScanner(), _pc));

        AssertClear(name, finding.About, finding.Reason, finding.Effect);
        Assert.Contains(expected, finding.About, StringComparison.Ordinal);
    }
}
