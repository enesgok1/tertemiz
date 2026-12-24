using System.Security;
using Microsoft.Win32;
using Tertemiz.Core.Platform;

namespace Tertemiz.Core.Inventory;

/// <summary>Windows'un "Yüklü uygulamalar" listesindeki bir kayıt.</summary>
public sealed record InstalledProgram
{
    public required string Name { get; init; }

    public string? Publisher { get; init; }

    public string? InstallLocation { get; init; }

    public string? UninstallCommand { get; init; }

    public string? IconPath { get; init; }

    public required RegistryHive Hive { get; init; }

    public required RegistryView View { get; init; }

    public required string KeyPath { get; init; }

    /// <summary>Windows Installer (MSI) kurulumu: kaldırma dosyası program klasöründe değil, Windows'un kendi deposunda.</summary>
    public bool IsWindowsInstaller { get; init; }

    /// <summary>Listede gösterilmeyen yardımcı bileşen ya da güncelleme.</summary>
    public bool IsHidden { get; init; }

    /// <summary>Kurulumun bildirdiği boyut (bayt). Bildirmediyse 0.</summary>
    public long EstimatedSize { get; init; }

    /// <summary>Windows bunun kaldırılmasına izin vermiyor.</summary>
    public bool IsPermanent { get; init; }

    /// <summary>Kaldırma programının yolu; çözülemiyorsa null.</summary>
    public string? UninstallerPath => CommandLine.ExecutablePath(UninstallCommand);
}

/// <summary>Kurulu programları kayıt defterinden okur.</summary>
public static class InstalledPrograms
{
    internal const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";

    public static IReadOnlyList<InstalledProgram> List()
    {
        var programs = new List<InstalledProgram>();
        foreach ((RegistryHive hive, RegistryView view) in new[]
        {
            (RegistryHive.LocalMachine, RegistryView.Registry64),
            (RegistryHive.LocalMachine, RegistryView.Registry32),
            (RegistryHive.CurrentUser, RegistryView.Registry64),
        })
        {
            programs.AddRange(Read(hive, view, UninstallKey));
        }

        return programs;
    }

    internal static List<InstalledProgram> Read(RegistryHive hive, RegistryView view, string rootPath)
    {
        var programs = new List<InstalledProgram>();
        using RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, view);
        using RegistryKey? root = baseKey.OpenSubKey(rootPath);
        foreach (string keyName in root?.GetSubKeyNames() ?? [])
        {
            try
            {
                using RegistryKey? key = root!.OpenSubKey(keyName);
                if (key?.GetValue("DisplayName") is not string name || string.IsNullOrWhiteSpace(name))
                {
                    continue;
                }

                programs.Add(new InstalledProgram
                {
                    Name = name.Trim(),
                    Publisher = Text(key, "Publisher"),
                    InstallLocation = CleanFolder(Text(key, "InstallLocation")),
                    UninstallCommand = Text(key, "UninstallString"),
                    IconPath = CleanIcon(Text(key, "DisplayIcon")),
                    Hive = hive,
                    View = view,
                    KeyPath = rootPath + "\\" + keyName,
                    IsWindowsInstaller = key.GetValue("WindowsInstaller") is 1
                        || (Text(key, "UninstallString")?.Contains("msiexec", StringComparison.OrdinalIgnoreCase) ?? false),
                    IsHidden = key.GetValue("SystemComponent") is 1 || key.GetValue("ParentKeyName") is not null,
                    EstimatedSize = key.GetValue("EstimatedSize") is int kilobytes ? (uint)kilobytes * 1024L : 0,
                    IsPermanent = key.GetValue("NoRemove") is 1,
                });
            }
            catch (Exception error) when (error is SecurityException or UnauthorizedAccessException or IOException)
            {
                // Okunamayan kayıt atlanır.
            }
        }

        return programs;
    }

    private static string? Text(RegistryKey key, string name) =>
        key.GetValue(name) is string text && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;

    private static string? CleanFolder(string? path)
    {
        path = path?.Trim('"', ' ').Replace('/', '\\').TrimEnd('\\');
        return path is { Length: > 3 } && Path.IsPathFullyQualified(path) ? path : null;
    }

    /// <summary>"C:\x\y.exe,0" biçimindeki simge yolundan dosya yolunu alır.</summary>
    private static string? CleanIcon(string? path)
    {
        if (path is null)
        {
            return null;
        }

        int comma = path.LastIndexOf(',');
        path = (comma > 2 ? path[..comma] : path).Trim('"', ' ');
        return Path.IsPathFullyQualified(path) ? path : null;
    }
}
