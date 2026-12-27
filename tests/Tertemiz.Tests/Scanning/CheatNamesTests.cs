using Tertemiz.Core.Scanning.Cheats;

namespace Tertemiz.Tests.Scanning;

public sealed class CheatNamesTests
{
    private static bool LooksLikeCheat(string name) =>
        CheatCatalog.Find(name) is not null || CheatWords.Rate(name).Score >= NameRating.Suspicious;

    [Theory]
    [InlineData("Cheat Engine 7.5", "Cheat Engine")]
    [InlineData("cheatengine-x86_64-SSE4-AVX2", "Cheat Engine")]
    [InlineData("CheatEngine75", "Cheat Engine")]
    [InlineData("kdmapper-master", "kdmapper")]
    [InlineData("kdmapper_Release", "kdmapper")]
    [InlineData("Extreme Injector v3", "Extreme Injector")]
    [InlineData("GH Injector - x64", "GH Injector")]
    [InlineData("WeMod-Setup-8.13", "WeMod")]
    [InlineData("Kiddion's Modest Menu v1.0", "Kiddion's Modest Menu")]
    [InlineData("JJSploit_7.2.1_x64", "JJSploit")]
    [InlineData("knight online koxp 2024", "KOXP")]
    [InlineData("Wurst-Client-v7.35-MC1.20", "Wurst")]
    [InlineData("OPAutoClicker", "OP Auto Clicker")]
    [InlineData("AutoClicker-3.0", "Otomatik tıklayıcı")]
    [InlineData("[unknowncheats.me]_esp_base", "UnknownCheats")]
    [InlineData("Solara", "Solara")]
    [InlineData("Rob-Run-Menu-main", "Rob Run Menu")]
    [InlineData("RobRunMenu_v2", "Rob Run Menu")]
    public void Bilinen_araç_adının_değişik_yazımlarından_tanınır(string name, string tool)
    {
        Assert.Equal(tool, CheatCatalog.Find(name)?.Name);
    }

    [Theory]
    [InlineData("cs2-external-esp")]
    [InlineData("valorant hile")]
    [InlineData("PUBG HİLE 2026")]
    [InlineData("csgoaimbot")]
    [InlineData("AimbotV2")]
    [InlineData("Wall Hack")]
    [InlineData("no-recoil-script")]
    [InlineData("fivem_executor")]
    [InlineData("Free Injector")]
    [InlineData("HWID Spoofer")]
    [InlineData("EAC Bypass 2026")]
    [InlineData("rust_cheat_v3")]
    [InlineData("GTA V Mod Menu")]
    [InlineData("Valorant Triggerbot Colorbot")]
    [InlineData("zula hileleri")]
    [InlineData("SoftAim")]
    [InlineData("dll-injector")]
    [InlineData("rob-run-esp")]
    [InlineData("RobRun External")]
    [InlineData("ROB RUN Trainer v1.2")]
    [InlineData("robrunaim")]
    [InlineData("robrun_loader")]
    public void Listede_olmayan_hile_adındaki_sözcüklerden_tanınır(string name)
    {
        Assert.True(CheatWords.Rate(name).Score >= NameRating.Suspicious, name);
    }

    [Theory]
    [InlineData("Rob-Run-Cheat")]
    [InlineData("robrun-cheat")]
    [InlineData("robruncheat")]
    [InlineData("Rob-Run-Hack-Menu")]
    [InlineData("Rob-Run-Cheats-2026-Mod-Menu")]
    [InlineData("rob run hile")]
    public void Rob_Run_hilesi_oyunun_adıyla_birlikte_muhtemel_sayılır(string name)
    {
        NameRating rating = CheatWords.Rate(name);

        Assert.True(rating.Score >= NameRating.Likely, name);
        Assert.Contains("robrun", rating.Words);
    }

