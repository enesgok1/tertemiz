using System.Globalization;
using System.Net;
using System.Text;
using Tertemiz.Core.Platform;

namespace Tertemiz.Core.Security;

/// <summary>hosts dosyasındaki açık bir satır: yazılı adreslere gidilmek istendiğinde nereye yönlendirildiği.</summary>
/// <param name="Line">Satırın sırası (sıfırdan başlar).</param>
/// <param name="Text">Satırın dosyadaki hali. Kapatılmadan önce değişmediği bununla denetlenir.</param>
public sealed record HostsEntry(int Line, string Text, string Address, IReadOnlyList<string> Names)
{
    /// <summary>Adres boşluğa gönderiliyor, yani engelleniyor.</summary>
    public bool Blocks => Address is "0.0.0.0" or "::" or "::1" || Address.StartsWith("127.", StringComparison.Ordinal);

    /// <summary>Windows'un, virüs korumasının ya da güncellemelerin kullandığı bir adresi etkiliyor.</summary>
    public bool TouchesSecurity => Names.Any(name => SecurityDomains.Any(domain =>
        name.Equals(domain, StringComparison.OrdinalIgnoreCase)
        || name.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase)));

    private static readonly string[] SecurityDomains =
    [
        "microsoft.com", "windowsupdate.com", "windows.com", "live.com", "virustotal.com", "malwarebytes.com",
        "kaspersky.com", "eset.com", "avast.com", "avg.com", "bitdefender.com", "norton.com", "mcafee.com", "sophos.com",
    ];
}

/// <summary>
/// Windows'un adres yönlendirme dosyası (hosts). Satır silinmez, başına "#" konarak kapatılır;
/// değiştirmeden önce dosyanın yedeği Tertemiz'in klasörüne alınır.
/// </summary>
public sealed class HostsFile
{
    private static readonly string[] LocalNames = ["localhost", "localhost.localdomain", "broadcasthost", "ip6-localhost", "ip6-loopback"];

    private readonly string _path;
    private readonly string _backupFolder;

    public HostsFile(KnownPaths paths)
        : this(FindFile(paths), Path.Combine(paths.AppHome, "Yedek"))
    {
    }

    internal HostsFile(string path, string backupFolder)
    {
        _path = path;
        _backupFolder = backupFolder;
    }

    /// <summary>Açık satırlar. Bilgisayarın kendi adı ve Docker'ın eklediği satırlar gösterilmez.</summary>
    public IReadOnlyList<HostsEntry> Read()
    {
        string? content = ReadContent();
        if (content is null)
        {
            return [];
        }

        var entries = new List<HostsEntry>();
        string[] lines = content.Split('\n');
        for (int index = 0; index < lines.Length; index++)
        {
            string text = lines[index].TrimEnd('\r');
            string[] parts = text.Split('#')[0].Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2 || !IPAddress.TryParse(parts[0], out _))
            {
                continue;
            }

            string[] names = [.. parts.Skip(1).Where(name => !IsLocal(name))];
            if (names.Length > 0)
            {
                entries.Add(new HostsEntry(index, text, parts[0], names));
            }
        }

        return entries;
    }

    /// <summary>Satırı kapatır. Dosya bu arada değiştiyse ya da yazma izni yoksa dokunmadan yanlış döner.</summary>
    public bool Disable(HostsEntry entry, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(entry);
        string? content = ReadContent();
        string[] lines = content?.Split('\n') ?? [];
        if (entry.Line >= lines.Length || lines[entry.Line].TrimEnd('\r') != entry.Text)
        {
            return false;
        }

        lines[entry.Line] = "# " + lines[entry.Line];
        try
        {
            Directory.CreateDirectory(_backupFolder);
            string stamp = now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            File.Copy(_path, Path.Combine(_backupFolder, $"hosts-{stamp}.txt"), overwrite: true);
            File.WriteAllText(_path, string.Join('\n', lines), Encoding.Latin1);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Latin1 her baytı olduğu gibi geri yazar: dosyanın hangi kodlamayla yazıldığını bilmek gerekmez.</summary>
    private string? ReadContent()
    {
        try
        {
            return File.ReadAllText(_path, Encoding.Latin1);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static bool IsLocal(string name) =>
        LocalNames.Contains(name, StringComparer.OrdinalIgnoreCase)
        || name.EndsWith(".docker.internal", StringComparison.OrdinalIgnoreCase)
        || name.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase);

    /// <summary>Dosyanın klasörü kayıt defterinden değiştirilebiliyor; zararlı yazılımlar da bunu yapıyor.</summary>
    private static string FindFile(KnownPaths paths)
    {
        string folder = RegistryText.Text(
            Microsoft.Win32.RegistryHive.LocalMachine,
            @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters",
            "DataBasePath") ?? Path.Combine(paths.Windows, @"System32\drivers\etc");
        return Path.Combine(Environment.ExpandEnvironmentVariables(folder), "hosts");
    }
}
