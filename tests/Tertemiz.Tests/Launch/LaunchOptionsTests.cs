using Tertemiz.App.Services;

namespace Tertemiz.Tests.Launch;

public sealed class LaunchOptionsTests
{
    [Theory]
    [InlineData("", false, null, null)]
    [InlineData("--hatirlat", true, null, null)]
    [InlineData("--sayfa Startup", false, null, PageKind.Startup)]
    [InlineData("--bekle 1234 --sayfa Scan", false, 1234, PageKind.Scan)]
    [InlineData("--bekle", false, null, null)]
    [InlineData("--bekle -5 --sayfa Yok", false, null, null)]
    [InlineData("--sayfa 99", false, null, null)]
    [InlineData("--tanınmayan", false, null, null)]
    public void Secenekler_okunur_bozuk_olan_yok_sayilir(string line, bool remind, int? process, PageKind? page) =>
        Assert.Equal(new LaunchOptions(remind, process, page), LaunchOptions.Parse(line.Split(' ')));

    [Fact]
    public void Yeniden_acilis_secenekleri_geri_okunur() =>
        Assert.Equal(new LaunchOptions(false, 4321, PageKind.Protection), LaunchOptions.Parse(LaunchOptions.ForRestart(PageKind.Protection, 4321)));
}
