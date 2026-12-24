using System.ComponentModel;
using System.Diagnostics;
using System.Security;
using Microsoft.Win32;
using Tertemiz.Core.Platform;

namespace Tertemiz.Core.Security;

public enum ExclusionKind
{
    Path,
    Extension,
    Process,
}

/// <summary>Microsoft Defender'ın taramadığı bir yer, dosya türü ya da program.</summary>
/// <param name="FromPolicy">İlke ile konmuş: Windows Güvenliği'nden kaldırılamaz.</param>
public sealed record DefenderExclusion(ExclusionKind Kind, string Value, bool FromPolicy = false);

/// <summary>Defender'ın tarama dışı listesi. Hile kurulum anlatımlarının çoğu buraya klasör ekletir.</summary>
public static class DefenderExclusions
{
    private const string SettingsKey = @"SOFTWARE\Microsoft\Windows Defender\Exclusions";
    private const string PolicyKey = @"SOFTWARE\Policies\Microsoft\Windows Defender\Exclusions";

    /// <summary>Listeyi okur. Windows bu listeyi yalnızca yöneticiye gösterir; yetki yoksa null döner.</summary>
    public static IReadOnlyList<DefenderExclusion>? Read()
    {
        if (!KnownPaths.IsElevated)
        {
            return null;
        }

        try
        {
            var exclusions = new List<DefenderExclusion>();
            using RegistryKey root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            foreach ((ExclusionKind kind, string name) in new[]
            {
                (ExclusionKind.Path, "Paths"), (ExclusionKind.Extension, "Extensions"), (ExclusionKind.Process, "Processes"),
            })
            {
                using RegistryKey? settings = root.OpenSubKey($@"{SettingsKey}\{name}");
                using RegistryKey? policy = root.OpenSubKey($@"{PolicyKey}\{name}");
                exclusions.AddRange((settings?.GetValueNames() ?? []).Select(value => new DefenderExclusion(kind, value)));
                exclusions.AddRange((policy?.GetValueNames() ?? []).Select(value => new DefenderExclusion(kind, value, FromPolicy: true)));
            }

            return exclusions;
        }
        catch (Exception error) when (error is SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }

    /// <summary>Kaydı listeden çıkarır. Sonucu komutun sözüne göre değil, listeyi yeniden okuyarak söyler.</summary>
    public static async Task<bool> RemoveAsync(DefenderExclusion exclusion, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(exclusion);
        if (exclusion.FromPolicy)
        {
            return false;
        }

        string parameter = exclusion.Kind switch
        {
            ExclusionKind.Extension => "ExclusionExtension",
            ExclusionKind.Process => "ExclusionProcess",
            _ => "ExclusionPath",
        };

        // Değer komut metnine yazılmaz, ortam değişkeniyle verilir: içindeki tırnak ya da $ komut olarak çalışamaz.
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
        {
            CreateNoWindow = true,
            ArgumentList = { "-NoProfile", "-NonInteractive", "-Command", $"Remove-MpPreference -{parameter} $env:TERTEMIZ_DEGER" },
            Environment = { ["TERTEMIZ_DEGER"] = exclusion.Value },
        };

        try
        {
            using Process? process = Process.Start(start);
            if (process is not null)
            {
                await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Win32Exception)
        {
            return false;
        }

        return Read() is { } remaining && !remaining.Contains(exclusion);
    }
}
