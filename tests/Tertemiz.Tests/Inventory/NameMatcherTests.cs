using Tertemiz.Core.Inventory;

namespace Tertemiz.Tests.Inventory;

public sealed class NameMatcherTests
{
    private static NameMatcher With(params string[] names)
    {
        var matcher = new NameMatcher();
        foreach (string name in names)
        {
            matcher.Add(name);
        }

        return matcher;
    }

    [Theory]
    [InlineData("discord")]
    [InlineData("Discord")]
    [InlineData("DiscordCanary")]
    [InlineData("discord-updater")]
    public void Kurulu_ada_benzeyen_klasör_eşleşir(string folder) => Assert.True(With("Discord").Matches(folder));

    [Fact]
    public void Çok_sözcüklü_adın_tek_ayırt_edici_sözcüğü_yeter() =>
        Assert.True(With("Hogwarts Legacy").Matches("Hogwarts_Kayitlari"));

    [Theory]
    [InlineData("Launcher Data")]
    [InlineData("Online Studio")]
    public void Genel_sözcükler_eşleşme_sayılmaz(string folder) =>
        Assert.False(With("Epic Games Launcher", "Visual Studio Tools").Matches(folder));

    [Fact]
    public void Adı_okunamayan_klasöre_dokunulmaz() => Assert.True(With("Steam").Matches("微信"));

    [Theory]
    [InlineData("Steam", true)]
    [InlineData("STEAM", true)]
    [InlineData("Saved_Steam", false)]
    [InlineData("18", false)]
    public void Birebir_eşleşme_benzerliği_kabul_etmez(string folder, bool expected) =>
        Assert.Equal(expected, With("Steam", "18").MatchesExactly(folder));
}
