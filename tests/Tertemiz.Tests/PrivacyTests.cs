using System.Reflection;
using System.Runtime.InteropServices;
using Tertemiz.Core.Scanning;

namespace Tertemiz.Tests;

/// <summary>Ayarlar sayfasındaki söz: "İnternete bağlanmaz, hiçbir bilgiyi dışarı göndermez."</summary>
public sealed class PrivacyTests
{
    private static readonly Assembly[] Assemblies = [typeof(Tertemiz.App.App).Assembly, typeof(ScanEngine).Assembly];

    /// <summary>Tek istisna adres yazımını okuyan <c>IPAddress</c>: hosts dosyasını incelerken gerekir, bağlantı kurmaz.</summary>
    [Fact]
    public void Ağ_kitaplığı_kullanılmaz() => Assert.Equal(
        ["System.Net.Primitives"],
        Assemblies.SelectMany(assembly => assembly.GetReferencedAssemblies())
            .Select(reference => reference.Name!)
            .Where(name => name.StartsWith("System.Net", StringComparison.Ordinal))
            .Distinct());

    [Fact]
    public void Windows_ağ_kitaplıkları_çağrılmaz()
    {
        string[] libraries =
        [
            .. Assemblies.SelectMany(assembly => assembly.GetTypes())
                .SelectMany(type => type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                .Select(method => method.GetCustomAttribute<DllImportAttribute>()?.Value)
                .OfType<string>()
                .Select(library => Path.ChangeExtension(library, null).ToLowerInvariant())
                .Distinct(),
        ];
        Assert.Contains("kernel32", libraries);
        Assert.Empty(libraries.Intersect(["ws2_32", "wsock32", "mswsock", "winhttp", "wininet", "urlmon", "httpapi", "dnsapi", "websocket"]));
    }

    /// <summary>Başkasının yazdığı bir paket, güncellemesiyle birlikte ağa çıkmaya başlayabilirdi. Yalnızca .NET'in kendisi kullanılır.</summary>
    [Fact]
    public void Dışarıdan_paket_kullanılmaz() => Assert.All(
        Assemblies.SelectMany(assembly => assembly.GetReferencedAssemblies()).Select(Assembly.Load).Except(Assemblies),
        library => Assert.Contains(@"\shared\Microsoft.", library.Location, StringComparison.OrdinalIgnoreCase));
}
