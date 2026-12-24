using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Safety;

/// <summary>Koruma kuralları gerçek bilgisayarın yollarıyla da sınanır; yalnızca karar sorulur, hiçbir şey silinmez.</summary>
public sealed class PathGuardTests
{
    private static readonly KnownPaths Real = KnownPaths.ForThisComputer();
    private static readonly PathGuard Guard = new(Real);

    public static TheoryData<string> ProtectedPlaces()
    {
        string profile = Real.UserProfile;
        return new TheoryData<string>(
            Real.SystemDrive,
            Real.Windows,
            Path.Combine(Real.Windows, "System32"),
            Path.Combine(Real.Windows, "System32", "drivers", "etc", "hosts"),
            Path.Combine(Real.Windows, "Installer"),
            Path.Combine(Real.Windows, "Prefetch"),
            Path.Combine(Real.Windows, "Prefetch", "CS2.EXE-12345678.pf"),
            Path.Combine(Real.Windows, "Temp"),
            Path.Combine(Real.Windows, "Logs"),
            Path.Combine(Real.Windows, "WinSxS", "x"),
            Path.Combine(Real.Windows, "SoftwareDistribution"),
            Path.Combine(Real.Windows, "SoftwareDistribution", "DataStore", "DataStore.edb"),
            Real.ProgramFiles,
            Real.ProgramFilesX86,
            Path.Combine(Real.ProgramFiles, "WindowsApps", "x"),
            Path.Combine(Real.ProgramFiles, "Riot Vanguard", "vgc.exe"),
            Path.Combine(Real.ProgramFiles, "FACEIT AC", "faceitclient.exe"),
            Path.Combine(Real.ProgramFilesX86, "EasyAntiCheat_EOS", "EasyAntiCheat_EOS.exe"),
            Path.Combine(Real.ProgramFilesX86, "Common Files", "BattlEye", "BEService.exe"),
            Real.ProgramData,
            Path.Combine(Real.ProgramData, "Microsoft"),
            Path.Combine(Real.ProgramData, "Package Cache", "x"),
            profile,
            Path.GetDirectoryName(profile)!,
            Path.Combine(profile, "AppData"),
            Path.Combine(profile, ".ssh", "id_ed25519"),
            Real.LocalAppData,
            Path.Combine(Real.LocalAppData, "Packages", "x"),
            Path.Combine(Real.LocalAppData, "Microsoft"),
            Path.Combine(Real.LocalAppData, "Microsoft", "Credentials", "x"),
            Path.Combine(Real.LocalAppData, "Programs"),
            Path.Combine(Real.LocalAppData, "DigitalEntitlements", "x"),
            Real.RoamingAppData,
            Path.Combine(Real.RoamingAppData, "CitizenFX", "ros_id.dat"),
            Path.Combine(Real.RoamingAppData, "Microsoft"),
            Path.Combine(Real.RoamingAppData, "Microsoft", "Protect", "x"),
            Path.Combine(Real.RoamingAppData, "EasyAntiCheat", "x"),
            Real.Temp,
            Real.Desktop,
            Real.Documents,
            Real.Downloads,
            Real.Pictures,
            Real.StartMenu,
            Path.Combine(Real.StartMenu, "Programs"),
            Real.CommonStartMenu,
            Real.AppHome,
            Path.Combine(Real.AppHome, "Karantina", "x"),
            Real.ElevatedAppHome,
            Path.Combine(Real.SystemDrive, "pagefile.sys"),
            Path.Combine(Real.SystemDrive, "$Recycle.Bin", "x"),
            Path.Combine(Real.SystemDrive, "System Volume Information"));
    }

