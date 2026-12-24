using System.Globalization;
using System.Runtime.InteropServices;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;

namespace Tertemiz.Core.Programs;

/// <summary>
/// Programların en son ne zaman çalıştığı. Windows, programları hızlı açmak için her birine C:\Windows\Prefetch'te küçük
/// bir dosya ayırır ve program çalıştıkça onu yeniler. Buradan yalnızca tarih okunur, klasöre hiçbir zaman dokunulmaz.
/// </summary>
public sealed class RunHistory
{
    /// <summary>Windows'un ada ayırdığı yer: daha uzun dosya adlarının sonu kesilir.</summary>
    private const int LongestName = 29;

    /// <summary>"/prefetch:3" ile açılan programların (Chrome'un yardımcıları) koduna o sayı eklenir.</summary>
    private const uint LargestSwitch = 32;

    /// <summary>Kayıt bu kadar süredir hiç yenilenmediyse Windows tutmayı bırakmıştır: eski tarihler yanıltır.</summary>
    private static readonly TimeSpan LongestSilence = TimeSpan.FromDays(3);

    private readonly Dictionary<string, List<Run>> _runs = new(StringComparer.Ordinal);
    private readonly Dictionary<char, string?> _devices = [];
    private readonly Func<char, string?> _readDevice;

    internal RunHistory(IEnumerable<(string FileName, DateTime TimeUtc)> files, DateTime nowUtc, Func<char, string?> readDevice)
    {
        _readDevice = readDevice;
        DateTime newest = DateTime.MinValue;
        foreach ((string fileName, DateTime time) in files)
        {
            // "CHROME.EXE-AED7BA3D.pf": programın adı ve tam yolundan hesaplanan kod.
            int dash = fileName.LastIndexOf('-');
            if (dash <= 0
                || !fileName.EndsWith(".pf", StringComparison.OrdinalIgnoreCase)
                || !uint.TryParse(fileName[(dash + 1)..^3], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint code))
            {
                continue;
            }

            (CollectionsMarshal.GetValueRefOrAddDefault(_runs, fileName[..dash].ToUpperInvariant(), out _) ??= []).Add(new Run(code, time));
            newest = time > newest ? time : newest;
        }

        if (nowUtc - newest > LongestSilence)
        {
            _runs.Clear();
        }
    }

    private readonly record struct Run(uint Code, DateTime TimeUtc);

    /// <summary>Windows'un kaydı okunabildi mi? Klasörü yalnızca yöneticiler görebilir.</summary>
    public bool IsKnown => _runs.Count > 0;

    public static RunHistory Read(KnownPaths paths, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(paths);
        IEnumerable<WalkEntry> files = DirectoryWalker.List(Path.Combine(paths.Windows, "Prefetch")).Where(entry => !entry.IsDirectory);
        return new RunHistory(files.Select(entry => (entry.Name, entry.NewestUtc)), nowUtc, ReadDevice);
    }

    /// <summary>Verilen program dosyalarından en son çalışanın zamanı; hiçbirinin kaydı yoksa null.</summary>
    public DateTime? LastRun(IEnumerable<string> programs)
    {
        ArgumentNullException.ThrowIfNull(programs);
        DateTime? last = null;
        foreach (string program in programs)
        {
            string path = program.ToUpperInvariant();
            string name = Path.GetFileName(path);
            if (!_runs.TryGetValue(name.Length > LongestName ? name[..LongestName] : name, out List<Run>? runs)
                || DeviceOf(path) is not { } device)
            {
                continue;
            }

            uint code = Code(device + path[2..]);
            foreach (Run run in runs)
            {
                if (unchecked(run.Code - code) <= LargestSwitch && (last is null || run.TimeUtc > last))
                {
                    last = run.TimeUtc;
                }
            }
        }

        return last?.ToLocalTime();
    }

    /// <summary>Windows'un tam yoldan ürettiği kod: UTF-16 baytlarının 37 tabanlı toplamı.</summary>
    internal static uint Code(string devicePath)
    {
        uint code = 314159;
        foreach (byte part in MemoryMarshal.AsBytes(devicePath.AsSpan()))
        {
            code = unchecked((code * 37) + part);
        }

        return code;
    }

    private string? DeviceOf(string path)
    {
        if (path is not [(>= 'A' and <= 'Z') and var drive, ':', '\\', ..])
        {
            return null;
        }

        if (!_devices.TryGetValue(drive, out string? device))
        {
            _devices[drive] = device = _readDevice(drive)?.ToUpperInvariant();
        }

        return device;
    }

    /// <summary>"C:" → "\Device\HarddiskVolume3".</summary>
    private static unsafe string? ReadDevice(char drive)
    {
        const int Capacity = 512;
        char* buffer = stackalloc char[Capacity];
        return Win32.QueryDosDevice($"{drive}:", buffer, Capacity) == 0 ? null : new string(buffer);
    }
}
