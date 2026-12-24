using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;

namespace Tertemiz.Core.Platform;

/// <summary>Windows hizmeti ya da sürücü kaydı.</summary>
/// <param name="ExecutablePath">Programın ya da sürücünün tam yolu; çözülemediyse null.</param>
public sealed record WindowsService(string Name, string DisplayName, string? ExecutablePath, bool IsDriver);

/// <summary>Hizmet ve sürücü kayıtlarını okur, gerekirse kaldırır.</summary>
public static class WindowsServices
{
    internal const string RegistryPath = @"SYSTEM\CurrentControlSet\Services";

    public static IReadOnlyList<WindowsService> List(string windowsFolder)
    {
        var services = new List<WindowsService>();
        using RegistryKey? root = Registry.LocalMachine.OpenSubKey(RegistryPath);
        foreach (string name in root?.GetSubKeyNames() ?? [])
        {
            if (Read(root!, name, windowsFolder) is { } service)
            {
                services.Add(service);
            }
        }

        return services;
    }

    /// <summary>Adı verilen hizmet. Kayıtlı değilse ya da okunamıyorsa null.</summary>
    public static WindowsService? Find(string name, string windowsFolder)
    {
        using RegistryKey? root = Registry.LocalMachine.OpenSubKey(RegistryPath);
        return root is null ? null : Read(root, name, windowsFolder);
    }

    private static WindowsService? Read(RegistryKey root, string name, string windowsFolder)
    {
        try
        {
            using RegistryKey? key = root.OpenSubKey(name);
            if (key?.GetValue("Type") is not int type)
            {
                return null;
            }

            const int DriverTypes = 0x1 | 0x2;
            const int ProgramTypes = 0x10 | 0x20;
            bool isDriver = (type & DriverTypes) != 0;
            if (!isDriver && (type & ProgramTypes) == 0)
            {
                return null;
            }

            string? display = key.GetValue("DisplayName") as string;
            return new WindowsService(
                name,
                // "@oem12.inf,%ad%" gibi kaynak başvuruları okunur bir ad değildir.
                string.IsNullOrWhiteSpace(display) || display.StartsWith('@') ? name : display,
                ResolvePath(key.GetValue("ImagePath") as string, windowsFolder),
                isDriver);
        }
        catch (Exception error) when (error is SecurityException or UnauthorizedAccessException or IOException)
        {
            // Okunamayan hizmet kaydı atlanır.
            return null;
        }
    }

    /// <summary>"\SystemRoot\System32\drivers\x.sys", "system32\drivers\x.sys", "\??\C:\x.sys" biçimlerini tam yola çevirir.</summary>
    internal static string? ResolvePath(string? imagePath, string windowsFolder)
    {
        if (string.IsNullOrWhiteSpace(imagePath))
        {
            return null;
        }

        string path = imagePath.Trim();
        const string SystemRoot = @"\SystemRoot\";
        if (path.StartsWith(SystemRoot, StringComparison.OrdinalIgnoreCase))
        {
            path = Path.Combine(windowsFolder, path[SystemRoot.Length..]);
        }
        else if (path.StartsWith(@"system32\", StringComparison.OrdinalIgnoreCase))
        {
            path = Path.Combine(windowsFolder, path);
        }

        if (path.StartsWith(@"\??\", StringComparison.Ordinal))
        {
            path = path[4..];
        }

        return path.EndsWith(".sys", StringComparison.OrdinalIgnoreCase) && Path.IsPathFullyQualified(path)
            ? path
            : CommandLine.ExecutablePath(path);
    }

    /// <summary>Hizmeti durdurur (çalışıyorsa) ve kaydını siler. Yönetici izni gerekir. Dönen değer Windows hata kodudur.</summary>
    internal static unsafe int Remove(string name)
    {
        const uint SC_MANAGER_CONNECT = 0x1;
        const uint SERVICE_STOP = 0x20;
        const uint SERVICE_CONTROL_STOP = 0x1;
        const int ServiceStatusSize = 28;

        nint manager = Win32.OpenSCManager(null, null, SC_MANAGER_CONNECT);
        if (manager == 0)
        {
            return Marshal.GetLastPInvokeError();
        }

        try
        {
            nint service = Win32.OpenService(manager, name, SERVICE_STOP | Win32.DELETE);
            if (service == 0)
            {
                return Marshal.GetLastPInvokeError();
            }

            try
            {
                // Zaten durmuşsa hata döner, silmeye engel değildir.
                byte* status = stackalloc byte[ServiceStatusSize];
                Win32.ControlService(service, SERVICE_CONTROL_STOP, status);
                return Win32.DeleteService(service) ? Win32.ERROR_SUCCESS : Marshal.GetLastPInvokeError();
            }
            finally
            {
                Win32.CloseServiceHandle(service);
            }
        }
        finally
        {
            Win32.CloseServiceHandle(manager);
        }
    }
}
