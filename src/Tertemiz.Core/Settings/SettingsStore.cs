using Tertemiz.Core.Platform;
using Tertemiz.Core.Storage;

namespace Tertemiz.Core.Settings;

/// <summary>Ayarları Tertemiz'in klasöründeki dosyada saklar.</summary>
public sealed class SettingsStore(KnownPaths paths)
{
    private readonly string _path = Path.Combine(paths.AppHome, "ayarlar.json");

    /// <summary>Dosya yoksa ya da bozuksa varsayılan ayarlar döner.</summary>
    public AppSettings Read() => JsonFile.Read(_path, CoreJson.Readable.AppSettings) ?? new AppSettings();

    /// <summary>Yazılamazsa yanlış döner; ayar yine de program kapanana kadar geçerli olur.</summary>
    public bool Write(AppSettings settings)
    {
        try
        {
            JsonFile.Write(_path, settings, CoreJson.Readable.AppSettings);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
