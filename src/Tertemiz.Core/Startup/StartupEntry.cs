using Microsoft.Win32;

namespace Tertemiz.Core.Startup;

/// <summary>Programın Windows'la birlikte nereden başlatıldığı.</summary>
public enum StartupSource
{
    Registry,
    Folder,
    ScheduledTask,
}

/// <summary>Bilgisayar açılınca kendiliğinden başlayan bir program.</summary>
public sealed record StartupEntry
{
    /// <summary>Girdinin kimliği: kaynağı ve adı.</summary>
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required StartupSource Source { get; init; }

    public string? Command { get; init; }

    /// <summary>Başlatılan program; çözülemiyorsa null.</summary>
    public string? ExecutablePath { get; init; }

    public bool Enabled { get; init; }

    /// <summary>Bütün kullanıcılar için kurulmuş girdiler yalnızca yöneticiyle değiştirilebilir.</summary>
    public bool RequiresAdmin { get; init; }

    /// <summary>Kayıt defterindeki yeri; klasör ve görev girdilerinde null.</summary>
    public RegistryStartupLocation? Location { get; init; }

    /// <summary>Kısayolun ya da görevin tam yolu; kayıt defteri girdilerinde null.</summary>
    public string? ItemPath { get; init; }
}

/// <summary>Kayıt defterindeki bir başlangıç listesi ve onun Görev Yöneticisi'ndeki aç/kapat durumu.</summary>
/// <param name="ApprovedKey">Görev Yöneticisi'nin durumu sakladığı anahtar (StartupApproved).</param>
public sealed record RegistryStartupLocation(RegistryHive Hive, RegistryView View, string RunKey, string ApprovedKey);
