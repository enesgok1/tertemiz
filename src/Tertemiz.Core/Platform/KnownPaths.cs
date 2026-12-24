using System.Runtime.InteropServices;
using System.Security.Principal;

namespace Tertemiz.Core.Platform;

/// <summary>
/// Taramanın kullandığı bütün klasörler tek yerde. Testler gerçek bilgisayara dokunmasın diye
/// <see cref="ForSandbox"/> ile geçici bir klasörün altına kurulabilir.
/// </summary>
public sealed record KnownPaths
{
    public required string SystemDrive { get; init; }
    public required string Windows { get; init; }
    public required string ProgramFiles { get; init; }
    public required string ProgramFilesX86 { get; init; }
    public required string ProgramData { get; init; }
    public required string UserProfile { get; init; }
    public required string LocalAppData { get; init; }
    public required string LocalAppDataLow { get; init; }
    public required string RoamingAppData { get; init; }
    public required string Temp { get; init; }
    public required string Desktop { get; init; }
    public required string PublicDesktop { get; init; }
    public required string Documents { get; init; }
    public required string Downloads { get; init; }
    public required string Pictures { get; init; }
    public required string Videos { get; init; }
    public required string Music { get; init; }
    public required string SavedGames { get; init; }
    public required string StartMenu { get; init; }
    public required string CommonStartMenu { get; init; }
    public required string Startup { get; init; }
    public required string CommonStartup { get; init; }
    public string? OneDrive { get; init; }

    /// <summary>Takılı sabit disklerin kökleri (ör. C:\, D:\). Taşınabilir ve ağ sürücüleri taranmaz.</summary>
    public required IReadOnlyList<string> FixedDrives { get; init; }

    /// <summary>Tertemiz'in kendi klasörü: ayarlar, geçmiş ve karantina.</summary>
    public required string AppHome { get; init; }

    /// <summary>Yönetici yetkisiyle karantinaya alınanların klasörü. Yalnızca yöneticiler yazabilir.</summary>
    public required string ElevatedAppHome { get; init; }

    public static KnownPaths ForThisComputer()
    {
        string local = Folder(Environment.SpecialFolder.LocalApplicationData);
        string profile = Folder(Environment.SpecialFolder.UserProfile);
        string windows = Folder(Environment.SpecialFolder.Windows);
        string programData = Folder(Environment.SpecialFolder.CommonApplicationData);
        string systemDrive = Path.GetPathRoot(windows)!;

        return new KnownPaths
        {
            SystemDrive = systemDrive,
            Windows = windows,
            ProgramFiles = Folder(Environment.SpecialFolder.ProgramFiles),
            ProgramFilesX86 = Folder(Environment.SpecialFolder.ProgramFilesX86),
            ProgramData = programData,
            UserProfile = profile,
            LocalAppData = local,
            LocalAppDataLow = ShellFolder(LocalAppDataLowId) ?? Path.Combine(profile, "AppData", "LocalLow"),
            RoamingAppData = Folder(Environment.SpecialFolder.ApplicationData),
            // %TEMP% değiştirilmiş olabilir (ör. Belgeler'i gösterebilir). Yalnızca Windows'un standart yeri temizlenir.
            Temp = Path.Combine(local, "Temp"),
            Desktop = Folder(Environment.SpecialFolder.DesktopDirectory),
            PublicDesktop = Folder(Environment.SpecialFolder.CommonDesktopDirectory),
            Documents = Folder(Environment.SpecialFolder.MyDocuments),
            Downloads = ShellFolder(DownloadsId) ?? Path.Combine(profile, "Downloads"),
            Pictures = Folder(Environment.SpecialFolder.MyPictures),
            Videos = Folder(Environment.SpecialFolder.MyVideos),
            Music = Folder(Environment.SpecialFolder.MyMusic),
            SavedGames = ShellFolder(SavedGamesId) ?? Path.Combine(profile, "Saved Games"),
            StartMenu = Folder(Environment.SpecialFolder.StartMenu),
            CommonStartMenu = Folder(Environment.SpecialFolder.CommonStartMenu),
            Startup = Folder(Environment.SpecialFolder.Startup),
            CommonStartup = Folder(Environment.SpecialFolder.CommonStartup),
            OneDrive = Environment.GetEnvironmentVariable("OneDrive") is { Length: > 3 } path && Directory.Exists(path) ? path : null,
            FixedDrives = FindFixedDrives(systemDrive),
            AppHome = Path.Combine(local, "Tertemiz"),
            ElevatedAppHome = Path.Combine(programData, "Tertemiz"),
        };
    }

