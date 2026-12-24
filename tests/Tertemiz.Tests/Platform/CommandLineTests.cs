using Tertemiz.Core.Platform;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Platform;

public sealed class CommandLineTests : IDisposable
{
    private static readonly string Windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);

    private readonly Sandbox _pc = new();

    public void Dispose() => _pc.Dispose();

    [Theory]
    [InlineData("\"C:\\Yok Klasör\\program.exe\" --gizli", @"C:\Yok Klasör\program.exe")]
    [InlineData(@"C:\Yok\program.exe -a b", @"C:\Yok\program.exe")]
    [InlineData(@"C:\Yok Klasör\program.exe /x", @"C:\Yok Klasör\program.exe")]
    [InlineData(@"\??\C:\Yok\surucu.exe", @"C:\Yok\surucu.exe")]
    public void Program_yolu_komuttan_ayıklanır(string command, string expected) =>
        Assert.Equal(expected, CommandLine.ExecutablePath(command));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("rundll32 shell32.dll,Control_RunDLL")]
    [InlineData(@"\\sunucu\paylasim\program.exe")]
    [InlineData("shell:AppsFolder\\Uygulama")]
    public void Bilinemeyen_yol_bozuk_sayılmasın_diye_boş_döner(string? command) =>
        Assert.Null(CommandLine.ExecutablePath(command));

    [Fact]
    public void Tırnaksız_ve_boşluklu_yolda_var_olan_dosya_seçilir()
    {
        string program = Sandbox.File(Path.Combine(_pc.Root, "Riot Games", "Riot Client", "RiotClientServices.exe"));

        Assert.Equal(program, CommandLine.ExecutablePath(program + " --launch-background-mode"));
        Assert.Equal(program, CommandLine.ExecutablePath(Path.ChangeExtension(program, null) + " --x"));
    }

    [Theory]
    [InlineData("\"C:\\Yok Klasör\\kaldir.exe\" /S  /D=C:\\x", @"C:\Yok Klasör\kaldir.exe", @"/S  /D=C:\x")]
    [InlineData(@"C:\Yok\kaldir.exe -a b", @"C:\Yok\kaldir.exe", "-a b")]
    [InlineData(@"C:\Yok Klasör\kaldir.exe", @"C:\Yok Klasör\kaldir.exe", "")]
    [InlineData("rundll32 dfshim.dll,ShArpMaintain x", null, "")]
    [InlineData(null, null, "")]
    public void Komut_programa_ve_parametrelerine_ayrılır(string? command, string? program, string arguments) =>
        Assert.Equal((program, arguments), CommandLine.Split(command));

    [Fact]
    public void Ortam_değişkeni_açılır() =>
        Assert.Equal(
            Path.Combine(Windows, "System32", "notepad.exe"),
            CommandLine.ExecutablePath(@"%SystemRoot%\System32\notepad.exe dosya.txt"),
            ignoreCase: true);

    [Fact]
    public void Rundll32_komutunda_asıl_çalışan_kitaplık_bulunur()
    {
        Assert.Equal(@"C:\Yok Klasör\arac.dll", CommandLine.HostedLibraryPath("rundll32.exe \"C:\\Yok Klasör\\arac.dll\",Baslat"));
        Assert.Null(CommandLine.HostedLibraryPath(@"C:\Yok\program.exe"));
    }

    [Theory]
    [InlineData(@"\SystemRoot\System32\drivers\x.sys", @"C:\Windows\System32\drivers\x.sys")]
    [InlineData(@"system32\drivers\x.sys", @"C:\Windows\system32\drivers\x.sys")]
    [InlineData(@"\??\C:\Araçlar Klasörü\x.sys", @"C:\Araçlar Klasörü\x.sys")]
    [InlineData("\"C:\\Yok\\hizmet.exe\" -k ag", @"C:\Yok\hizmet.exe")]
    [InlineData(null, null)]
    public void Hizmet_yolu_tam_yola_çevrilir(string? imagePath, string? expected) =>
        Assert.Equal(expected, WindowsServices.ResolvePath(imagePath, @"C:\Windows"));
}
