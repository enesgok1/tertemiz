using Tertemiz.Core.Platform;

namespace Tertemiz.Tests.Support;

/// <summary>Yönetici yetkisi isteyen test. Yetki yoksa geçmiş sayılmaz, atlandı diye görünür.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class AdminFactAttribute : FactAttribute
{
    public AdminFactAttribute()
    {
        if (!KnownPaths.IsElevated)
        {
            Skip = "Yönetici yetkisi gerekiyor.";
        }
    }
}