    [Theory]
    [MemberData(nameof(ProtectedPlaces))]
    public void Korunan_yerler_silinemez(string path)
    {
        Assert.False(Guard.CanRemove(path, Real.SystemDrive).Allowed);
        Assert.False(Guard.CanRemove(path + @"\", Real.SystemDrive).Allowed);
        Assert.False(Guard.CanRemove(path.ToUpperInvariant(), Real.SystemDrive).Allowed);
    }

    [Fact]
    public void Korunan_klasorun_ustu_de_silinemez()
    {
        Assert.False(Guard.CanRemove(Path.Combine(Real.ProgramFilesX86, "Common Files"), Real.ProgramFilesX86).Allowed);
        Assert.False(Guard.CanRemove(Path.Combine(Real.RoamingAppData, "Microsoft", "Windows"), Real.RoamingAppData).Allowed);
    }

    [Fact]
    public void Siradan_kalinti_klasoru_silinebilir()
    {
        Assert.True(Guard.CanRemove(Path.Combine(Real.LocalAppData, "EskiOyun"), Real.LocalAppData).Allowed);
        Assert.True(Guard.CanRemove(Path.Combine(Real.ProgramFiles, "Eski Program"), Real.ProgramFiles).Allowed);
        Assert.True(Guard.CanRemove(Path.Combine(Real.Downloads, "kurulum.exe"), Real.Downloads).Allowed);
        Assert.True(Guard.CanRemove(Path.Combine(Real.Desktop, "bozuk.lnk"), Real.Desktop).Allowed);
        Assert.True(Guard.CanRemove(Path.Combine(Real.CommonStartMenu, "Programs", "bozuk.lnk"), Real.CommonStartMenu).Allowed);
    }

    [Fact]
    public void Cokme_dokumu_tek_dosya_olarak_silinebilir()
    {
        string dump = Path.Combine(Real.Windows, "MEMORY.DMP");

        Assert.True(Guard.CanRemove(dump, Real.Windows).Allowed);
    }

    [Fact]
    public void Tarama_klasorunun_disina_cikilamaz()
    {
        string scope = Path.Combine(Real.LocalAppData, "EskiOyun");

        Assert.False(Guard.CanRemove(Path.Combine(Real.LocalAppData, "BaskaOyun", "x"), scope).Allowed);
        Assert.False(Guard.CanRemove(Path.Combine(scope, "..", "BaskaOyun"), scope).Allowed);
        Assert.False(Guard.CanRemove(Path.Combine(Real.LocalAppData, "EskiOyun2"), scope).Allowed);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("klasor")]
    [InlineData(@"..\x")]
    [InlineData(@"\\sunucu\paylasim\x")]
    [InlineData(@"\\?\C:\x")]
    [InlineData(@"\\.\PhysicalDrive0")]
    [InlineData(@"C:")]
    [InlineData(@"C:x")]
    [InlineData(@"C:\klasor\*")]
    [InlineData(@"C:\klasor\?.txt")]
    public void Belirsiz_yollar_kabul_edilmez(string path)
    {
        Assert.False(Guard.CanRemove(path, Real.SystemDrive).Allowed);
        Assert.False(Guard.CanSweep(path).Allowed);
        Assert.False(Guard.CanRestore(path).Allowed);
    }

    [Fact]
    public void Kisisel_klasorlerin_icerigi_topluca_silinemez()
    {
        foreach (string folder in new[]
        {
            Real.SystemDrive, Real.Windows, Real.UserProfile, Real.LocalAppData, Real.RoamingAppData, Real.ProgramData,
            Real.ProgramFiles, Real.ProgramFilesX86, Real.Desktop, Real.Documents, Real.Downloads, Real.Pictures,
            Real.Videos, Real.Music, Real.SavedGames, Real.StartMenu, Path.Combine(Real.Windows, "System32"),
            Path.Combine(Real.LocalAppData, "Packages"), Path.Combine(Real.LocalAppData, "Microsoft"),
        })
        {
            Assert.False(Guard.CanSweep(folder).Allowed, folder);
        }
    }

    [Fact]
    public void Gecici_klasorlerin_icerigi_temizlenebilir()
    {
        foreach (string folder in new[]
        {
            Real.Temp,
            Path.Combine(Real.Windows, "Temp"),
            Path.Combine(Real.Windows, "SoftwareDistribution", "Download"),
            Path.Combine(Real.Windows, "Logs", "CBS"),
            Path.Combine(Real.ProgramData, "Microsoft", "Windows", "WER", "ReportArchive"),
            Path.Combine(Real.LocalAppData, "D3DSCache"),
            Path.Combine(Real.LocalAppData, "Microsoft", "Windows", "INetCache"),
        })
        {
            Assert.True(Guard.CanSweep(folder).Allowed, folder);
        }
    }

    [Theory]
    [MemberData(nameof(ProtectedPlaces))]
    public void Korunan_yeri_iceren_klasorun_icerigi_topluca_silinemez(string path)
    {
        Assert.False(Guard.CanSweep(Path.GetDirectoryName(path) ?? path).Allowed);
    }

    [Fact]
    public void Baska_diske_tasinmis_klasor_temizlenir_baska_yere_baglanmis_klasore_dokunulmaz()
    {
        string cache = Path.Combine(Real.LocalAppData, "Program", "Cache");

        Assert.True(Guard.CanSweepReal(cache, cache.ToUpperInvariant()).Allowed);
        Assert.True(Guard.CanSweepReal(cache, @"X:\Tasinan\Cache").Allowed);
        Assert.True(Guard.CanRemoveReal(Path.Combine(cache, "a"), @"X:\Tasinan\Cache\a", @"X:\Tasinan").Allowed);

        foreach ((string from, string to) in new[]
        {
            (cache, Path.Combine(Real.ProgramFiles, "Oyun")),
            (cache, Path.Combine(Real.LocalAppData, "Baska")),
            (cache, Path.Combine(Real.SystemDrive, "Arsiv")),
            (cache, @"X:\"),
            (@"X:\Cache", Path.Combine(Real.ProgramFiles, "Oyun")),
            (@"X:\Cache", Path.Combine(Real.LocalAppData, "Baska")),
            (@"X:\Cache", Path.Combine(Real.ProgramData, "Program")),
        })
        {
            Assert.False(Guard.CanSweepReal(from, to).Allowed, $"{from} > {to}");
            Assert.False(Guard.CanRemoveReal(from, to, Path.GetPathRoot(to)!).Allowed && to.Length > 3, $"{from} > {to}");
        }
    }

    [Fact]
    public void Ad_benzerligi_klasorun_icinde_sayilmaz()
    {
        Assert.True(PathGuard.IsSameOrInside(@"C:\Windows\Temp", @"C:\Windows"));
        Assert.True(PathGuard.IsSameOrInside(@"C:\windows", @"C:\Windows\"));
        Assert.True(PathGuard.IsSameOrInside(@"C:\x", @"C:\"));
        Assert.False(PathGuard.IsSameOrInside(@"C:\Windows2", @"C:\Windows"));
        Assert.False(PathGuard.IsSameOrInside(@"C:\", @"C:\Windows"));
    }

    [Fact]
    public void Sahte_bilgisayarda_da_ayni_kurallar_gecerli()
    {
        using var sandbox = new Sandbox();

        Assert.False(sandbox.Guard.CanSweep(sandbox.Paths.Documents).Allowed);
        Assert.False(sandbox.Guard.CanRemove(sandbox.Paths.Windows, sandbox.Root).Allowed);
        Assert.True(sandbox.Guard.CanSweep(sandbox.Paths.Temp).Allowed);
    }
}
