using Tertemiz.Core.Space;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Space;

public sealed class SpaceNotesTests : IDisposable
{
    private readonly Sandbox _sandbox = new();

    public void Dispose() => _sandbox.Dispose();

    private string? Describe(string path) => new SpaceNotes(_sandbox.Paths).Describe(Path.Combine(_sandbox.Root, path));

    [Theory]
    [InlineData("pagefile.sys", "Bellek dolunca")]
    [InlineData("System Volume Information", "Geri yükleme noktaları")]
    [InlineData("windows.old", "Önceki Windows")]
    [InlineData("Windows", "Windows'un kendisi")]
    [InlineData(@"Windows\WinSxS", "bileşenlerinin deposu")]
    [InlineData(@"Users\deneme\Downloads", "İndirdiğin dosyalar")]
    [InlineData(@"Users\deneme\AppData", "senin için tuttuğu")]
    [InlineData(@"Program Files (x86)\Steam\steamapps", "Steam oyunları")]
    [InlineData(@"kod\site\node_modules", "yazılım projesinin")]
    public void Bilinen_yerler_anlatilir(string path, string expected) => Assert.Contains(expected, Describe(path));

    /// <summary>Kökteki adlar başka yerde başka anlama gelir: "Recovery" adlı her klasör Windows'un değildir.</summary>
    [Theory]
    [InlineData(@"Oyunlar\Recovery")]
    [InlineData(@"yedek\Windows.old")]
    [InlineData("Belgelerim")]
    [InlineData(@"baska\Downloads")]
    public void Bilinmeyen_yer_icin_uydurulmaz(string path) => Assert.Null(Describe(path));
}