    [Theory]
    // Oyun koruma yazılımları ve resmi araçlar
    [InlineData("EasyAntiCheat")]
    [InlineData("EasyAntiCheat_EOS_Setup")]
    [InlineData("fix_eac")]
    [InlineData("BattlEye")]
    [InlineData("FACEIT AC")]
    [InlineData("Riot Vanguard")]
    [InlineData("Anti-Cheat Expert")]
    [InlineData("SteelSeries GameSense")]
    [InlineData("REDEngine")]
    // İnternet ve performans araçları
    [InlineData("SplitWire-Turkey")]
    [InlineData("ByeDPI")]
    [InlineData("ciadpi")]
    [InlineData("ProxiFyre")]
    [InlineData("dnscrypt-proxy")]
    [InlineData("WireSock VPN Client")]
    [InlineData("NoPing Tunnel")]
    [InlineData("Process Lasso")]
    [InlineData("ISLC v1.0.4.5")]
    [InlineData("rbxfpsunlocker-x64")]
    [InlineData("FPS Unlocker")]
    // Donanım sürücüleri ve sistem dosyaları
    [InlineData("mavinject")]
    [InlineData("gdrv")]
    [InlineData("RTCore64")]
    [InlineData("WinRing0x64")]
    [InlineData("Interception")]
    [InlineData("reWASD")]
    [InlineData("ATK HUB")]
    // Oyunlar
    [InlineData("Hacknet")]
    [InlineData("nethack-3.7.0-win-x64")]
    [InlineData("hackGU")]
    [InlineData("RAGE Multiplayer")]
    [InlineData("RAGEMP")]
    [InlineData("Rob Run")]
    [InlineData("ROB RUN_Data")]
    [InlineData("RobRun Setup")]
    [InlineData("Rob Run Cheat Detector")]
    [InlineData("Capcom")]
    [InlineData("Watch Dogs")]
    [InlineData("Achilles")]
    // Belgeler, yazı tipleri, dersler
    [InlineData("Hack")]
    [InlineData("Hack-v3.003-ttf")]
    [InlineData("HackGen_NF_v2.9.0")]
    [InlineData("git-cheat-sheet")]
    [InlineData("CheatSheet")]
    [InlineData("HackerRank")]
    [InlineData("hackathon-2026")]
    [InlineData("Excel hileleri")]
    [InlineData("while")]
    // Hileye karşı ve temizlik araçları
    [InlineData("Hile Kontrol")]
    [InlineData("hile kalıntısı temizleyici")]
    [InlineData("AntiHack")]
    [InlineData("Cheat Detector")]
    // Modlar ve sunucu dosyaları
    [InlineData("modmenu-7.0.1")]
    [InlineData("ModMenu for Minecraft")]
    [InlineData("sodium-fabric-0.5.3")]
    [InlineData("fivem server scripts")]
    [InlineData("CS2 Workshop Tools")]
    [InlineData("Valorant Tracker")]
    [InlineData("Fortnite Aim Trainer")]
    [InlineData("HWID_Activation")]
    public void Masum_ad_hile_sayılmaz(string name)
    {
        Assert.False(LooksLikeCheat(name), $"{name}: {CheatCatalog.Find(name)?.Name} / {string.Join(", ", CheatWords.Rate(name).Words)}");
    }

    [Fact]
    public void Bilinen_adlar_kısa_ve_tekrarsız_yazılmış()
    {
        string[] aliases = [.. CheatCatalog.Tools.SelectMany(tool => tool.Aliases)];

        Assert.Equal(aliases.Length, aliases.Distinct().Count());
        Assert.All(aliases, alias => Assert.True(alias.All(letter => char.IsAsciiDigit(letter) || char.IsAsciiLetterLower(letter)), alias));
        Assert.All(CheatCatalog.Tools, tool => Assert.False(string.IsNullOrWhiteSpace(CheatCatalog.Reason(tool.Kind))));
    }

    [Theory]
    [InlineData("XkJd92mNqP", true)]
    [InlineData("a8f3k1x9dd", true)]
    [InlineData("setup64", false)]
    [InlineData("RobloxPlayer", false)]
    [InlineData("discord", false)]
    [InlineData("vcredist2015", false)]
    [InlineData("7z2301x64", false)]
    public void Rastgele_ad_sözcükten_ayırt_edilir(string name, bool random)
    {
        Assert.Equal(random, DisguisedProgram.HasRandomName(name));
    }
}
