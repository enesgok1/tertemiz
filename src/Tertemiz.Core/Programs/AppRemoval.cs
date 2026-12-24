using System.Security;
using Microsoft.Win32;
using Tertemiz.Core.Inventory;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;

namespace Tertemiz.Core.Programs;

/// <summary>Programın nereden kaldırılacağı.</summary>
public enum UninstallRoute
{
    /// <summary>Programın kendi kaldırıcısı. Bazıları ayrıca sormadan kaldırır.</summary>
    Uninstaller,

    /// <summary>Steam'in "kaldırılsın mı" sorusu.</summary>
    Steam,

    /// <summary>Epic Games Launcher'ın kitaplığı; oyunu kullanıcı orada bulup kaldırır.</summary>
    Epic,

    /// <summary>Windows'un uygulama listesi; programı kullanıcı orada bulup kaldırır.</summary>
    WindowsList,
}

/// <summary>Programı kaldırmak için açılacak şey.</summary>
/// <param name="Target">Program dosyası ya da bağlantı. Null: Tertemiz açmaz, kullanıcının kendisi açması gerekir.</param>
public sealed record UninstallStart(UninstallRoute Route, string? Target, string Arguments = "")
{
    /// <summary>Windows'un uygulama listesi.</summary>
    public static UninstallStart WindowsList { get; } = new(UninstallRoute.WindowsList, "ms-settings:appsfeatures");
}

/// <summary>Programın nasıl kaldırılacağı. Tertemiz programı kendisi silmez, onun kendi kaldırıcısını açar.</summary>
public abstract record AppRemoval
{
    /// <summary>Kaldırma bitti mi? Bilinemiyorsa null.</summary>
    public abstract bool? IsGone();

    /// <summary>Kaldırmak için neyin açılacağı.</summary>
    /// <param name="isOverpowered">
    /// Tertemiz'e ayrıca yönetici izni verildi. Açacağı program da yönetici olur; bu yüzden herkesin değiştirebildiği
    /// yerdeki bir program açılmaz, kaldırma Windows'a bırakılır.
    /// </param>
    internal abstract UninstallStart Start(KnownPaths paths, bool isOverpowered);

    /// <summary>Dosyası yok olduğunda kaldırılmış sayılan kayıt.</summary>
    private protected static bool? IsFileGone(string manifest) => LocalFile.Check(manifest) switch
    {
        Presence.Missing => true,
        Presence.Exists => false,
        _ => null,
    };
}

/// <summary>Windows'un listesindeki program.</summary>
/// <param name="Program">Çalıştırılacak kaldırıcı. Bilinmiyorsa ya da dosyası yoksa null: kaldırma Windows'un listesinden yapılır.</param>
public sealed record RegisteredRemoval(string? Program, string Arguments, RegistryHive Hive, RegistryView View, string KeyPath) : AppRemoval
{
    internal static RegisteredRemoval For(InstalledProgram program, KnownPaths paths)
    {
        string keyName = Path.GetFileName(program.KeyPath);
        if (program.IsWindowsInstaller && Guid.TryParse(keyName, out Guid product))
        {
            // Kayıttaki komut çoğu zaman "onar ya da değiştir" penceresini açar; /x doğrudan kaldırmayı sorar.
            return new RegisteredRemoval(
                Path.Combine(paths.Windows, "System32", "msiexec.exe"), $"/x {product:B}", program.Hive, program.View, program.KeyPath);
        }

        (string? file, string arguments) = CommandLine.Split(program.UninstallCommand);
        return LocalFile.Check(file) == Presence.Exists
            ? new RegisteredRemoval(file, arguments, program.Hive, program.View, program.KeyPath)
            : new RegisteredRemoval(null, "", program.Hive, program.View, program.KeyPath);
    }

    internal override UninstallStart Start(KnownPaths paths, bool isOverpowered) =>
        Program is null || (isOverpowered && !IsProtected(paths))
            ? UninstallStart.WindowsList
            : new UninstallStart(UninstallRoute.Uninstaller, Program, Arguments);

    /// <summary>Kaydı ve kaldırıcıyı yalnızca yöneticiler mi değiştirebilir? Kullanıcının kendi kaydını her program değiştirebilir.</summary>
    private bool IsProtected(KnownPaths paths) =>
        Hive == RegistryHive.LocalMachine
        && new[] { paths.Windows, paths.ProgramFiles, paths.ProgramFilesX86, Path.Combine(paths.ProgramData, "Package Cache") }
            .Any(folder => PathGuard.IsSameOrInside(Program!, folder));

    public override bool? IsGone()
    {
        try
        {
            using RegistryKey root = RegistryKey.OpenBaseKey(Hive, View);
            using RegistryKey? key = root.OpenSubKey(KeyPath);
            return key is null;
        }
        catch (Exception error) when (error is SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }
}

/// <summary>Steam oyunu: Steam'in kendi "kaldır" sorusu açılır.</summary>
/// <param name="Manifest">Steam'in oyunu kaldırınca sildiği kayıt dosyası.</param>
public sealed record SteamRemoval(string AppId, string Manifest) : AppRemoval
{
    public override bool? IsGone() => IsFileGone(Manifest);

    /// <summary>
    /// Steam'in oyunları Windows'un listesinde de durur. Numara, her programın değiştirebildiği bir dosyadan okunur:
    /// bağlantıya yalnızca rakam yazılır.
    /// </summary>
    internal override UninstallStart Start(KnownPaths paths, bool isOverpowered) =>
        isOverpowered || !AppId.All(char.IsAsciiDigit)
            ? UninstallStart.WindowsList
            : new UninstallStart(UninstallRoute.Steam, "steam://uninstall/" + AppId);
}

/// <summary>
/// Epic'in eski başlatıcısıyla kurulan oyun: Windows'un listesine yazılmaz, oyun kitaplığı açılır. Yeni başlatıcının
/// oyunları Windows'un listesindedir ve kendi kaldırıcıları vardır.
/// </summary>
/// <param name="Manifest">Epic'in oyunu kaldırınca sildiği kayıt dosyası.</param>
public sealed record EpicRemoval(string Manifest) : AppRemoval
{
    public override bool? IsGone() => IsFileGone(Manifest);

    internal override UninstallStart Start(KnownPaths paths, bool isOverpowered) =>
        new(UninstallRoute.Epic, isOverpowered ? null : "com.epicgames.launcher://store/library");
}
