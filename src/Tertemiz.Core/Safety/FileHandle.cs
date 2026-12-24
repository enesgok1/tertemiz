using System.Buffers;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Tertemiz.Core.Platform;

namespace Tertemiz.Core.Safety;

/// <summary>
/// Dosya ve klasörleri açık tutamaç üzerinden siler ya da taşır. Yol önce açılır, tutamaçtan gerçek konumu okunur,
/// izin verilen klasörün içindeyse işlem aynı tutamaçla yapılır. Kontrol ile silme arasında yol değiştirilse bile
/// (bağlantı klasörü oyunu) yanlış dosya etkilenmez.
/// </summary>
internal static unsafe class FileHandle
{
    /// <summary>Bağlantıları (junction, sembolik bağ) izlemeden açar. Başarısızsa <paramref name="error"/> Windows hata kodudur.</summary>
    /// <param name="exclusive">Doğruysa başka bir programın açık tuttuğu dosya açılmaz ("kullanımda" sayılır).</param>
    public static SafeFileHandle? OpenForRemoval(string path, bool exclusive, out int error)
    {
        SafeFileHandle handle = Win32.CreateFile(
            ToExtendedPath(path),
            Win32.DELETE | Win32.FILE_READ_ATTRIBUTES | Win32.FILE_WRITE_ATTRIBUTES,
            exclusive ? Win32.FILE_SHARE_NONE : Win32.FILE_SHARE_ALL,
            0,
            Win32.OPEN_EXISTING,
            Win32.FILE_FLAG_OPEN_REPARSE_POINT | Win32.FILE_FLAG_BACKUP_SEMANTICS,
            0);

        if (handle.IsInvalid)
        {
            error = Marshal.GetLastPInvokeError();
            handle.Dispose();
            return null;
        }

        error = Win32.ERROR_SUCCESS;
        return handle;
    }

    /// <summary>Klasörün bağlantılar çözülmüş gerçek yolu. Klasör yoksa ya da açılamıyorsa null.</summary>
    public static string? ResolveFinalPath(string path)
    {
        using SafeFileHandle handle = Win32.CreateFile(
            ToExtendedPath(path), Win32.FILE_READ_ATTRIBUTES, Win32.FILE_SHARE_ALL, 0,
            Win32.OPEN_EXISTING, Win32.FILE_FLAG_BACKUP_SEMANTICS, 0);
        return handle.IsInvalid ? null : GetFinalPath(handle);
    }

    public static string? GetFinalPath(SafeFileHandle handle)
    {
        char[] buffer = ArrayPool<char>.Shared.Rent(512);
        try
        {
            while (true)
            {
                uint length;
                fixed (char* pointer = buffer)
                {
                    length = Win32.GetFinalPathNameByHandle(handle, pointer, (uint)buffer.Length, 0);
                }

                if (length == 0)
                {
                    return null;
                }

                if (length < buffer.Length)
                {
                    return FromExtendedPath(new string(buffer, 0, (int)length));
                }

                ArrayPool<char>.Shared.Return(buffer);
                buffer = ArrayPool<char>.Shared.Rent((int)length + 1);
            }
        }
        finally
        {
            ArrayPool<char>.Shared.Return(buffer);
        }
    }

