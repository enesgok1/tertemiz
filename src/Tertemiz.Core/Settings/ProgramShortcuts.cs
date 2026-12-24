using Tertemiz.Core.Platform;

namespace Tertemiz.Core.Settings;

/// <summary>Tertemiz'in kısayolunun konabileceği yer.</summary>
public enum ShortcutPlace
{
    Desktop,
    StartMenu,
}

/// <summary>
/// Tertemiz'in masaüstündeki ve Başlat menüsündeki kısayolları. Yalnızca Tertemiz'i açan kısayola dokunur: aynı adı taşıyan
/// başka bir dosya ne ezilir ne silinir.
/// </summary>
public sealed class ProgramShortcuts(KnownPaths paths, string programPath)
{
    /// <summary>Kısayolun durduğu yerler.</summary>
    public IReadOnlyList<ShortcutPlace> Read() =>
        [.. Enum.GetValues<ShortcutPlace>().Where(place => TargetOf(LinkPath(place)) is not null)];

    /// <summary>Kısayolu ekler ya da kaldırır. Yapılamadıysa yanlış döner, yerinde duran neyse öyle kalır.</summary>
    public bool Set(ShortcutPlace place, bool wanted)
    {
        string link = LinkPath(place);
        bool isOurs = TargetOf(link) is not null;
        if (wanted)
        {
            return (isOurs || LocalFile.Check(link) == Presence.Missing) && Write(link);
        }

        try
        {
            if (isOurs)
            {
                File.Delete(link);
            }

            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Program başka klasöre taşındıysa kısayolları yeni yerine çevirir. Eski yerinde duran bir kopyayı açan kısayol değişmez.</summary>
    public void Repair()
    {
        foreach (ShortcutPlace place in Enum.GetValues<ShortcutPlace>())
        {
            string link = LinkPath(place);
            if (TargetOf(link) is { } target && LocalFile.Check(target) == Presence.Missing)
            {
                Write(link);
            }
        }
    }

    private bool Write(string link) => ShortcutWriter.Write(link, programPath, "Gereksiz dosyaları ve kalıntıları bulur, sen onaylayınca siler.");

    /// <summary>Kısayol Tertemiz'i açıyorsa hedefi; yoksa, okunamıyorsa ya da başka bir şeyi açıyorsa null.</summary>
    private string? TargetOf(string link) =>
        ShortcutFile.Read(link)?.Target is { } target && (IsNamed(target, "Tertemiz.exe") || IsNamed(target, Path.GetFileName(programPath)))
            ? target
            : null;

    private static bool IsNamed(string path, string name) => Path.GetFileName(path).Equals(name, StringComparison.OrdinalIgnoreCase);

    private string LinkPath(ShortcutPlace place) => Path.Combine(
        place == ShortcutPlace.Desktop ? paths.Desktop : Path.Combine(paths.StartMenu, "Programs"), "Tertemiz.lnk");
}
