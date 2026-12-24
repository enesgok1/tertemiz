using System.Globalization;
using System.Runtime.InteropServices;

namespace Tertemiz.Core.Platform;

/// <summary>
/// Windows'un yönetim bilgilerini (WMI) okur: Defender'ın yakaladıkları, disklerin sağlığı. Yalnızca bu bilgisayara sorulur,
/// hiçbir şeyi değiştirmez.
/// </summary>
internal static class WindowsManagement
{
    /// <summary>Sorgunun sonuçları. Windows bu bilgiyi vermiyorsa null; "hiç yok" ile karışmasın diye boş liste dönmez.</summary>
    public static IReadOnlyList<ManagementRow>? Query(string scope, string query)
    {
        try
        {
            Type type = Type.GetTypeFromProgID("WbemScripting.SWbemLocator", throwOnError: true)!;
            dynamic locator = Activator.CreateInstance(type)!;
            dynamic service = locator.ConnectServer(".", scope);
            var rows = new List<ManagementRow>();
            foreach (dynamic? item in service.ExecQuery(query))
            {
                // Windows sorguyu reddederse ya da yarıda bırakırsa .NET hata vermez, boş öğe döner.
                if (item is null)
                {
                    return null;
                }

                var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
                foreach (dynamic property in item.Properties_)
                {
                    values[(string)property.Name] = (object?)property.Value;
                }

                rows.Add(new ManagementRow(values));
            }

            return rows;
        }
        catch (Exception error) when (error is COMException or UnauthorizedAccessException or IOException or InvalidCastException or ArgumentException)
        {
            return null;
        }
    }
}

/// <summary>Bir sorgu sonucunun alanları. Olmayan ya da beklenen türde gelmeyen alan null döner.</summary>
internal sealed class ManagementRow(IReadOnlyDictionary<string, object?> values)
{
    public string? Text(string name) => values.GetValueOrDefault(name) as string;

    public bool? Flag(string name) => values.GetValueOrDefault(name) as bool?;

    public long? Number(string name) => ToNumber(values.GetValueOrDefault(name));

    public IReadOnlyList<string> Texts(string name) => [.. Items(name).OfType<string>()];

    public IReadOnlyList<long> Numbers(string name) => [.. Items(name).Select(ToNumber).OfType<long>()];

    /// <summary>Yerel saatle. WMI tarihi "20261224152519.754000+180" biçimindedir; sondaki sayı UTC'den kaç dakika ileride olduğudur.</summary>
    public DateTime? Time(string name)
    {
        const string Pattern = "yyyyMMddHHmmss.ffffff";
        return Text(name) is { } text
            && text.Length > Pattern.Length
            && DateTime.TryParseExact(
                text[..Pattern.Length], Pattern, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out DateTime time)
            && int.TryParse(text[Pattern.Length..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int minutes)
                ? time.AddMinutes(-minutes).ToLocalTime()
                : null;
    }

    private IEnumerable<object?> Items(string name) => (values.GetValueOrDefault(name) as Array)?.Cast<object?>() ?? [];

    /// <summary>WMI 64 bitlik sayıları metin olarak verir.</summary>
    private static long? ToNumber(object? value) => value switch
    {
        string text => long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long number) ? number : null,
        byte or sbyte or short or ushort or int or uint or long => Convert.ToInt64(value, CultureInfo.InvariantCulture),
        _ => null,
    };
}
