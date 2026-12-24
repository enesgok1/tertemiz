namespace Tertemiz.Core.Platform;

/// <summary>Bir yolun yerinde durup durmadığı.</summary>
public enum Presence
{
    /// <summary>Ağ yolu, takılı olmayan disk ya da çözülememiş ad: "yok" denemez.</summary>
    Unknown,
    Exists,
    Missing,
}

/// <summary>Yolun varlığını ağa çıkmadan yoklar.</summary>
public static class LocalFile
{
    public static Presence Check(string? path)
    {
        // C:\... biçiminde olmayan (ağ yolu, göreli yol, %çözülmemiş%) hiçbir şeye bakılmaz.
        if (path is not [(>= 'a' and <= 'z') or (>= 'A' and <= 'Z'), ':', '\\', _, ..] || path.Contains('%', StringComparison.Ordinal))
        {
            return Presence.Unknown;
        }

        if (new DriveInfo(path[..1]) is not { DriveType: DriveType.Fixed, IsReady: true })
        {
            return Presence.Unknown;
        }

        return Path.Exists(path) ? Presence.Exists : Presence.Missing;
    }
}
