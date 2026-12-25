using System.ComponentModel;
using System.Diagnostics;
using Microsoft.Win32;
using Tertemiz.Core.Platform;

namespace Tertemiz.Core.Space;

/// <summary>Hazırda bekletme: bilgisayar kapanırken belleği diske yazar. Hızlı başlatma da bu dosyayı kullanır.</summary>
/// <param name="FileBytes">Dosyanın boyutu, yoksa sıfır. Hazırda bekletme kapalıyken de kalmış olabilir.</param>
public sealed record Hibernation(bool IsOn, long FileBytes)
{
    private const string PowerKey = @"SYSTEM\CurrentControlSet\Control\Power";

    private static readonly TimeSpan s_patience = TimeSpan.FromMinutes(1);

    public static Hibernation Read(KnownPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var file = new FileInfo(Path.Join(paths.SystemDrive, "\\", "hiberfil.sys"));
        bool isOn = RegistryText.Number(RegistryHive.LocalMachine, PowerKey, "HibernateEnabled") != 0;
        return new Hibernation(isOn && file.Exists, file.Exists ? file.Length : 0);
    }

    /// <summary>Hazırda bekletmeyi kapatır, dosyasını Windows'a sildirir. Yönetici ister.</summary>
    /// <returns>Komutun sözü değil, sonrasında okunan gerçek durum.</returns>
    public static Task<Hibernation> TurnOffAsync(KnownPaths paths) => TurnOffAsync(() => Read(paths), SetAsync);

    /// <summary>Hazırda bekletmeyi yeniden açar. Yönetici ister.</summary>
    public static async Task<Hibernation> TurnOnAsync(KnownPaths paths)
    {
        await SetAsync(true).ConfigureAwait(false);
        return Read(paths);
    }

    internal static async Task<Hibernation> TurnOffAsync(Func<Hibernation> read, Func<bool, Task> set)
    {
        await set(false).ConfigureAwait(false);
        Hibernation after = read();
        if (after is { IsOn: false, FileBytes: > 0 })
        {
            // Kayıt defterinden kapatılmışsa Windows dosyayı sahiplenmez ve kapatma komutu onu silmez. Bir kez açılınca sahiplenir.
            await set(true).ConfigureAwait(false);
            await set(false).ConfigureAwait(false);
            after = read();
        }

        return after;
    }

    private static async Task SetAsync(bool isOn)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "powercfg.exe"))
        {
            CreateNoWindow = true,
            ArgumentList = { "/hibernate", isOn ? "on" : "off" },
        };
        try
        {
            using Process? process = Process.Start(start);
            if (process is not null)
            {
                await process.WaitForExitAsync().WaitAsync(s_patience).ConfigureAwait(false);
            }
        }
        catch (Exception error) when (error is Win32Exception or TimeoutException)
        {
            Trace.TraceError($"Hazırda bekletme ayarlanamadı: {error}");
        }
    }
}
