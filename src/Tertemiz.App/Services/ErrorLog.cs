using System.Diagnostics;
using System.Globalization;

namespace Tertemiz.App.Services;

/// <summary>
/// Beklenmeyen hataların yazıldığı dosya. Yalnızca bu bilgisayarda durur, hiçbir yere gönderilmez.
/// Çekirdeğin <see cref="Trace.TraceError(string)"/> ile bildirdikleri de buraya düşer.
/// </summary>
public sealed class ErrorLog(string folder) : TraceListener
{
    private const long MaximumBytes = 256 * 1024;

    private readonly string _path = Path.Combine(folder, "hata.log");

    public override void Write(string? message)
    {
        try
        {
            Directory.CreateDirectory(folder);

            // Dosya büyüyünce baştan başlanır; eski hataların kimseye faydası yok.
            var file = new FileInfo(_path);
            using var writer = new StreamWriter(_path, append: file.Exists && file.Length < MaximumBytes);
            writer.Write(message);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Hata kaydı yazılamıyorsa yapılacak bir şey yok; uygulama bunun için durmasın.
        }
    }

    public override void WriteLine(string? message) => Write(message + Environment.NewLine);

    public override void TraceEvent(TraceEventCache? eventCache, string source, TraceEventType eventType, int id, string? message)
    {
        string time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        WriteLine($"{time} {message}{Environment.NewLine}");
    }
}
