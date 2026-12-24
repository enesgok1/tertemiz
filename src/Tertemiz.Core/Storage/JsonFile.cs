using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Tertemiz.Core.Storage;

/// <summary>Uygulamanın kendi küçük kayıt dosyaları (ayarlar, geçmiş, karantina kaydı).</summary>
internal static class JsonFile
{
    /// <summary>Dosyayı okur. Yoksa, bozuksa ya da okunamıyorsa null döner; uygulama bunun yüzünden açılmamazlık etmez.</summary>
    public static T? Read<T>(string path, JsonTypeInfo<T> type) where T : class
    {
        try
        {
            using FileStream file = File.OpenRead(path);
            return JsonSerializer.Deserialize(file, type);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    /// <summary>Önce yanına yazıp sonra yerine koyar: yarıda kesilirse eski dosya sağlam kalır.</summary>
    public static void Write<T>(string path, T value, JsonTypeInfo<T> type)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary = path + ".yeni";
        using (FileStream file = File.Create(temporary))
        {
            JsonSerializer.Serialize(file, value, type);
            file.Flush(flushToDisk: true);
        }

        File.Move(temporary, path, overwrite: true);
    }
}
