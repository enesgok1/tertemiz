using System.Globalization;
using System.Security.Principal;
using System.Xml.Linq;
using Tertemiz.Core.Platform;

namespace Tertemiz.Core.Settings;

/// <summary>
/// Hatırlatmayı Görev Zamanlayıcı'ya kurar. Tertemiz arka planda beklemez: Windows zamanı gelince
/// programı açar, kontrol biter, program kapanır.
/// </summary>
public static class ReminderTask
{
    public const string Argument = "--hatirlat";

    private const string TaskPath = @"\Tertemiz hatırlatma";

    /// <summary>Hatırlatmayı seçilen sıklığa getirir; kapalıysa görevi siler.</summary>
    public static bool Apply(ReminderFrequency frequency, string programPath, DateTime now) =>
        Apply(TaskPath, frequency, programPath, now);

    internal static bool Apply(string taskPath, ReminderFrequency frequency, string programPath, DateTime now) =>
        frequency == ReminderFrequency.Off
            ? ScheduledTasks.Delete(taskPath)
            : ScheduledTasks.Create(taskPath, Describe(frequency, programPath, now), replace: true, OwnAccess());

    /// <summary>
    /// Yönetici olarak açıkken kurulan görev Yöneticiler grubunun olur; hatırlatmayı sonradan yönetici olmadan açılan Tertemiz de
    /// değiştirebilsin diye kullanıcıya açıkça izin verilir. Görev düşük yetkiyle çalıştığı için bu izin kimseye yetki kazandırmaz.
    /// </summary>
    private static string OwnAccess()
    {
        using WindowsIdentity user = WindowsIdentity.GetCurrent();
        return $"D:(A;;FA;;;SY)(A;;FA;;;BA)(A;;FA;;;{user.User})";
    }

    /// <summary>Kurulu görev bu programı mı açıyor? Tertemiz.exe başka klasöre taşındıysa ya da görev silindiyse yanlış döner.</summary>
    public static bool Opens(string programPath) =>
        ScheduledTasks.ReadXml(TaskPath) is { } xml && Opens(xml, programPath);

    internal static bool Opens(string xml, string programPath) => string.Equals(
        ScheduledTasks.Parse(TaskPath, xml, enabled: true).Command?.Trim('"'), programPath, StringComparison.OrdinalIgnoreCase);

    /// <summary>Görev tanımı. Bilgisayar o saatte kapalıysa kontrol, açıldıktan sonra yapılır.</summary>
    internal static string Describe(ReminderFrequency frequency, string programPath, DateTime now)
    {
        const int Hour = 19;
        XNamespace ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";

        // Kurulduğu gün değil, bir sonraki dönemde haber verir: kullanıcı zaten şu an programın başında.
        DateTime first = now.Date.AddDays(frequency == ReminderFrequency.Weekly ? 7 : 30).AddHours(Hour);
        XElement schedule = frequency == ReminderFrequency.Weekly
            ? new XElement(ns + "ScheduleByWeek",
                new XElement(ns + "DaysOfWeek", new XElement(ns + first.DayOfWeek.ToString())),
                new XElement(ns + "WeeksInterval", 1))
            : new XElement(ns + "ScheduleByDay", new XElement(ns + "DaysInterval", 30));

        return new XElement(ns + "Task",
            new XAttribute("version", "1.4"),
            new XElement(ns + "RegistrationInfo", new XElement(ns + "Description", "Temizlenecek bir şey birikince haber verir.")),
            new XElement(ns + "Triggers",
                new XElement(ns + "CalendarTrigger",
                    new XElement(ns + "StartBoundary", first.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture)),
                    schedule)),
            new XElement(ns + "Principals",
                new XElement(ns + "Principal",
                    new XAttribute("id", "Kullanici"),
                    new XElement(ns + "LogonType", "InteractiveToken"),
                    new XElement(ns + "RunLevel", "LeastPrivilege"))),
            new XElement(ns + "Settings",
                new XElement(ns + "MultipleInstancesPolicy", "IgnoreNew"),
                new XElement(ns + "DisallowStartIfOnBatteries", true),
                new XElement(ns + "StopIfGoingOnBatteries", false),
                new XElement(ns + "StartWhenAvailable", true),
                // Bildirimden açılan pencere de bu görevin içinde sayılır: Windows süre dolunca onu temizliğin ortasında
                // kapatmasın (PT0S: sınırsız), düşük öncelikle de çalıştırmasın. Tarama önceliğini kendisi düşürür.
                new XElement(ns + "ExecutionTimeLimit", "PT0S"),
                new XElement(ns + "Priority", 5)),
            new XElement(ns + "Actions",
                new XAttribute("Context", "Kullanici"),
                new XElement(ns + "Exec",
                    new XElement(ns + "Command", $"\"{programPath}\""),
                    new XElement(ns + "Arguments", Argument)))).ToString();
    }
}
