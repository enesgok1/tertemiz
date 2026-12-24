using Tertemiz.Core.Platform;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Platform;

public sealed class ShortcutFileTests : IDisposable
{
    private readonly Sandbox _pc = new();

    public void Dispose() => _pc.Dispose();

    [Fact]
    public void Windowsun_yazdığı_kısayolun_hedefi_ve_seçenekleri_okunur()
    {
        string target = Sandbox.File(Path.Combine(_pc.Root, "Çok Güzel Şeyler", "ığdır.exe"));
        string link = Sandbox.Shortcut(Path.Combine(_pc.Paths.Desktop, "Oyun.lnk"), target, "--tam-ekran");

        ShortcutFile? shortcut = ShortcutFile.Read(link);

        Assert.Equal(new ShortcutFile(target, "--tam-ekran", IsAdvertised: false), shortcut);
    }

    [Fact]
    public void Hedefi_silinmiş_kısayolun_eski_yolu_okunur()
    {
        string target = Sandbox.File(Path.Combine(_pc.Root, "Eski", "program.exe"));
        string link = Sandbox.Shortcut(Path.Combine(_pc.Paths.Desktop, "Eski.lnk"), target);
        File.Delete(target);

        Assert.Equal(target, ShortcutFile.Read(link)?.Target);
        Assert.Equal(Presence.Missing, LocalFile.Check(target));
    }

    [Fact]
    public void Bozuk_ve_olmayan_dosya_boş_döner()
    {
        Assert.Null(ShortcutFile.Read(Sandbox.TextFile(Path.Combine(_pc.Root, "sahte.lnk"), "kısayol değil")));
        Assert.Null(ShortcutFile.Read(Path.Combine(_pc.Root, "yok.lnk")));
    }

    [Theory]
    [InlineData(@"\\sunucu\paylasim\a.exe")]
    [InlineData("a.exe")]
    [InlineData(@"%YOKBOYLEBIRSEY%\a.exe")]
    [InlineData(null)]
    public void Ulaşılamayan_yola_yok_denmez(string? path) => Assert.Equal(Presence.Unknown, LocalFile.Check(path));

    [Fact]
    public void Görme_izni_olmayan_dosyaya_yok_denmez()
    {
        string file = Sandbox.File(Path.Combine(_pc.Paths.ProgramFiles, "Kapalı", "hizmet.exe"));
        using IDisposable hidden = Sandbox.Hide(Path.GetDirectoryName(file)!);

        Assert.Equal(Presence.Unknown, LocalFile.Check(file));
    }
}
