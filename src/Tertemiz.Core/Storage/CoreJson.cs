using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Tertemiz.Core.Cleaning;
using Tertemiz.Core.Settings;
using Tertemiz.Core.Space;

namespace Tertemiz.Core.Storage;

/// <summary>
/// Kayıt dosyalarının JSON biçimi. Derleme sırasında üretilir, çalışırken tür keşfi yapılmaz.
/// Zorunlu alanı eksik olan dosya bozuk sayılır; yoksa alan sessizce boş (null) gelirdi.
/// </summary>
[JsonSourceGenerationOptions(
    WriteIndented = true,
    UseStringEnumConverter = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(QuarantineRecord))]
[JsonSerializable(typeof(CleanupHistory))]
[JsonSerializable(typeof(AppSettings))]
[JsonSerializable(typeof(IReadOnlyList<DailyUsage>))]
[JsonSerializable(typeof(IReadOnlyList<PastMap>))]
internal sealed partial class CoreJson : JsonSerializerContext
{
    /// <summary>Türkçe harfler dosyada olduğu gibi okunur (\u011f yerine ğ).</summary>
    /// <remarks>İlk kullanımda kurulur; alan sırasına bağlı kalırsa "Default" henüz boş olabilir.</remarks>
    public static CoreJson Readable =>
        field ??= new(new JsonSerializerOptions(Default.Options) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

    /// <summary>Binlerce satırlık kayıtlar için: aynı biçim, girintisiz.</summary>
    public static CoreJson Compact => field ??= new(new JsonSerializerOptions(Readable.Options) { WriteIndented = false });
}
