using System.ComponentModel;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Tertemiz.Core.Platform;

namespace Tertemiz.Core.Security;

public enum DefenderVerdict
{
    Clean,
    Threat,

    /// <summary>Defender kapalı, kurulu değil ya da tarama yapamadı.</summary>
    Failed,
}

/// <param name="Threats">Defender'ın bulduğu tehditlerin adları, ör. "HackTool:Win32/Ornek".</param>
public sealed record DefenderResult(DefenderVerdict Verdict, IReadOnlyList<string> Threats)
{
    internal static DefenderResult Failed { get; } = new(DefenderVerdict.Failed, []);
}

/// <summary>
/// Şüpheli bir klasörü Microsoft Defender'a taratır. Defender bulduğunu silmez, yalnızca söyler:
/// silme kararı ve geri alma Tertemiz'de kalır.
/// </summary>
public sealed partial class DefenderScan(KnownPaths paths)
{
    /// <summary>Tarama programı; Defender kurulu değilse null.</summary>
    public string? FindScanner()
    {
        string platform = Path.Combine(paths.ProgramData, @"Microsoft\Windows Defender\Platform");
        string fallback = Path.Combine(paths.ProgramFiles, @"Windows Defender\MpCmdRun.exe");
        try
        {
            string? newest = Directory.Exists(platform)
                ? Directory.EnumerateDirectories(platform)
                    .OrderByDescending(folder => Version.TryParse(Path.GetFileName(folder).Split('-')[0], out Version? version) ? version : new Version(0, 0))
                    .Select(folder => Path.Combine(folder, "MpCmdRun.exe"))
                    .FirstOrDefault(File.Exists)
                : null;
            return newest ?? (File.Exists(fallback) ? fallback : null);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return File.Exists(fallback) ? fallback : null;
        }
    }

    public async Task<DefenderResult> RunAsync(string path, CancellationToken cancellationToken)
    {
        if (FindScanner() is not { } scanner || !Path.Exists(path))
        {
            return DefenderResult.Failed;
        }

        const string CustomScan = "3";
        var start = new ProcessStartInfo(scanner)
        {
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            ArgumentList = { "-Scan", "-ScanType", CustomScan, "-File", path, "-DisableRemediation" },
        };

        try
        {
            using Process? process = Process.Start(start);
            if (process is null)
            {
                return DefenderResult.Failed;
            }

            string output;
            try
            {
                output = await process.StandardOutput.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
                await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                process.Kill();
                throw;
            }

            return Judge(process.ExitCode, output);
        }
        catch (Win32Exception)
        {
            return DefenderResult.Failed;
        }
    }

    /// <summary>
    /// Defender hem tehdit bulunca hem de tarayamayınca 2 ile biter. İkisini ayıran, çıktıdaki tehdit listesidir:
    /// tarama hatası "tehdit var" diye gösterilmez.
    /// </summary>
    internal static DefenderResult Judge(int exitCode, string output)
    {
        if (exitCode == 0)
        {
            return new DefenderResult(DefenderVerdict.Clean, []);
        }

        string[] threats = [.. ThreatLine().Matches(output).Select(match => match.Groups[1].Value.Trim()).Distinct()];
        return threats.Length > 0 ? new DefenderResult(DefenderVerdict.Threat, threats) : DefenderResult.Failed;
    }

    [GeneratedRegex(@"^Threat\s+:\s*(\S.*)$", RegexOptions.Multiline)]
    private static partial Regex ThreatLine();
}
