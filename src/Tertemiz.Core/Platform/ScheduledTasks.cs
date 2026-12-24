using System.Runtime.InteropServices;
using System.Xml;
using System.Xml.Linq;

namespace Tertemiz.Core.Platform;

/// <summary>Görev Zamanlayıcı'daki bir görev.</summary>
/// <param name="Path">Görevin tam adı, ör. "\Güncelleyici\Kontrol".</param>
/// <param name="Command">Çalıştırılan program (ortam değişkenleri açılmamış). Program çalıştırmayan görevlerde null.</param>
public sealed record ScheduledTask(string Path, string? Command, string? Arguments, bool Enabled, bool StartsAtLogon, string? Author)
{
    public string Name => Path[(Path.LastIndexOf('\\') + 1)..];
}

/// <summary>Görev Zamanlayıcı'ya erişim (Windows'un kendi COM arayüzü).</summary>
public static class ScheduledTasks
{
    private const string WindowsFolder = @"\Microsoft";
    private const int IncludeHidden = 1;

    /// <summary>Windows'un kendi görevleri dışındakileri listeler. Hizmet erişilemiyorsa boş döner.</summary>
    public static IReadOnlyList<ScheduledTask> List()
    {
        var tasks = new List<ScheduledTask>();
        Attempt(() => Collect(Connect().GetFolder("\\"), tasks));
        return tasks;
    }

    /// <summary>Görevin tanımını (XML) okur. Geri alma için karantinada saklanır.</summary>
    public static string? ReadXml(string taskPath)
    {
        try
        {
            dynamic service = Connect();
            return (string)service.GetFolder("\\").GetTask(taskPath).Xml;
        }
        catch (Exception error) when (IsExpected(error))
        {
            return null;
        }
    }

    /// <summary>Görev duruyor mu? Sorulamıyorsa "duruyor" kabul edilir.</summary>
    public static bool Exists(string taskPath)
    {
        try
        {
            dynamic service = Connect();
            return service.GetFolder("\\").GetTask(taskPath) is not null;
        }
        catch (FileNotFoundException)
        {
            return false;
        }
        catch (Exception error) when (IsExpected(error))
        {
            return true;
        }
    }

    /// <summary>Görevi siler. Silindiyse ya da zaten yoksa doğru döner.</summary>
    public static bool Delete(string taskPath)
    {
        try
        {
            dynamic service = Connect();
            service.GetFolder("\\").DeleteTask(taskPath, 0);
            return true;
        }
        catch (FileNotFoundException)
        {
            return true;
        }
        catch (Exception error) when (IsExpected(error))
        {
            return false;
        }
    }

    public static bool SetEnabled(string taskPath, bool enabled)
    {
        try
        {
            dynamic service = Connect();
            service.GetFolder("\\").GetTask(taskPath).Enabled = enabled;
            return true;
        }
        catch (Exception error) when (IsExpected(error))
        {
            return false;
        }
    }

    /// <summary>Görevi tanımından oluşturur.</summary>
    /// <param name="replace">Aynı adla bir görev varsa yerine geçsin mi? Geçmeyecekse yanlış döner ve ona dokunulmaz.</param>
    /// <param name="access">Görevi kimlerin değiştirebileceği (SDDL). Verilmezse Windows karar verir.</param>
    public static bool Create(string taskPath, string xml, bool replace = false, string? access = null)
    {
        const int CreateOnly = 2;
        const int CreateOrUpdate = 6;
        const int LogonInteractiveToken = 3;
        try
        {
            dynamic service = Connect();
            service.GetFolder("\\").RegisterTask(taskPath, xml, replace ? CreateOrUpdate : CreateOnly, null, null, LogonInteractiveToken, access);
            return true;
        }
        catch (Exception error) when (IsExpected(error))
        {
            return false;
        }
    }

    /// <summary>Görev tanımını çözer. Testler Windows'a dokunmadan bunu sınar.</summary>
    internal static ScheduledTask Parse(string path, string xml, bool enabled)
    {
        XElement? root = null;
        try
        {
            root = XDocument.Parse(xml).Root;
        }
        catch (XmlException)
        {
            // Bozuk tanım: ad ve durum yine gösterilebilir.
        }

        XNamespace ns = root?.Name.Namespace ?? XNamespace.None;
        XElement? action = root?.Element(ns + "Actions")?.Element(ns + "Exec");
        bool atLogon = root?.Element(ns + "Triggers")?.Elements()
            .Any(trigger => trigger.Name.LocalName is "LogonTrigger" or "BootTrigger"
                && trigger.Element(ns + "Enabled")?.Value != "false") ?? false;

        return new ScheduledTask(
            path,
            action?.Element(ns + "Command")?.Value.Trim(),
            action?.Element(ns + "Arguments")?.Value.Trim(),
            enabled,
            atLogon,
            root?.Element(ns + "RegistrationInfo")?.Element(ns + "Author")?.Value);
    }

    private static dynamic Connect()
    {
        Type type = Type.GetTypeFromProgID("Schedule.Service", throwOnError: true)!;
        dynamic service = Activator.CreateInstance(type)!;
        service.Connect();
        return service;
    }

    /// <summary>Klasördeki ve alt klasörlerindeki görevleri ekler. Testler Windows'a dokunmadan bunu sınar.</summary>
    internal static void Collect(dynamic folder, List<ScheduledTask> tasks)
    {
        Attempt(() =>
        {
            foreach (dynamic task in folder.GetTasks(IncludeHidden))
            {
                Attempt(() => tasks.Add(Parse((string)task.Path, (string)task.Xml, (bool)task.Enabled)));
            }
        });

        Attempt(() =>
        {
            foreach (dynamic child in folder.GetFolders(0))
            {
                if (!((string)child.Path).Equals(WindowsFolder, StringComparison.OrdinalIgnoreCase))
                {
                    Collect(child, tasks);
                }
            }
        });
    }

    /// <summary>Okunamayan ya da tam o sırada silinen bir görev ötekileri listeden düşürmesin; hizmet kapalıysa liste boş kalır.</summary>
    private static void Attempt(Action read)
    {
        try
        {
            read();
        }
        catch (Exception error) when (IsExpected(error))
        {
            // Okunamayan atlanır, kalanlar okunur.
        }
    }

    private static bool IsExpected(Exception error) =>
        error is COMException or UnauthorizedAccessException or IOException or InvalidCastException or ArgumentException;
}
