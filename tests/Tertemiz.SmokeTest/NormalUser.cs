using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace Tertemiz.SmokeTest;

/// <summary>
/// Şimdiki kullanıcının yönetici yetkisi alınmış kimliği. UAC kapalıysa açılan her program yönetici olur; sıradan bir
/// kullanıcının ne göreceği ancak bu kimlikle denenebilir.
/// </summary>
internal static unsafe partial class NormalUser
{
    public static SafeAccessTokenHandle CreateToken()
    {
        const uint SAFER_SCOPEID_USER = 2;
        const uint SAFER_LEVELID_NORMALUSER = 0x20000;
        const uint SAFER_LEVEL_OPEN = 1;

        Check(SaferCreateLevel(SAFER_SCOPEID_USER, SAFER_LEVELID_NORMALUSER, SAFER_LEVEL_OPEN, out nint level, 0));
        try
        {
            Check(SaferComputeTokenFromLevel(level, 0, out SafeAccessTokenHandle token, 0, 0));
            LowerIntegrity(token);
            return token;
        }
        finally
        {
            SaferCloseLevel(level);
        }
    }

    /// <summary>Yetkisi alınan kimlik hâlâ yöneticinin yüksek güven düzeyini taşır; sıradan programlarınkine indirilir.</summary>
    private static void LowerIntegrity(SafeAccessTokenHandle token)
    {
        const int TokenIntegrityLevel = 25;
        const uint SE_GROUP_INTEGRITY = 0x20;

        var medium = new SecurityIdentifier(WellKnownSidType.WinMediumLabelSid, null);
        byte[] bytes = new byte[medium.BinaryLength];
        medium.GetBinaryForm(bytes, 0);
        fixed (byte* sid = bytes)
        {
            var label = new TOKEN_MANDATORY_LABEL { Sid = sid, Attributes = SE_GROUP_INTEGRITY };
            Check(SetTokenInformation(token, TokenIntegrityLevel, &label, (uint)(sizeof(TOKEN_MANDATORY_LABEL) + bytes.Length)));
        }
    }

    private static void Check(bool succeeded)
    {
        if (!succeeded)
        {
            throw new Win32Exception();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TOKEN_MANDATORY_LABEL
    {
        public byte* Sid;
        public uint Attributes;
    }

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SaferCreateLevel(uint scope, uint level, uint flags, out nint handle, nint reserved);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SaferComputeTokenFromLevel(nint level, nint source, out SafeAccessTokenHandle token, uint flags, nint reserved);

    [LibraryImport("advapi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SaferCloseLevel(nint level);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetTokenInformation(SafeAccessTokenHandle token, int kind, void* value, uint length);
}
