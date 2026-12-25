using Tertemiz.Core.Space;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Space;

public sealed class WindowsSpaceTests
{
    [Fact]
    public void Onceki_Windows_ve_kurulum_artiklari_toplanir()
    {
        using var sandbox = new Sandbox();
        Sandbox.File(Path.Combine(sandbox.Root, "Windows.old", "Windows", "a.dll"), 300);
        Sandbox.File(Path.Combine(sandbox.Root, "$WINDOWS.~BT", "b.wim"), 200);
        Sandbox.File(Path.Combine(sandbox.Root, "hiberfil.sys"), 50);

        WindowsSpace space = WindowsSpace.Read(sandbox.Paths, CancellationToken.None);

        Assert.Equal(500, space.OldWindows);
        Assert.Equal(50, space.Hibernation.FileBytes);
    }

    [Fact]
    public void Dosya_yoksa_hazirda_bekletme_kapali_sayilir()
    {
        using var sandbox = new Sandbox();

        Assert.Equal(new Hibernation(false, 0), Hibernation.Read(sandbox.Paths));
    }

    /// <summary>Komutlar gerçekten çalıştırılmaz; Windows'un davranışı taklit edilir.</summary>
    [Theory]
    [InlineData(true, new[] { false })]
    [InlineData(false, new[] { false, true, false })]
    public async Task Kapatinca_dosya_kalirsa_Windows_once_sahiplenir(bool owned, bool[] expected)
    {
        var state = new Hibernation(owned, 6000);
        var commands = new List<bool>();

        Hibernation after = await Hibernation.TurnOffAsync(() => state, isOn =>
        {
            commands.Add(isOn);
            state = (isOn, owned) switch
            {
                (true, _) => new Hibernation(true, 6000),
                (false, true) => new Hibernation(false, 0),
                _ => state,
            };
            owned |= isOn;
            return Task.CompletedTask;
        });

        Assert.Equal(expected, commands);
        Assert.Equal(new Hibernation(false, 0), after);
    }
}
