using System.Diagnostics;
using System.Runtime.InteropServices;
using Tertemiz.Core.Safety;

namespace Tertemiz.Core.Platform;

/// <summary>Çalışan bir programın yükü. Birden çok işlemi varsa toplamıdır.</summary>
/// <param name="Memory">Programın kendine ayırdığı bellek (Görev Yöneticisi'nin gösterdiği sayı).</param>
/// <param name="Cpu">İşlemcinin ne kadarını kullandığı, 0 ile 1 arası.</param>
/// <param name="IsWindows">Windows'un kendi parçası.</param>
public sealed record ProgramUsage(string Name, string? Path, long Memory, double Cpu, bool IsWindows);

/// <summary>Bilgisayarı şu an hangi programların yorduğunu ölçer. Hiçbir programa dokunmaz.</summary>
public static class ProcessUsage
{
    private readonly record struct Sample(string Name, long Memory, long CpuTicks);

    /// <summary>İşlemci kullanımı iki ölçüm arasındaki farktır; bu yüzden <paramref name="window"/> kadar sürer.</summary>
    public static async Task<IReadOnlyList<ProgramUsage>> MeasureAsync(KnownPaths paths, TimeSpan window, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(paths);
        Dictionary<int, Sample> first = Capture();
        var clock = Stopwatch.StartNew();
        await Task.Delay(window, cancellationToken).ConfigureAwait(false);
        Dictionary<int, Sample> second = Capture();
        double available = clock.Elapsed.Ticks * (double)Environment.ProcessorCount;

        return
        [
            .. second
                .Select(pair => (
                    pair.Value.Name,
                    Path: RunningProcesses.ExecutablePath(pair.Key),
                    pair.Value.Memory,
                    Ticks: first.TryGetValue(pair.Key, out Sample before) && before.Name == pair.Value.Name
                        ? pair.Value.CpuTicks - before.CpuTicks
                        : 0))
                .GroupBy(process => process.Path ?? process.Name, StringComparer.OrdinalIgnoreCase)
                .Select(group => new ProgramUsage(
                    Describe(group.First().Path) ?? System.IO.Path.GetFileNameWithoutExtension(group.First().Name),
                    group.First().Path,
                    group.Sum(process => process.Memory),
                    Math.Clamp(group.Sum(process => process.Ticks) / available, 0, 1),
                    group.First().Path is { } path && IsPartOfWindows(path, paths)))
                .OrderByDescending(program => program.Memory),
        ];
    }

    /// <summary>Defender güncellendikçe ProgramData altındaki kendi klasöründen çalışır.</summary>
    internal static bool IsPartOfWindows(string path, KnownPaths paths) =>
        PathGuard.IsSameOrInside(path, paths.Windows)
        || PathGuard.IsSameOrInside(path, Path.Combine(paths.ProgramData, "Microsoft", "Windows Defender"))
        || PathGuard.IsSameOrInside(path, Path.Combine(paths.ProgramFiles, "Windows Defender"));

    /// <summary>
    /// Bütün işlemler tek çağrıyla okunur: korumalı işlemler açılamasa da listede görünür.
    /// Çekirdeğin kendi işlemleri (System, Registry…) program olmadığı için sayılmaz.
    /// </summary>
    private static unsafe Dictionary<int, Sample> Capture()
    {
        const int Attempts = 5;
        uint size = 1024 * 1024;
        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            void* buffer = NativeMemory.Alloc(size);
            try
            {
                int status = Win32.NtQuerySystemInformation(Win32.SystemProcessInformation, buffer, size, out uint needed);
                if (status == 0)
                {
                    return Parse((byte*)buffer);
                }

                if (status != Win32.STATUS_INFO_LENGTH_MISMATCH)
                {
                    break;
                }

                size = Math.Max(needed, size) + (64 * 1024);
            }
            finally
            {
                NativeMemory.Free(buffer);
            }
        }

        return [];
    }

    private static unsafe Dictionary<int, Sample> Parse(byte* buffer)
    {
        var samples = new Dictionary<int, Sample>();
        while (true)
        {
            var process = (Win32.SYSTEM_PROCESS_INFORMATION*)buffer;
            string name = process->ImageName.Buffer is null
                ? ""
                : new string(process->ImageName.Buffer, 0, process->ImageName.Length / sizeof(char));
            if (name.Contains('.', StringComparison.Ordinal) || name.StartsWith("vmmem", StringComparison.OrdinalIgnoreCase))
            {
                samples[(int)process->UniqueProcessId] = new Sample(name, process->WorkingSetPrivateSize, process->UserTime + process->KernelTime);
            }

            if (process->NextEntryOffset == 0)
            {
                return samples;
            }

            buffer += process->NextEntryOffset;
        }
    }

    private static string? Describe(string? path)
    {
        try
        {
            return path is null || FileVersionInfo.GetVersionInfo(path).FileDescription?.Trim() is not { Length: > 0 } text ? null : text;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
