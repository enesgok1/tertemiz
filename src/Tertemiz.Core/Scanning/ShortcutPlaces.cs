using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;

namespace Tertemiz.Core.Scanning;

/// <summary>Masaüstünde ya da Başlat menüsünde duran bir dosya.</summary>
/// <param name="Root">Bulunduğu yer (masaüstü, Başlat menüsü).</param>
/// <param name="IsShared">Bütün kullanıcıların ortak klasöründe: kaldırmak yönetici izni ister.</param>
internal sealed record ShortcutFileEntry(WalkEntry File, string Root, bool IsShared)
{
    public bool HasExtension(string extension) => File.Name.EndsWith(extension, StringComparison.OrdinalIgnoreCase);
}

/// <summary>Kısayolların durduğu yerler: kullanıcının ve ortak masaüstü ile Başlat menüsü.</summary>
internal static class ShortcutPlaces
{
    public static IEnumerable<ShortcutFileEntry> Files(KnownPaths paths)
    {
        (string Root, IEnumerable<WalkEntry> Files, bool IsShared)[] places =
        [
            (paths.Desktop, DirectoryWalker.List(paths.Desktop), false),
            (paths.StartMenu, DirectoryWalker.Walk(paths.StartMenu), false),
            (paths.PublicDesktop, DirectoryWalker.List(paths.PublicDesktop), true),
            (paths.CommonStartMenu, DirectoryWalker.Walk(paths.CommonStartMenu), true),
        ];
        return
            from place in places
            from file in place.Files
            where !file.IsDirectory && !file.IsCloudOnly
            select new ShortcutFileEntry(file, place.Root, place.IsShared);
    }
}
