using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Tertemiz.Core.Platform;

/// <summary>Windows API çağrıları. Adlar Microsoft belgelerindekiyle aynı.</summary>
internal static unsafe partial class Win32
{
    internal const uint DELETE = 0x0001_0000;
    internal const uint FILE_LIST_DIRECTORY = 0x0001;
    internal const uint FILE_READ_ATTRIBUTES = 0x0080;
    internal const uint FILE_WRITE_ATTRIBUTES = 0x0100;

    internal const uint FILE_SHARE_NONE = 0;
    internal const uint FILE_SHARE_ALL = 7;
    internal const uint OPEN_EXISTING = 3;
    internal const uint FILE_FLAG_BACKUP_SEMANTICS = 0x0200_0000;
    internal const uint FILE_FLAG_OPEN_REPARSE_POINT = 0x0020_0000;
    internal const uint REPARSE_TAG_NAME_SURROGATE = 0x2000_0000;
    internal const uint INVALID_FILE_SIZE = 0xFFFF_FFFF;

    internal const int ERROR_SUCCESS = 0;
    internal const int ERROR_INVALID_FUNCTION = 1;
    internal const int ERROR_FILE_NOT_FOUND = 2;
    internal const int ERROR_PATH_NOT_FOUND = 3;
    internal const int ERROR_NOT_SAME_DEVICE = 17;
    internal const int ERROR_SHARING_VIOLATION = 32;
    internal const int ERROR_LOCK_VIOLATION = 33;
    internal const int ERROR_NOT_SUPPORTED = 50;
    internal const int ERROR_INVALID_PARAMETER = 87;
    internal const int ERROR_DIR_NOT_EMPTY = 145;
    internal const int ERROR_ALREADY_EXISTS = 183;
    internal const int ERROR_SERVICE_DOES_NOT_EXIST = 1060;
    internal const int ERROR_SERVICE_MARKED_FOR_DELETE = 1072;
    internal const int ERROR_CANCELLED = 1223;
    internal const int ERROR_USER_MAPPED_FILE = 1224;

    internal const int FileBasicInfo = 0;
    internal const int FileStandardInfo = 1;
    internal const int FileRenameInfo = 3;
    internal const int FileDispositionInfo = 4;
    internal const int FileIdBothDirectoryInfo = 10;
    internal const int FileIdInfo = 18;
    internal const int FileDispositionInfoEx = 21;

    internal const uint FILE_DISPOSITION_FLAG_DELETE = 0x01;
    internal const uint FILE_DISPOSITION_FLAG_POSIX_SEMANTICS = 0x02;
    internal const uint FILE_DISPOSITION_FLAG_FORCE_IMAGE_SECTION_CHECK = 0x04;
    internal const uint FILE_DISPOSITION_FLAG_IGNORE_READONLY_ATTRIBUTE = 0x10;

    internal const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    internal const int ProcessIoPriority = 33;

    internal const int SystemProcessInformation = 5;
    internal const int SystemCodeIntegrityInformation = 103;
    internal const int STATUS_INFO_LENGTH_MISMATCH = unchecked((int)0xC000_0004);

    internal const uint CODEINTEGRITY_OPTION_ENABLED = 0x001;
    internal const uint CODEINTEGRITY_OPTION_TESTSIGN = 0x002;
    internal const uint CODEINTEGRITY_OPTION_HVCI_KMCI_ENABLED = 0x400;

    internal const int TokenElevationType = 18;
    internal const int TokenElevationTypeDefault = 1;

    internal const uint WSC_SECURITY_PROVIDER_FIREWALL = 1;
    internal const uint WSC_SECURITY_PROVIDER_ANTIVIRUS = 4;

    [StructLayout(LayoutKind.Sequential)]
    internal struct FILE_BASIC_INFO
    {
        public long CreationTime;
        public long LastAccessTime;
        public long LastWriteTime;
        public long ChangeTime;
        public uint FileAttributes;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct FILE_STANDARD_INFO
    {
        public long AllocationSize;
        public long EndOfFile;
        public uint NumberOfLinks;
        public byte DeletePending;
        public byte Directory;
    }

