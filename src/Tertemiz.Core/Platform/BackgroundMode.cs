namespace Tertemiz.Core.Platform;

/// <summary>
/// Windows'un "arka plan" kipi: program diski, belleği ve işlemciyi yalnızca başkası kullanmıyorken kullanır.
/// Hatırlatma kontrolü bu kipte çalışır; o sırada açık olan oyun yavaşlamaz.
/// </summary>
public static class BackgroundMode
{
    /// <summary>Kipe girer. Windows izin vermezse yanlış döner, program normal hızda sürer.</summary>
    public static bool Enter() => Win32.SetPriorityClass(Win32.GetCurrentProcess(), Win32.PROCESS_MODE_BACKGROUND_BEGIN);

    public static bool Leave() => Win32.SetPriorityClass(Win32.GetCurrentProcess(), Win32.PROCESS_MODE_BACKGROUND_END);
}
