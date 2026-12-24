using System.Security;
using Microsoft.Win32;

namespace Tertemiz.Core.Platform;

/// <summary>Kayıt defterinden tek bir ayarı okur. Ayar yoksa ya da okunamıyorsa null döner.</summary>
internal static class RegistryText
{
    internal static int? Number(RegistryHive hive, string keyPath, string valueName) =>
        Read(hive, keyPath, valueName) as int?;

    internal static string? Text(RegistryHive hive, string keyPath, string valueName) =>
        Read(hive, keyPath, valueName) as string is { } text && !string.IsNullOrWhiteSpace(text) ? text.Trim() : null;

    private static object? Read(RegistryHive hive, string keyPath, string valueName)
    {
        try
        {
            using RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using RegistryKey? key = root.OpenSubKey(keyPath);
            return key?.GetValue(valueName);
        }
        catch (Exception error) when (error is SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }
}
