using Tertemiz.Core.Platform;
using Tertemiz.Core.Settings;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Settings;

public sealed class ProgramShortcutsTests : IDisposable
{
    private readonly Sandbox _pc = new();
    private readonly string _program;
    private readonly ProgramShortcuts _shortcuts;

    public ProgramShortcutsTests()
    {
        // Eski (ANSI) kodlamaya sığmayan harfler de bozulmadan yazılmalı.
        _program = Sandbox.File(Path.Combine(_pc.Root, "Ünlü Çalışma 日本", "Tertemiz.exe"));
        _shortcuts = new ProgramShortcuts(_pc.Paths, _program);
        Sandbox.Folder(_pc.Paths.Desktop);
        Sandbox.Folder(Path.Combine(_pc.Paths.StartMenu, "Programs"));
    }

    private string DesktopLink => Path.Combine(_pc.Paths.Desktop, "Tertemiz.lnk");

    private string StartMenuLink => Path.Combine(_pc.Paths.StartMenu, "Programs", "Tertemiz.lnk");

    public void Dispose() => _pc.Dispose();

    [Fact]
    public void Kısayol_yoksa_hiçbir_yer_dolu_görünmez() => Assert.Empty(_shortcuts.Read());

    [Fact]
    public void Eklenen_kısayol_programı_açar()
    {
        Assert.True(_shortcuts.Set(ShortcutPlace.Desktop, wanted: true));

        Assert.Equal([ShortcutPlace.Desktop], _shortcuts.Read());
        Assert.Equal(_program, ShortcutFile.Read(DesktopLink)?.Target);
        Assert.False(File.Exists(StartMenuLink));

        Assert.True(_shortcuts.Set(ShortcutPlace.StartMenu, wanted: true));

        Assert.Equal([ShortcutPlace.Desktop, ShortcutPlace.StartMenu], _shortcuts.Read());
        Assert.Equal(_program, ShortcutFile.Read(StartMenuLink)?.Target);
    }

    [Fact]
    public void Kaldırılan_kısayol_silinir_program_yerinde_kalır()
    {
        _shortcuts.Set(ShortcutPlace.Desktop, wanted: true);
        _shortcuts.Set(ShortcutPlace.StartMenu, wanted: true);

        Assert.True(_shortcuts.Set(ShortcutPlace.Desktop, wanted: false));

        Assert.Equal([ShortcutPlace.StartMenu], _shortcuts.Read());
        Assert.False(File.Exists(DesktopLink));
        Assert.True(File.Exists(_program));
    }

    [Fact]
    public void Olmayan_kısayolu_kaldırmak_hata_değildir() => Assert.True(_shortcuts.Set(ShortcutPlace.Desktop, wanted: false));

    [Fact]
    public void Aynı_adlı_başka_kısayol_ne_ezilir_ne_silinir()
    {
        string other = Sandbox.File(Path.Combine(_pc.Root, "Başka", "BaskaProgram.exe"));
        Sandbox.Shortcut(DesktopLink, other);

        Assert.Empty(_shortcuts.Read());
        Assert.False(_shortcuts.Set(ShortcutPlace.Desktop, wanted: true));
        _shortcuts.Set(ShortcutPlace.Desktop, wanted: false);
        _shortcuts.Repair();

        Assert.Equal(other, ShortcutFile.Read(DesktopLink)?.Target);
    }

    [Fact]
    public void Kısayol_olmayan_aynı_adlı_dosya_ezilmez()
    {
        Sandbox.TextFile(DesktopLink, "not");

        Assert.False(_shortcuts.Set(ShortcutPlace.Desktop, wanted: true));

        Assert.Equal("not", File.ReadAllText(DesktopLink));
    }

    [Fact]
    public void Program_taşınınca_kısayol_yeni_yerini_açar()
    {
        Sandbox.BrokenShortcut(DesktopLink, Path.Combine(_pc.Root, "Eski yer", "Tertemiz.exe"));

        _shortcuts.Repair();

        Assert.Equal(_program, ShortcutFile.Read(DesktopLink)?.Target);
        Assert.False(File.Exists(StartMenuLink));
    }

    [Fact]
    public void Yerinde_duran_başka_kopyayı_açan_kısayol_kendiliğinden_değişmez()
    {
        string copy = Sandbox.File(Path.Combine(_pc.Root, "Kopya", "Tertemiz.exe"));
        Sandbox.Shortcut(DesktopLink, copy);

        _shortcuts.Repair();

        Assert.Equal(copy, ShortcutFile.Read(DesktopLink)?.Target);
        Assert.Equal([ShortcutPlace.Desktop], _shortcuts.Read());
    }

    [Fact]
    public void Adı_değiştirilmiş_programın_kısayolu_da_tanınır()
    {
        string renamed = Sandbox.File(Path.Combine(_pc.Root, "Temizlik.exe"));
        var shortcuts = new ProgramShortcuts(_pc.Paths, renamed);

        Assert.True(shortcuts.Set(ShortcutPlace.Desktop, wanted: true));

        Assert.Equal([ShortcutPlace.Desktop], shortcuts.Read());
    }

    [Fact]
    public void Yazılamayan_yerde_olmadı_der()
    {
        Directory.Delete(_pc.Paths.Desktop, recursive: true);

        Assert.False(_shortcuts.Set(ShortcutPlace.Desktop, wanted: true));

        Assert.Empty(_shortcuts.Read());
    }
}
