using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace Tertemiz.Tests.Support;

/// <summary>
/// UAC açıkken yönetici olarak açılan programın kimliği: oluşturduğu şeylerin sahibi kullanıcı değil, Yöneticiler grubudur.
/// UAC kapalıyken bu ayrım yoktur; test, bilgisayarın o günkü ayarına kalmasın diye elle kurar.
/// </summary>
internal static unsafe partial class ElevatedUser
{
    public static SafeAccessTokenHandle CreateToken()
    {
        const uint MAXIMUM_ALLOWED = 0x2000000;
        const int SecurityImpersonation = 2;
        const int TokenImpersonation = 2;
        const int TokenOwner = 4;

        using WindowsIdentity own = WindowsIdentity.GetCurrent();
        Check(DuplicateTokenEx(own.AccessToken, MAXIMUM_ALLOWED, 0, SecurityImpersonation, TokenImpersonation, out SafeAccessTokenHandle token));

        var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        byte[] bytes = new byte[admins.BinaryLength];
        admins.GetBinaryForm(bytes, 0);
        fixed (byte* sid = bytes)
        {
            Check(SetTokenInformation(token, TokenOwner, &sid, (uint)sizeof(byte*)));
        }

        return token;
    }

    private static void Check(bool succeeded)
    {
        if (!succeeded)
        {
            throw new Win32Exception();
        }
    }

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DuplicateTokenEx(
        SafeAccessTokenHandle source, uint access, nint attributes, int level, int type, out SafeAccessTokenHandle copy);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetTokenInformation(SafeAccessTokenHandle token, int kind, void* value, uint length);
}
