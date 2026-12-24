namespace Tertemiz.Core.Settings;

public enum AppTheme
{
    System,
    Light,
    Dark,
}

/// <summary>Tertemiz'in ne sıklıkla kendiliğinden kontrol edip haber vereceği.</summary>
public enum ReminderFrequency
{
    Off,
    Weekly,
    Monthly,
}

/// <summary>Kullanıcının "bir daha önerme" dediği öğe.</summary>
public sealed record IgnoredItem(string Key, string Title);

/// <summary>Kullanıcının tercihleri. Dosyada olmayan ya da seçenekler arasında bulunmayan değer varsayılana döner.</summary>
public sealed class AppSettings
{
    private const int DefaultDays = 30;

    /// <summary>Karantinadakilerin kaç gün saklanacağı. 0: kullanıcı silene kadar.</summary>
    public static IReadOnlyList<int> QuarantineChoices { get; } = [7, DefaultDays, 90, 0];

    /// <summary>Bir dosyanın kaç gündür dokunulmamış olunca önerileceği.</summary>
    public static IReadOnlyList<int> AgeChoices { get; } = [DefaultDays, 90, 180];

    public AppTheme Theme { get; set; }

    public ReminderFrequency Reminder { get; set; }

    public int QuarantineDays
    {
        get;
        set => field = QuarantineChoices.Contains(value) ? value : DefaultDays;
    } = DefaultDays;

    public int LeftoverAgeDays
    {
        get;
        set => field = AgeChoices.Contains(value) ? value : DefaultDays;
    } = DefaultDays;

    public int DownloadAgeDays
    {
        get;
        set => field = AgeChoices.Contains(value) ? value : DefaultDays;
    } = DefaultDays;

    public List<IgnoredItem> Ignored { get; set; } = [];
}
