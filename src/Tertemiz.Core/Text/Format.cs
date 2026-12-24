using System.Globalization;

namespace Tertemiz.Core.Text;

/// <summary>Boyut, sayı ve tarihleri Türkçe gösterim biçimine çevirir.</summary>
public static class Format
{
    public static CultureInfo Turkish { get; } = CultureInfo.GetCultureInfo("tr-TR");

    private static readonly string[] Units = ["B", "KB", "MB", "GB", "TB"];

    /// <summary>"8,4 GB" gibi. Windows'taki gibi 1 KB = 1024 bayt.</summary>
    public static string Size(long bytes)
    {
        if (bytes <= 0)
        {
            return "0 KB";
        }

        if (bytes < 1024)
        {
            return "1 KB";
        }

        double value = bytes;
        int unit = 0;
        while (unit < Units.Length - 1 && Math.Round(value, value >= 100 ? 0 : 1) >= 1024)
        {
            value /= 1024;
            unit++;
        }

        string pattern = value >= 100 || unit <= 1 ? "#,0" : "#,0.#";
        return $"{value.ToString(pattern, Turkish)} {Units[unit]}";
    }

    public static string Number(long value) => value.ToString("#,0", Turkish);

    /// <summary>"%42" gibi: Türkçede işaret sayıdan önce gelir.</summary>
    public static string Percent(double ratio) => "%" + Math.Round(ratio * 100).ToString("0", Turkish);

    public static string Date(DateTime date) => date.ToString("d MMMM yyyy", Turkish);

    public static string DateAndTime(DateTime date) => date.ToString("d MMMM yyyy HH:mm", Turkish);

    /// <summary>"bugün", "3 gün önce", "2 ay önce" gibi.</summary>
    public static string Ago(DateTime date, DateTime now)
    {
        int days = (int)(now.Date - date.Date).TotalDays;
        return days switch
        {
            <= 0 => "bugün",
            1 => "dün",
            < 7 => $"{days} gün önce",
            < 30 => $"{days / 7} hafta önce",
            < 365 => $"{Math.Min(11, days / 30)} ay önce",
            _ => $"{days / 365} yıl önce",
        };
    }

    /// <summary>Süreyi en anlamlı birimle yazar: "45 saniye", "3 saat", "6 gün".</summary>
    public static string Duration(TimeSpan duration) => duration switch
    {
        { TotalDays: >= 1 } => $"{(int)duration.TotalDays} gün",
        { TotalHours: >= 1 } => $"{(int)duration.TotalHours} saat",
        { TotalMinutes: >= 1 } => $"{(int)duration.TotalMinutes} dakika",
        _ => $"{Math.Max(1, (int)duration.TotalSeconds)} saniye",
    };

    /// <summary>Uzun yolu ortadan kısaltır: baştaki sürücü ve sondaki ad görünür kalır.</summary>
    public static string ShortenPath(string path, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (path.Length <= maxLength)
        {
            return path;
        }

        int tail = Math.Max(1, maxLength * 2 / 3);
        int head = Math.Max(1, maxLength - tail - 1);
        return string.Concat(path.AsSpan(0, head), "…", path.AsSpan(path.Length - tail));
    }
}