    /// <summary>Klasördeki bir giriş. Adı bu yapının hemen ardından gelir.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct FILE_ID_BOTH_DIR_INFO
    {
        public uint NextEntryOffset;
        public uint FileIndex;
        public long CreationTime;
        public long LastAccessTime;
        public long LastWriteTime;
        public long ChangeTime;
        public long EndOfFile;
        public long AllocationSize;
        public uint FileAttributes;
        public uint FileNameLength;
        public uint EaSize;
        public sbyte ShortNameLength;
        public fixed char ShortName[12];
        public long FileId;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct FILE_ID_INFO
    {
        public ulong VolumeSerialNumber;
        public ulong FileIdLow;
        public ulong FileIdHigh;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct SHQUERYRBINFO
    {
        public uint cbSize;
        public long i64Size;
        public long i64NumItems;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct SHFILEOPSTRUCTW
    {
        public nint hwnd;
        public uint wFunc;
        public char* pFrom;
        public char* pTo;
        public ushort fFlags;
        public int fAnyOperationsAborted;
        public nint hNameMappings;
        public char* lpszProgressTitle;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct SYSTEM_CODEINTEGRITY_INFORMATION
    {
        public uint Length;
        public uint CodeIntegrityOptions;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct UNICODE_STRING
    {
        public ushort Length;
        public ushort MaximumLength;
        public char* Buffer;
    }

    /// <summary>İşlem listesinin bir satırı. Yalnızca okunan alanlara kadar tanımlı; sonraki satır NextEntryOffset ile bulunur.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct SYSTEM_PROCESS_INFORMATION
    {
        public uint NextEntryOffset;
        public uint NumberOfThreads;
        public long WorkingSetPrivateSize;
        public uint HardFaultCount;
        public uint NumberOfThreadsHighWatermark;
        public ulong CycleTime;
        public long CreateTime;
        public long UserTime;
        public long KernelTime;
        public UNICODE_STRING ImageName;
        public int BasePriority;
        public nint UniqueProcessId;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateFileW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    internal static partial SafeFileHandle CreateFile(
        string fileName, uint desiredAccess, uint shareMode, nint securityAttributes,
        uint creationDisposition, uint flagsAndAttributes, nint templateFile);

    [LibraryImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW", SetLastError = true)]
    internal static partial uint GetFinalPathNameByHandle(SafeFileHandle file, char* buffer, uint bufferLength, uint flags);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetFileInformationByHandle(SafeFileHandle file, int infoClass, void* info, uint size);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetFileInformationByHandleEx(SafeFileHandle file, int infoClass, void* info, uint size);

    [LibraryImport("kernel32.dll", EntryPoint = "GetCompressedFileSizeW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    internal static partial uint GetCompressedFileSize(string fileName, out uint high);

    [LibraryImport("kernel32.dll", EntryPoint = "GetVolumeNameForVolumeMountPointW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetVolumeNameForVolumeMountPoint(string mountPoint, char* volumeName, uint bufferLength);

    [LibraryImport("kernel32.dll", EntryPoint = "QueryDosDeviceW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    internal static partial uint QueryDosDevice(string deviceName, char* targetPath, uint maxLength);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint processId);

    [LibraryImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool QueryFullProcessImageName(SafeProcessHandle process, uint flags, char* name, ref uint size);

    [LibraryImport("ntdll.dll")]
    internal static partial int NtQuerySystemInformation(int infoClass, void* info, uint length, out uint returnLength);

    [LibraryImport("ntdll.dll")]
    internal static partial int NtSetInformationProcess(SafeProcessHandle process, int infoClass, in int value, int length);

    [LibraryImport("shell32.dll")]
    internal static partial int SHGetKnownFolderPath(in Guid folderId, uint flags, nint token, out nint path);

    [LibraryImport("shell32.dll", EntryPoint = "SHQueryRecycleBinW", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int SHQueryRecycleBin(string? rootPath, ref SHQUERYRBINFO info);

    [LibraryImport("shell32.dll", EntryPoint = "SHEmptyRecycleBinW", StringMarshalling = StringMarshalling.Utf16)]
    internal static partial int SHEmptyRecycleBin(nint window, string? rootPath, uint flags);

    [LibraryImport("shell32.dll", EntryPoint = "SHFileOperationW")]
    internal static partial int SHFileOperation(ref SHFILEOPSTRUCTW operation);

    [LibraryImport("wscapi.dll")]
    internal static partial int WscGetSecurityProviderHealth(uint providers, out int health);

    [LibraryImport("wintrust.dll")]
    internal static partial int WinVerifyTrust(nint window, in Guid action, void* data);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetTokenInformation(SafeAccessTokenHandle token, int infoClass, void* info, uint length, out uint returnLength);

    [LibraryImport("advapi32.dll", EntryPoint = "OpenSCManagerW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    internal static partial nint OpenSCManager(string? machine, string? database, uint access);

    [LibraryImport("advapi32.dll", EntryPoint = "OpenServiceW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    internal static partial nint OpenService(nint manager, string serviceName, uint access);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool ControlService(nint service, uint control, void* status);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool DeleteService(nint service);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool CloseServiceHandle(nint handle);
}