    /// <summary>Tutamacın gösterdiği dosyayı ya da boş klasörü siler. Dönen değer Windows hata kodudur (0 = silindi).</summary>
    public static int Delete(SafeFileHandle handle)
    {
        // Çalışan programın dosyası (belleğe yüklü resim) silinmesin diye FORCE_IMAGE_SECTION_CHECK açık.
        uint flags = Win32.FILE_DISPOSITION_FLAG_DELETE
            | Win32.FILE_DISPOSITION_FLAG_POSIX_SEMANTICS
            | Win32.FILE_DISPOSITION_FLAG_FORCE_IMAGE_SECTION_CHECK
            | Win32.FILE_DISPOSITION_FLAG_IGNORE_READONLY_ATTRIBUTE;
        if (Win32.SetFileInformationByHandle(handle, Win32.FileDispositionInfoEx, &flags, sizeof(uint)))
        {
            return Win32.ERROR_SUCCESS;
        }

        int error = Marshal.GetLastPInvokeError();
        if (error is not (Win32.ERROR_INVALID_PARAMETER or Win32.ERROR_NOT_SUPPORTED or Win32.ERROR_INVALID_FUNCTION))
        {
            return error;
        }

        // exFAT/FAT32 gibi dosya sistemleri yeni silme biçimini desteklemez: salt okunur işaretini kaldırıp eski yolla sil.
        var basic = default(Win32.FILE_BASIC_INFO);
        const uint FILE_ATTRIBUTE_READONLY = 0x1;
        const uint FILE_ATTRIBUTE_NORMAL = 0x80;
        if (Win32.GetFileInformationByHandleEx(handle, Win32.FileBasicInfo, &basic, (uint)sizeof(Win32.FILE_BASIC_INFO))
            && (basic.FileAttributes & FILE_ATTRIBUTE_READONLY) != 0)
        {
            uint cleared = basic.FileAttributes & ~FILE_ATTRIBUTE_READONLY;
            basic.FileAttributes = cleared == 0 ? FILE_ATTRIBUTE_NORMAL : cleared;
            Win32.SetFileInformationByHandle(handle, Win32.FileBasicInfo, &basic, (uint)sizeof(Win32.FILE_BASIC_INFO));
        }

        byte delete = 1;
        return Win32.SetFileInformationByHandle(handle, Win32.FileDispositionInfo, &delete, sizeof(byte))
            ? Win32.ERROR_SUCCESS
            : Marshal.GetLastPInvokeError();
    }

    /// <summary>Tutamacın gösterdiği dosya ya da klasörü aynı diskteki yeni yoluna taşır. Hedef varsa üzerine yazmaz.</summary>
    public static int Rename(SafeFileHandle handle, string newPath)
    {
        // FILE_RENAME_INFO: 0 = bayraklar, 8 = kök klasör tutamacı, 16 = ad uzunluğu (bayt), 20 = ad.
        const int NameOffset = 20;
        string target = ToExtendedPath(newPath);
        int nameBytes = target.Length * sizeof(char);
        int size = NameOffset + nameBytes + sizeof(char);
        byte[] buffer = new byte[size];
        fixed (byte* pointer = buffer)
        {
            *(uint*)(pointer + 16) = (uint)nameBytes;
            target.AsSpan().CopyTo(new Span<char>(pointer + NameOffset, target.Length));
            return Win32.SetFileInformationByHandle(handle, Win32.FileRenameInfo, pointer, (uint)size)
                ? Win32.ERROR_SUCCESS
                : Marshal.GetLastPInvokeError();
        }
    }

    /// <summary>
    /// Dosyanın diskte başka bir adı daha var mı (hard link)? Varsa bu ad silinince yer boşalmaz:
    /// uv gibi araçlar önbellekteki dosyayı projelerle böyle paylaşır.
    /// </summary>
    public static bool HasOtherNames(SafeFileHandle handle)
    {
        var info = default(Win32.FILE_STANDARD_INFO);
        return Win32.GetFileInformationByHandleEx(handle, Win32.FileStandardInfo, &info, (uint)sizeof(Win32.FILE_STANDARD_INFO))
            && info.NumberOfLinks > 1;
    }

    /// <summary>Dosyanın diskteki kimliği. Aynı kimlik, iki adın aynı dosya olduğunu (hard link) gösterir.</summary>
    public static (ulong Volume, ulong Low, ulong High)? GetFileId(string path)
    {
        using SafeFileHandle handle = Win32.CreateFile(
            ToExtendedPath(path), Win32.FILE_READ_ATTRIBUTES, Win32.FILE_SHARE_ALL, 0,
            Win32.OPEN_EXISTING, Win32.FILE_FLAG_BACKUP_SEMANTICS, 0);
        var info = default(Win32.FILE_ID_INFO);
        return !handle.IsInvalid
            && Win32.GetFileInformationByHandleEx(handle, Win32.FileIdInfo, &info, (uint)sizeof(Win32.FILE_ID_INFO))
                ? (info.VolumeSerialNumber, info.FileIdLow, info.FileIdHigh)
                : null;
    }

    internal static string ToExtendedPath(string path) =>
        path.StartsWith(@"\\", StringComparison.Ordinal) ? path : @"\\?\" + path;

    private static string FromExtendedPath(string path) =>
        path.StartsWith(@"\\?\", StringComparison.Ordinal) && path.Length > 6 && path[5] == ':' ? path[4..] : path;
}
