using System.Security.AccessControl;
using System.Security.Principal;

namespace Tertemiz.Core.Cleaning;

/// <summary>
/// Yalnızca yöneticilerin yazabildiği klasör. Yönetici yetkisiyle karantinaya alınanlar burada durur: herkesin yazabildiği
/// bir yerde dursaydı, zararlı bir program karantina kaydını değiştirip Tertemiz'e sistem klasörlerine dosya koydurabilirdi.
/// </summary>
internal static class AdminFolder
{
    private static readonly SecurityIdentifier Administrators = new(WellKnownSidType.BuiltinAdministratorsSid, null);
    private static readonly SecurityIdentifier LocalSystem = new(WellKnownSidType.LocalSystemSid, null);

    /// <summary>Klasörü oluşturur. Önceden başka biri açmışsa içindekilere güvenilmez, klasör kenara alınır.</summary>
    public static void Ensure(string path)
    {
        if (Directory.Exists(path) && !IsTrusted(path))
        {
            Directory.Move(path, $"{path}-{Guid.NewGuid():N}");
        }

        new DirectoryInfo(path).Create(CreateSecurity());
        if (!IsTrusted(path))
        {
            throw new UnauthorizedAccessException("Karantina klasörünün sahibi yönetici değil.");
        }
    }

    /// <summary>Sahibi yönetici ya da Windows olan, bağlantı olmayan klasör. Sorulamıyorsa güvenilmez.</summary>
    public static bool IsTrusted(string path)
    {
        try
        {
            var folder = new DirectoryInfo(path);
            if ((folder.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                return false;
            }

            IdentityReference? owner = folder.GetAccessControl(AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier));
            return Administrators.Equals(owner) || LocalSystem.Equals(owner);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static DirectorySecurity CreateSecurity()
    {
        var security = new DirectorySecurity();
        security.SetOwner(Administrators);
        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        Allow(security, Administrators, FileSystemRights.FullControl);
        Allow(security, LocalSystem, FileSystemRights.FullControl);

        // Kullanıcı kendi karantinasını yetki yükseltmeden de görebilsin, ama değiştiremesin.
        using WindowsIdentity user = WindowsIdentity.GetCurrent();
        Allow(security, user.User!, FileSystemRights.ReadAndExecute);
        return security;
    }

    private static void Allow(DirectorySecurity security, SecurityIdentifier who, FileSystemRights rights) =>
        security.AddAccessRule(new FileSystemAccessRule(
            who, rights, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
}