    /// <summary>Testler için: bütün klasörler verilen geçici klasörün altında kurulur.</summary>
    public static KnownPaths ForSandbox(string root)
    {
        string profile = Path.Combine(root, "Users", "deneme");
        string local = Path.Combine(profile, "AppData", "Local");
        string roaming = Path.Combine(profile, "AppData", "Roaming");
        string programData = Path.Combine(root, "ProgramData");
        string startMenu = Path.Combine(roaming, "Microsoft", "Windows", "Start Menu");
        string commonStartMenu = Path.Combine(programData, "Microsoft", "Windows", "Start Menu");

        var paths = new KnownPaths
        {
            SystemDrive = root,
            Windows = Path.Combine(root, "Windows"),
            ProgramFiles = Path.Combine(root, "Program Files"),
            ProgramFilesX86 = Path.Combine(root, "Program Files (x86)"),
            ProgramData = programData,
            UserProfile = profile,
            LocalAppData = local,
            LocalAppDataLow = Path.Combine(profile, "AppData", "LocalLow"),
            RoamingAppData = roaming,
            Temp = Path.Combine(local, "Temp"),
            Desktop = Path.Combine(profile, "Desktop"),
            PublicDesktop = Path.Combine(root, "Users", "Public", "Desktop"),
            Documents = Path.Combine(profile, "Documents"),
            Downloads = Path.Combine(profile, "Downloads"),
            Pictures = Path.Combine(profile, "Pictures"),
            Videos = Path.Combine(profile, "Videos"),
            Music = Path.Combine(profile, "Music"),
            SavedGames = Path.Combine(profile, "Saved Games"),
            StartMenu = startMenu,
            CommonStartMenu = commonStartMenu,
            Startup = Path.Combine(startMenu, "Programs", "Startup"),
            CommonStartup = Path.Combine(commonStartMenu, "Programs", "Startup"),
            FixedDrives = [root],
            AppHome = Path.Combine(local, "Tertemiz"),
            ElevatedAppHome = Path.Combine(programData, "Tertemiz"),
        };

        foreach (string folder in new[]
        {
            paths.Windows, paths.ProgramFiles, paths.ProgramFilesX86, paths.LocalAppDataLow, paths.Temp, paths.Desktop,
            paths.PublicDesktop, paths.Documents, paths.Downloads, paths.Pictures, paths.Videos, paths.Music,
            paths.SavedGames, paths.Startup, paths.CommonStartup,
        })
        {
            Directory.CreateDirectory(folder);
        }

        return paths;
    }

    /// <summary>Uygulama tam yetkiyle mi çalışıyor? (UAC kapalıysa yönetici hesabında her zaman evet.)</summary>
    public static bool IsElevated { get; } = CheckElevation();

    /// <summary>
    /// Tertemiz kimseye sorulmadan mı yönetici oldu? UAC çalışırken Windows, yönetici hesabının yetkisini kısıtlı ve tam
    /// olarak ikiye böler; bölünmemişse bu hesapta her program yönetici olarak çalışıyordur.
    /// </summary>
    public static bool IsElevatedSilently { get; } = IsElevated && HasUndividedRights();

    private static bool CheckElevation()
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    private static unsafe bool HasUndividedRights()
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        int type;
        return Win32.GetTokenInformation(identity.AccessToken, Win32.TokenElevationType, &type, sizeof(int), out _)
            && type == Win32.TokenElevationTypeDefault;
    }

    private static readonly Guid DownloadsId = new("374DE290-123F-4565-9164-39C4925E467B");
    private static readonly Guid SavedGamesId = new("4C5C32FF-BB9D-43B0-B5B4-2D72E54EAAA4");
    private static readonly Guid LocalAppDataLowId = new("A520A1A4-1780-4FF6-BD18-167343C5AF16");

    private static string Folder(Environment.SpecialFolder folder) =>
        Environment.GetFolderPath(folder, Environment.SpecialFolderOption.DoNotVerify);

    private static string? ShellFolder(Guid id)
    {
        const uint KF_FLAG_DONT_VERIFY = 0x4000;
        int result = Win32.SHGetKnownFolderPath(in id, KF_FLAG_DONT_VERIFY, 0, out nint buffer);
        try
        {
            return result == 0 ? Marshal.PtrToStringUni(buffer) : null;
        }
        finally
        {
            Marshal.FreeCoTaskMem(buffer);
        }
    }

    private static List<string> FindFixedDrives(string systemDrive)
    {
        var drives = new List<string> { systemDrive };
        foreach (DriveInfo drive in DriveInfo.GetDrives())
        {
            if (drive.DriveType == DriveType.Fixed && drive.IsReady
                && !drive.Name.Equals(systemDrive, StringComparison.OrdinalIgnoreCase))
            {
                drives.Add(drive.Name);
            }
        }

        return drives;
    }
}
