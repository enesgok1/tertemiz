using Tertemiz.Core.Text;

namespace Tertemiz.Core.Safety;

/// <summary>
/// Oyun koruma yazılımlarının hizmet, sürücü ve klasör adları. Bozulurlarsa oyun açılmaz; üstelik bu uygulama ceza
/// atlatma aracı değildir. O yüzden dosyası eksik görünse bile önerilmezler.
/// </summary>
internal static class AntiCheat
{
    /// <summary>Sadeleştirilmiş adların başlangıçları.</summary>
    private static readonly string[] Prefixes =
    [
        "easyanticheat", "eaanticheat", "battleye", "beservice", "bedaisy", "vgc", "vgk", "riotvanguard", "faceit", "esportal",
        "punkbuster", "pnkbstr", "mhyprot", "hoyokprotect", "xhunter", "xigncode", "npptnt", "npggsvc", "gameguard", "nprotect",
        "acebase", "aceguard", "anticheatexpert", "tesafe", "sguard", "equ8", "zakynthos", "ricochet", "nethunter", "gamersclub",
    ];

    public static bool Contains(string name)
    {
        string compact = TextFold.Compact(name);
        return Array.Exists(Prefixes, prefix => compact.StartsWith(prefix, StringComparison.Ordinal));
    }
}
