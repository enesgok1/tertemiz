using Tertemiz.Core.Safety;

namespace Tertemiz.Core.Programs;

public enum AppKind
{
    Program,
    Game,

    /// <summary>Başlat menüsünde kısayolu olmayan yardımcı parça (çalışma zamanı, sürücü, kitaplık).</summary>
    Component,
}

/// <summary>Programlar sayfasındaki bir satır: kurulu program, oyun ya da yardımcı parça.</summary>
public sealed record InstalledApp
{
    /// <summary>Okumalar arasında değişmeyen kimlik.</summary>
    public required string Id { get; init; }

    public required string Name { get; init; }

    public string? Publisher { get; init; }

    public required AppKind Kind { get; init; }

    /// <summary>Yalnızca bu programa ait olduğu bilinen klasör.</summary>
    public string? Folder { get; init; }

    /// <summary>Diskteki yeri; bilinmiyorsa null.</summary>
    public long? Size { get; init; }

    /// <summary>Boyut ölçülemedi: kurulumun Windows'a bildirdiği değer yazılıyor ya da bazı klasörler okunamadı.</summary>
    public bool IsSizeEstimated { get; init; }

    /// <summary>En son çalıştığı zaman; bilinmiyorsa null. "Hiç çalışmadı" demek değildir.</summary>
    public DateTime? LastRun { get; init; }

    /// <summary>Klasöründeki program dosyalarının adları: kaldırıldıktan sonra geride kalanı tanımak için.</summary>
    public IReadOnlyList<string> ProgramNames { get; init; } = [];

    public required AppRemoval Removal { get; init; }

    /// <summary>Kaldırmak için neyin açılacağı.</summary>
    public required UninstallStart Uninstall { get; init; }

    /// <summary>Oyun koruma yazılımı: kaldırılırsa onu isteyen oyunlar açılmaz.</summary>
    public bool IsAntiCheat => AntiCheat.Contains(Name);
}

/// <summary>Kurulu programların listesi.</summary>
/// <param name="KnowsRuns">Son çalışma zamanları okunabildi mi? Okunması için yönetici izni gerekir.</param>
public sealed record AppList(IReadOnlyList<InstalledApp> Apps, bool KnowsRuns)
{
    public static AppList Empty { get; } = new([], KnowsRuns: true);
}
