using Tertemiz.Core.Inventory;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Inventory;

public sealed class GameLibrariesTests : IDisposable
{
    private readonly Sandbox _pc = new();

    public void Dispose() => _pc.Dispose();

    private string WriteLibraryList(params string[] libraries)
    {
        string steam = Path.Combine(_pc.Paths.ProgramFilesX86, "Steam");
        string entries = string.Concat(libraries.Select((path, index) =>
            $"\t\"{index}\"\n\t{{\n\t\t\"path\"\t\t\"{path.Replace(@"\", @"\\", StringComparison.Ordinal)}\"\n\t}}\n"));
        Sandbox.TextFile(Path.Combine(steam, "steamapps", "libraryfolders.vdf"), "\"libraryfolders\"\n{\n" + entries + "}\n");
        return steam;
    }

    [Fact]
    public void Bütün_Steam_kitaplıkları_bulunur()
    {
        string second = Sandbox.Folder(Path.Combine(_pc.Root, "SteamLibrary"));
        string steam = WriteLibraryList(Path.Combine(_pc.Paths.ProgramFilesX86, "Steam"), second);

        SteamLibraryList list = GameLibraries.SteamLibraries(steam);

        Assert.Equal([steam, second], list.Folders);
        Assert.False(list.AnyMissing);
    }

    [Fact]
    public void Takılı_olmayan_diskteki_kitaplık_bildirilir()
    {
        string steam = WriteLibraryList(Path.Combine(_pc.Root, "Sokulmus Disk", "SteamLibrary"));

        SteamLibraryList list = GameLibraries.SteamLibraries(steam);

        Assert.Equal([steam], list.Folders);
        Assert.True(list.AnyMissing);
    }

    [Fact]
    public void Steam_oyunu_kendi_kaydından_okunur()
    {
        string library = Path.Combine(_pc.Root, "SteamLibrary");
        Sandbox.TextFile(
            Path.Combine(library, "steamapps", "appmanifest_730.acf"),
            "\"AppState\"\n{\n\t\"appid\"\t\t\"730\"\n\t\"name\"\t\t\"Counter-Strike 2\"\n\t\"installdir\"\t\t\"Counter-Strike Global Offensive\"\n}\n");

        InstalledGame game = Assert.Single(GameLibraries.SteamGames([library]));

        Assert.Equal("Counter-Strike 2", game.Name);
        Assert.Equal("730", game.AppId);
        Assert.Equal(Path.Combine(library, "steamapps", "common", "Counter-Strike Global Offensive"), game.Folder);
    }

    [Fact]
    public void Epic_oyunu_kendi_kaydından_okunur_bozuk_kayıt_atlanır()
    {
        string manifests = Path.Combine(_pc.Paths.ProgramData, "Epic", "EpicGamesLauncher", "Data", "Manifests");
        Sandbox.TextFile(Path.Combine(manifests, "a.item"), """{ "DisplayName": "Hogwarts Legacy", "InstallLocation": "D:/Oyunlar/HL" }""");
        Sandbox.TextFile(Path.Combine(manifests, "b.item"), "{ yarım");

        InstalledGame game = Assert.Single(GameLibraries.EpicGames(_pc.Paths.ProgramData));

        Assert.Equal(new InstalledGame("Hogwarts Legacy", @"D:\Oyunlar\HL", null), game);
    }
}
