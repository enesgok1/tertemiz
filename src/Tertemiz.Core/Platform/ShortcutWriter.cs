using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace Tertemiz.Core.Platform;

/// <summary>Kısayol (.lnk) dosyasını Windows'un kendi bileşenine yazdırır. Okumayı <see cref="ShortcutFile"/> yapar.</summary>
internal static class ShortcutWriter
{
    /// <summary>Aynı adlı dosya varsa üzerine yazar; klasör yoksa ya da izin verilmiyorsa yanlış döner.</summary>
    public static bool Write(string link, string target, string description)
    {
        try
        {
            var shortcut = (IShellLink)new ShellLink();
            shortcut.SetPath(target);
            shortcut.SetWorkingDirectory(Path.GetDirectoryName(target) ?? "");
            shortcut.SetDescription(description);
            ((IPersistFile)shortcut).Save(link, fRemember: false);
            return true;
        }
        catch (Exception error) when (error is COMException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    [ComImport]
    [Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink;

    /// <summary>
    /// Windows'un IShellLinkW arayüzü. İşlevler adıyla değil sırasıyla bulunur; kullanılmayanlar yalnızca sıra bozulmasın diye
    /// yazılıdır ve çağrılmaz.
    /// </summary>
    [ComImport]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLink
    {
        void GetPath();

        void GetIDList();

        void SetIDList();

        void GetDescription();

        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);

        void GetWorkingDirectory();

        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string folder);

        void GetArguments();

        void SetArguments();

        void GetHotkey();

        void SetHotkey();

        void GetShowCmd();

        void SetShowCmd();

        void GetIconLocation();

        void SetIconLocation();

        void SetRelativePath();

        void Resolve();

        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
    }
}
