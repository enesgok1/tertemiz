using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;

namespace Tertemiz.Core.Platform;

/// <summary>Bir dosyanın Geri Dönüşüm Kutusu'na sığıp sığmayacağı.</summary>
public enum RecycleBinFit
{
    Fits,

    /// <summary>Dosya kutunun azami boyutundan büyük: Windows onu kalıcı silerdi.</summary>
    TooLarge,

    /// <summary>Bu diskte kutu kapalı: silinen her şey kalıcı gider.</summary>
    Disabled,
}

/// <summary>Windows Geri Dönüşüm Kutusu.</summary>
public static unsafe class RecycleBin
{
    /// <summary>Bütün disklerdeki kutunun toplam boyutu ve öğe sayısı.</summary>
    public static (long Bytes, long Items) Measure()
    {
        var info = new Win32.SHQUERYRBINFO { cbSize = (uint)sizeof(Win32.SHQUERYRBINFO) };
        return Win32.SHQueryRecycleBin(null, ref info) == 0 ? (info.i64Size, info.i64NumItems) : (0, 0);
    }

    /// <summary>Kutuyu boşaltır. Başarılıysa ya da zaten boşsa doğru döner.</summary>
    public static bool Empty()
    {
        const uint NoConfirmation = 1;
        const uint NoProgress = 2;
        const uint NoSound = 4;
        const int AlreadyEmpty = unchecked((int)0x8000FFFF);
        int result = Win32.SHEmptyRecycleBin(0, null, NoConfirmation | NoProgress | NoSound);
        return result is 0 or AlreadyEmpty;
    }

    /// <summary>
    /// Kutuya sığmayan dosyayı Windows sormadan kalıcı siler. "Geri alabilirsin" sözü tutulsun diye önceden bakılır.
    /// </summary>
    public static RecycleBinFit CheckFit(string path, long size)
    {
        // USB bellek gibi takılıp çıkarılan disklerde kutu yoktur.
        if (Path.GetPathRoot(path) is not { Length: 3 } root || new DriveInfo(root).DriveType != DriveType.Fixed)
        {
            return RecycleBinFit.Disabled;
        }

        const int VolumeNameLength = 60;
        char* volume = stackalloc char[VolumeNameLength];
        if (!Win32.GetVolumeNameForVolumeMountPoint(root, volume, VolumeNameLength))
        {
            return RecycleBinFit.Disabled;
        }

        // "\\?\Volume{GUID}\" → "{GUID}"
        string name = new(volume);
        int open = name.IndexOf('{', StringComparison.Ordinal);
        int close = name.IndexOf('}', StringComparison.Ordinal);
        if (open < 0 || close < open)
        {
            return RecycleBinFit.Disabled;
        }

        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\BitBucket\Volume\" + name[open..(close + 1)]);
            if (key?.GetValue("NukeOnDelete") is 1)
            {
                return RecycleBinFit.Disabled;
            }

            // Kayıt yoksa kutu bu diskte henüz ayarlanmamış: Windows diskin yaklaşık %5'ini ayırır.
            long capacity = key?.GetValue("MaxCapacity") is int megabytes
                ? megabytes * 1024L * 1024L
                : new DriveInfo(root).TotalSize / 20;
            return size <= capacity ? RecycleBinFit.Fits : RecycleBinFit.TooLarge;
        }
        catch (Exception error) when (error is SecurityException or UnauthorizedAccessException or IOException)
        {
            return RecycleBinFit.Disabled;
        }
    }

    /// <summary>Dosya ya da klasörü kutuya gönderir. Dönen değer 0 ise gönderildi.</summary>
    internal static int Send(string path)
    {
        const uint FO_DELETE = 3;
        const ushort FOF_SILENT = 0x0004;
        const ushort FOF_NOCONFIRMATION = 0x0010;
        const ushort FOF_ALLOWUNDO = 0x0040;
        const ushort FOF_NOERRORUI = 0x0400;
        const ushort FOF_WANTNUKEWARNING = 0x4000;

        // Yol listesi iki boş karakterle biter.
        fixed (char* from = path + "\0\0")
        {
            var operation = new Win32.SHFILEOPSTRUCTW
            {
                wFunc = FO_DELETE,
                pFrom = from,
                fFlags = FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI | FOF_WANTNUKEWARNING,
            };
            int result = Win32.SHFileOperation(ref operation);
            const int Cancelled = 1223;
            return result != 0 ? result : operation.fAnyOperationsAborted != 0 ? Cancelled : 0;
        }
    }
}
