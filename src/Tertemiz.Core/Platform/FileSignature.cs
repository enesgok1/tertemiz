using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace Tertemiz.Core.Platform;

/// <summary>Dosyanın dijital imzasını yerel olarak doğrular. İptal listesi için internete çıkılmaz.</summary>
/// <param name="IsValid">İmza geçerli ve Windows'un güvendiği bir sertifikaya dayanıyor.</param>
/// <param name="Publisher">İmzalayan şirketin adı; imza geçerli değilse null.</param>
public sealed record FileSignature(bool IsValid, string? Publisher)
{
    private static readonly FileSignature None = new(false, null);
    private static readonly Guid GenericVerifyV2 = new("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");

    public static FileSignature Read(string path)
    {
        if (!Verify(path))
        {
            return None;
        }

        try
        {
#pragma warning disable SYSLIB0057 // İmzalı dosyadan sertifika okumanın .NET'te başka yolu yok; imza yukarıda doğrulandı.
            using var certificate = new X509Certificate2(X509Certificate.CreateFromSignedFile(path));
#pragma warning restore SYSLIB0057
            return new FileSignature(true, certificate.GetNameInfo(X509NameType.SimpleName, forIssuer: false));
        }
        catch (CryptographicException)
        {
            return new FileSignature(true, null);
        }
    }

    private static unsafe bool Verify(string path)
    {
        const uint WTD_UI_NONE = 2;
        const uint WTD_REVOKE_NONE = 0;
        const uint WTD_CHOICE_FILE = 1;
        const uint WTD_STATEACTION_VERIFY = 1;
        const uint WTD_STATEACTION_CLOSE = 2;
        const uint WTD_CACHE_ONLY_URL_RETRIEVAL = 0x1000;

        fixed (char* filePath = path)
        {
            var file = new WINTRUST_FILE_INFO { cbStruct = (uint)sizeof(WINTRUST_FILE_INFO), pcwszFilePath = filePath };
            var data = new WINTRUST_DATA
            {
                cbStruct = (uint)sizeof(WINTRUST_DATA),
                dwUIChoice = WTD_UI_NONE,
                fdwRevocationChecks = WTD_REVOKE_NONE,
                dwUnionChoice = WTD_CHOICE_FILE,
                pFile = &file,
                dwStateAction = WTD_STATEACTION_VERIFY,
                dwProvFlags = WTD_CACHE_ONLY_URL_RETRIEVAL,
            };

            const nint NoWindow = -1;
            int result = Win32.WinVerifyTrust(NoWindow, in GenericVerifyV2, &data);
            data.dwStateAction = WTD_STATEACTION_CLOSE;
            _ = Win32.WinVerifyTrust(NoWindow, in GenericVerifyV2, &data);
            return result == 0;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct WINTRUST_FILE_INFO
    {
        public uint cbStruct;
        public char* pcwszFilePath;
        public nint hFile;
        public nint pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct WINTRUST_DATA
    {
        public uint cbStruct;
        public nint pPolicyCallbackData;
        public nint pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public WINTRUST_FILE_INFO* pFile;
        public uint dwStateAction;
        public nint hWVTStateData;
        public nint pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
        public nint pSignatureSettings;
    }
}
