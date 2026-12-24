using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Tertemiz.Tests.Support;

/// <summary>
/// Testler, Tertemiz elle açılınca ne görecekse onu görsün. Yedekleme yetkisi açık bir kabuktan başlatılan program,
/// izin verilmeyen klasörleri de okur; "göremiyorum" durumu o zaman hiç denenmemiş olurdu.
/// </summary>
internal static unsafe partial class PlainRights
{
    private const uint TOKEN_ADJUST_PRIVILEGES = 0x20;

    public static void Apply()
    {
        if (!OpenProcessToken(-1, TOKEN_ADJUST_PRIVILEGES, out SafeAccessTokenHandle token))
        {
            return;
        }

        using (token)
        {
            foreach (string name in (string[])["SeBackupPrivilege", "SeRestorePrivilege"])
            {
                var change = new TokenPrivilege { Count = 1 };
                if (LookupPrivilegeValue(null, name, out change.Id))
                {
                    AdjustTokenPrivileges(token, false, &change, 0, 0, 0);
                }
            }
        }
    }

    /// <summary>TOKEN_PRIVILEGES, tek yetkiyle. Attributes sıfırsa yetki kapanır.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct TokenPrivilege
    {
        public uint Count;
        public long Id;
        public uint Attributes;
    }

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenProcessToken(nint process, uint access, out SafeAccessTokenHandle token);

    [LibraryImport("advapi32.dll", EntryPoint = "LookupPrivilegeValueW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool LookupPrivilegeValue(string? system, string name, out long id);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AdjustTokenPrivileges(
        SafeAccessTokenHandle token, [MarshalAs(UnmanagedType.Bool)] bool disableAll, TokenPrivilege* change, uint size, nint previous, nint length);
}
