using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;

namespace Tertemiz.Core.Space;

/// <summary>
/// Windows'un kendi tuttuğu ve kendi araçlarıyla geri alınabilen yerler. Tertemiz bu dosyaları silmez: Windows'un ilgili
/// ekranını açar ya da Windows'un kendi komutunu çalıştırır.
/// </summary>
/// <param name="OldWindows">Önceki sürüm ve güncelleme kurulumundan kalanların boyutu.</param>
/// <param name="RestorePoints">Geri yükleme noktalarının kapladığı yer. Windows yalnızca yöneticiye söyler; bilinmiyorsa null.</param>
public sealed record WindowsSpace(long OldWindows, Hibernation Hibernation, long? RestorePoints)
{
    private static readonly string[] s_oldWindows =
        ["Windows.old", "$Windows.~BT", "$Windows.~WS", "$GetCurrent", "$SysReset", "$WinREAgent"];

    public static WindowsSpace Read(KnownPaths paths, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(paths);
        return new WindowsSpace(
            s_oldWindows.Sum(name => DirectoryWalker.Measure(Path.Join(paths.SystemDrive, "\\", name), cancellation).Bytes),
            Hibernation.Read(paths),
            KnownPaths.IsElevated
                ? WindowsManagement.Query(@"root\cimv2", "SELECT UsedSpace FROM Win32_ShadowStorage")?.Sum(row => row.Number("UsedSpace") ?? 0)
                : null);
    }
}
