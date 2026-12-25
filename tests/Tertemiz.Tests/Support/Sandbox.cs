using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;

namespace Tertemiz.Tests.Support;

/// <summary>
/// Her test için geçici ve sahte bir bilgisayar. Silme testleri yalnızca burada çalışır,
/// gerçek klasörlere hiçbir test dokunmaz.
/// </summary>
public sealed partial class Sandbox : IDisposable
{
    static Sandbox() => PlainRights.Apply();

    public Sandbox()
    {
        Root = Path.Combine(Path.GetTempPath(), "tertemiz-test", Guid.NewGuid().ToString("N")[..12]);
        Directory.CreateDirectory(Root);
        Paths = KnownPaths.ForSandbox(Root);
        Guard = new PathGuard(Paths);
    }

    public string Root { get; }

    public KnownPaths Paths { get; }

    public PathGuard Guard { get; }

    public static DateTime Now { get; } = DateTime.UtcNow;

    /// <summary>Verilen boyutta dosya oluşturur. <paramref name="ageDays"/> hem oluşturulma hem değiştirilme tarihini geri alır.</summary>
    public static string File(string path, int size = 100, double ageDays = 0)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        byte[] content = new byte[size];
        Array.Fill(content, (byte)'x');
        System.IO.File.WriteAllBytes(path, content);
        if (ageDays > 0)
        {
            Age(path, ageDays);
        }

        return path;
    }

    /// <summary>Diskte yeri ayrılmış ama içi yazılmamış dosya. Büyük boyut isteyen testler diski boşuna yormasın.</summary>
    public static string BigFile(string path, long megabytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var stream = new FileStream(path, FileMode.CreateNew);
        stream.SetLength(megabytes * 1024 * 1024);
        return path;
    }

    public static string TextFile(string path, string text, double ageDays = 0)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        System.IO.File.WriteAllText(path, text);
        if (ageDays > 0)
        {
            Age(path, ageDays);
        }

        return path;
    }

    public static string Folder(string path)
    {
        Directory.CreateDirectory(path);
        return path;
    }

    public static void Age(string path, double days)
    {
        DateTime time = Now.AddDays(-days);
        if (Directory.Exists(path))
        {
            Directory.SetCreationTimeUtc(path, time);
            Directory.SetLastWriteTimeUtc(path, time);
            return;
        }

        System.IO.File.SetCreationTimeUtc(path, time);
        System.IO.File.SetLastWriteTimeUtc(path, time);
    }

    /// <summary>Dosyanın tarihlerini 9999'dan sonrasına alır: Windows kabul eder ama .NET bu tarihi okurken hata verir.</summary>
    public static unsafe string BreakDates(string path)
    {
        using SafeFileHandle handle = System.IO.File.OpenHandle(path, FileMode.Open, FileAccess.Write);
        var basic = new Win32.FILE_BASIC_INFO { CreationTime = long.MaxValue, LastWriteTime = long.MaxValue };
        return Win32.SetFileInformationByHandle(handle, Win32.FileBasicInfo, &basic, (uint)sizeof(Win32.FILE_BASIC_INFO))
            ? path
            : throw new Win32Exception();
    }

    /// <summary>
    /// Klasörü Windows'tan başkasına kapatır; içindeki dosyalar bize "yok" gibi görünür. Bazı programlar kendi klasörünü
    /// böyle korur. Dönen değer kapatılınca klasör yeniden açılır.
    /// </summary>
    public static IDisposable Hide(string folder)
    {
        var security = new DirectorySecurity();
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(new FileSystemAccessRule(
            new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null),
            FileSystemRights.FullControl,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
            PropagationFlags.None,
            AccessControlType.Allow));
        new DirectoryInfo(folder).SetAccessControl(security);
        return new HiddenFolder(folder);
    }

    private sealed class HiddenFolder(string folder) : IDisposable
    {
        /// <summary>İzinler yeniden üst klasörden gelsin; yoksa test klasörü silinemez.</summary>
        public void Dispose()
        {
            var security = new DirectorySecurity();
            security.SetAccessRuleProtection(isProtected: false, preserveInheritance: false);
            new DirectoryInfo(folder).SetAccessControl(security);
        }
    }

    /// <summary>Windows'un kendi bileşeniyle gerçek bir kısayol (.lnk) oluşturur.</summary>
    public static string Shortcut(string link, string target, string arguments = "")
    {
        Directory.CreateDirectory(Path.GetDirectoryName(link)!);
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", throwOnError: true)!)!;
        dynamic shortcut = shell.CreateShortcut(link);
        shortcut.TargetPath = target;
        shortcut.Arguments = arguments;
        shortcut.Save();
        return link;
    }

    /// <summary>Hedefi sonradan silinmiş kısayol. Kısayol, hedef dururken oluşturulur; gerçek hayatta da öyle olur.</summary>
    public static string BrokenShortcut(string link, string target)
    {
        File(target);
        Shortcut(link, target);
        System.IO.File.Delete(target);
        return link;
    }

    /// <summary>Aynı dosyaya ikinci bir ad (hard link) verir.</summary>
    public static void HardLink(string link, string target)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(link)!);
        if (!CreateHardLink(link, target, 0))
        {
            throw new Win32Exception();
        }
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateHardLinkW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreateHardLink(string link, string target, nint security);

    /// <summary>Klasör bağlantısı (junction) oluşturur; yönetici izni gerektirmez.</summary>
    public static void Junction(string link, string target)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(link)!);
        var start = new ProcessStartInfo("cmd.exe")
        {
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (string argument in (string[])["/c", "mklink", "/J", link, target])
        {
            start.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(start)!;
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException("Bağlantı oluşturulamadı: " + process.StandardError.ReadToEnd());
        }
    }

    public void Dispose()
    {
        try
        {
            RemoveTree(new DirectoryInfo(Root));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Test artığı geçici klasörde kalır; testin sonucunu etkilemez.
        }
    }

    /// <summary>Bağlantıların içine girmeden siler: test hatası bağlantının gösterdiği klasörü etkilemesin.</summary>
    private static void RemoveTree(DirectoryInfo folder)
    {
        foreach (FileSystemInfo entry in folder.EnumerateFileSystemInfos())
        {
            entry.Attributes = FileAttributes.Normal;
            if (entry is DirectoryInfo child && child.LinkTarget is null)
            {
                RemoveTree(child);
            }
            else
            {
                entry.Delete();
            }
        }

        folder.Delete();
    }
}
