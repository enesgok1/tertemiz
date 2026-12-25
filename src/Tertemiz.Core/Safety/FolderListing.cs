using System.Buffers;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Tertemiz.Core.Platform;

namespace Tertemiz.Core.Safety;

/// <summary>
/// Tek klasörün içindekileri dosya kimlikleriyle birlikte okur; .NET'in kendi gezgini kimliği vermez. Aynı dosyanın birden çok
/// adı varsa (hard link) hepsinin kimliği aynıdır. Klasör yoksa ya da açılamıyorsa boş gelir.
/// </summary>
internal sealed unsafe class FolderListing : IDisposable
{
    private const int BufferSize = 64 * 1024;

    private readonly SafeFileHandle _folder;
    private readonly byte[] _buffer = ArrayPool<byte>.Shared.Rent(BufferSize);
    private int _current;
    private bool _hasMore;

    public FolderListing(string folder)
    {
        _folder = Win32.CreateFile(
            FileHandle.ToExtendedPath(folder), Win32.FILE_LIST_DIRECTORY, Win32.FILE_SHARE_ALL, 0,
            Win32.OPEN_EXISTING, Win32.FILE_FLAG_BACKUP_SEMANTICS, 0);
        IsMissing = !IsOpen && Marshal.GetLastPInvokeError() is Win32.ERROR_FILE_NOT_FOUND or Win32.ERROR_PATH_NOT_FOUND;
    }

    /// <summary>Klasör açılabildi mi? Açılamadıysa liste boş gelir ama klasör boş olmayabilir.</summary>
    public bool IsOpen => !_folder.IsInvalid;

    /// <summary>Klasör artık yok (gezerken silinmiş olabilir). İzin verilmeyen klasör "yok" sayılmaz.</summary>
    public bool IsMissing { get; }

    public ReadOnlySpan<char> Name =>
        MemoryMarshal.Cast<byte, char>(_buffer.AsSpan(_current + sizeof(Win32.FILE_ID_BOTH_DIR_INFO), (int)Entry.FileNameLength));

    public long Length => Entry.EndOfFile;

    /// <summary>Dosyanın diskte kapladığı yer: sıkıştırılmış dosyada boyutundan küçük, küçük dosyada biraz büyüktür.</summary>
    public long AllocationSize => Entry.AllocationSize;

    public DateTime NewestUtc => DirectoryWalker.NewestTimeUtc(Entry.LastWriteTime, Entry.CreationTime);

    public FileAttributes Attributes => (FileAttributes)Entry.FileAttributes;

    /// <summary>
    /// Başka bir yeri gösteren bağlantı mı (junction, sembolik bağ, klasöre bağlanmış disk)? OneDrive klasörü de işaretlidir ama
    /// içindekiler gerçekten oradadır. Windows, işaretli girişte bu alana işaretin türünü yazar.
    /// </summary>
    public bool IsLink => (Attributes & FileAttributes.ReparsePoint) != 0 && (Entry.EaSize & Win32.REPARSE_TAG_NAME_SURROGATE) != 0;

    /// <summary>Dosyanın o diskteki kimliği. Dosya sistemi vermiyorsa null.</summary>
    public long? FileId => Entry.FileId is 0 or -1 ? null : Entry.FileId;

    private ref readonly Win32.FILE_ID_BOTH_DIR_INFO Entry => ref MemoryMarshal.AsRef<Win32.FILE_ID_BOTH_DIR_INFO>(_buffer.AsSpan(_current));

    /// <summary>Sıradaki dosya ya da alt klasöre geçer. Okuma yarıda kesilirse (sökülen disk) o ana kadar verilenlerle biter.</summary>
    public bool MoveNext()
    {
        do
        {
            if (_hasMore)
            {
                _current += (int)Entry.NextEntryOffset;
            }
            else if (Fill())
            {
                _current = 0;
            }
            else
            {
                return false;
            }

            _hasMore = Entry.NextEntryOffset != 0;
        }
        while (Name is "." or "..");

        return true;
    }

    public void Dispose()
    {
        _folder.Dispose();
        ArrayPool<byte>.Shared.Return(_buffer);
    }

    private bool Fill()
    {
        fixed (byte* pointer = _buffer)
        {
            return !_folder.IsInvalid && Win32.GetFileInformationByHandleEx(_folder, Win32.FileIdBothDirectoryInfo, pointer, BufferSize);
        }
    }
}
