namespace Tertemiz.Core.Platform;

/// <summary>Kayıt defterindeki komut satırlarından çalıştırılan programın yolunu bulur.</summary>
public static class CommandLine
{
    /// <summary>
    /// Komutun çalıştırdığı dosyanın tam yolu. Yol bilinemiyorsa (yalnızca "rundll32" gibi bir ad, ağ yolu, mağaza
    /// uygulaması) null döner; çağıran bunu "bozuk" saymamalı.
    /// </summary>
    public static string? ExecutablePath(string? command)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            return null;
        }

        string text = Environment.ExpandEnvironmentVariables(command).Trim();
        if (text.StartsWith('"'))
        {
            int end = text.IndexOf('"', 1);
            return Clean(end < 0 ? text[1..] : text[1..end]);
        }

        // Tırnaksız ve boşluklu yollar: C:\Riot Games\Riot Client\RiotClientServices.exe --arka-plan.
        // Var olan ilk aday doğru yoldur; hiçbiri yoksa uzantıya bakılarak tahmin edilir.
        string? firstWithExtension = null;
        for (int i = 0; i <= text.Length; i++)
        {
            if (i < text.Length && text[i] != ' ')
            {
                continue;
            }

            if (Clean(text[..i]) is not { } candidate)
            {
                continue;
            }

            if (File.Exists(candidate))
            {
                return candidate;
            }

            if (File.Exists(candidate + ".exe"))
            {
                return candidate + ".exe";
            }

            if (firstWithExtension is null && HasProgramExtension(candidate))
            {
                firstWithExtension = candidate;
            }
        }

        return firstWithExtension;
    }

    /// <summary>Komutu çalıştırılan dosyaya ve geri kalanına (parametreler) ayırır. Dosyanın yolu bilinemiyorsa null.</summary>
    public static (string? Path, string Arguments) Split(string? command)
    {
        if (ExecutablePath(command) is not { } path)
        {
            return (null, "");
        }

        string text = Environment.ExpandEnvironmentVariables(command!).Trim();
        if (text.StartsWith('"'))
        {
            int end = text.IndexOf('"', 1);
            return (path, end < 0 ? "" : text[(end + 1)..].Trim());
        }

        // Tırnaksız yol, dosya adının bittiği yerde biter; adın kendisi komutta geçtiği gibidir ("/" ile de yazılabilir).
        int name = text.IndexOf(Path.GetFileNameWithoutExtension(path), StringComparison.OrdinalIgnoreCase);
        for (int i = name; i >= 0 && i <= text.Length; i++)
        {
            if ((i == text.Length || text[i] == ' ') && Clean(text[..i]) is { } candidate
                && (candidate.Equals(path, StringComparison.OrdinalIgnoreCase)
                    || (candidate + ".exe").Equals(path, StringComparison.OrdinalIgnoreCase)))
            {
                return (path, text[i..].Trim());
            }
        }

        return (path, "");
    }

    /// <summary>
    /// "rundll32.exe C:\x\y.dll,Giriş" gibi komutlarda asıl çalışan DLL'in yolu. Böyle bir komut değilse null.
    /// </summary>
    public static string? HostedLibraryPath(string? command)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            return null;
        }

        string text = Environment.ExpandEnvironmentVariables(command);
        int host = text.IndexOf("rundll32", StringComparison.OrdinalIgnoreCase);
        int extension = text.IndexOf(".dll", StringComparison.OrdinalIgnoreCase);
        if (host < 0 || extension < host)
        {
            return null;
        }

        int drive = text.LastIndexOf(@":\", extension, StringComparison.Ordinal);
        return drive > host ? Clean(text[(drive - 1)..(extension + 4)]) : null;
    }

    private static bool HasProgramExtension(string path) =>
        Path.GetExtension(path).ToUpperInvariant() is ".EXE" or ".COM" or ".BAT" or ".CMD" or ".SCR" or ".PIF" or ".VBS" or ".PS1" or ".JS";

    private static string? Clean(string path)
    {
        path = path.Trim();
        if (path.StartsWith(@"\??\", StringComparison.Ordinal) || path.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            path = path[4..];
        }

        if (path.Length < 4 || path[1] != ':' || !Path.IsPathFullyQualified(path))
        {
            return null;
        }

        try
        {
            return Path.GetFullPath(path);
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }
}
