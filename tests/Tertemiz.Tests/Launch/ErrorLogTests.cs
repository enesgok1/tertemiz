using System.Diagnostics;
using Tertemiz.App.Services;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Launch;

public sealed class ErrorLogTests : IDisposable
{
    private readonly Sandbox _pc = new();

    [Fact]
    public void Hatalar_tarihiyle_alt_alta_yazılır()
    {
        string folder = Path.Combine(_pc.Root, "kayıt");
        using var log = new ErrorLog(folder);
        log.TraceEvent(null, "", TraceEventType.Error, 0, "birinci hata");
        log.TraceEvent(null, "", TraceEventType.Error, 0, "ikinci hata");
        string[] lines = File.ReadAllLines(Path.Combine(folder, "hata.log")).Where(line => line.Length > 0).ToArray();
        Assert.Equal(2, lines.Length);
        Assert.Matches(@"^\d{4}-\d\d-\d\d \d\d:\d\d:\d\d birinci hata$", lines[0]);
        Assert.EndsWith("ikinci hata", lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public void Dosya_büyüyünce_baştan_başlar()
    {
        using var log = new ErrorLog(_pc.Root);
        string path = Path.Combine(_pc.Root, "hata.log");
        File.WriteAllText(path, new string('a', 300 * 1024));
        log.TraceEvent(null, "", TraceEventType.Error, 0, "yeni hata");
        Assert.True(new FileInfo(path).Length < 100);
    }

    [Fact]
    public void Yazılamazsa_uygulama_durmaz()
    {
        string path = Sandbox.File(Path.Combine(_pc.Root, "dolu"), 1);
        using var log = new ErrorLog(path);
        log.TraceEvent(null, "", TraceEventType.Error, 0, "hata");
        Assert.Equal(1, new FileInfo(path).Length);
    }

    public void Dispose() => _pc.Dispose();
}
