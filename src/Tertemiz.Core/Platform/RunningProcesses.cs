using System.Diagnostics;
using Microsoft.Win32.SafeHandles;

namespace Tertemiz.Core.Platform;

/// <summary>Çalışan programların o anki listesi.</summary>
public sealed class RunningProcesses
{
    private readonly HashSet<string> _names;

    /// <summary>Testler ve anlık görüntü için: uzantısız program adları ve bilinen yollar.</summary>
    public RunningProcesses(IEnumerable<string> names, IEnumerable<string> paths)
    {
        _names = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
        Paths = [.. paths];
    }

    public IReadOnlyList<string> Paths { get; }

    public IReadOnlyCollection<string> Names => _names;

    /// <summary>Program çalışıyor mu? Ad uzantısız verilir: "chrome".</summary>
    public bool IsRunning(string name) => _names.Contains(name);

    public static RunningProcesses Capture()
    {
        var names = new List<string>();
        var paths = new List<string>();
        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                names.Add(process.ProcessName);
                if (ExecutablePath(process.Id) is { } path)
                {
                    paths.Add(path);
                }
            }
        }

        return new RunningProcesses(names, paths);
    }

    /// <summary>
    /// Yalnızca "sınırlı bilgi" izniyle sorulur; oyun koruma yazılımlarını tedirgin edecek bellek erişimi istenmez.
    /// </summary>
    internal static unsafe string? ExecutablePath(int processId)
    {
        using SafeProcessHandle handle = Win32.OpenProcess(Win32.PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)processId);
        if (handle.IsInvalid)
        {
            return null;
        }

        const int BufferLength = 1024;
        char* buffer = stackalloc char[BufferLength];
        uint size = BufferLength;
        return Win32.QueryFullProcessImageName(handle, 0, buffer, ref size) ? new string(buffer, 0, (int)size) : null;
    }
}
