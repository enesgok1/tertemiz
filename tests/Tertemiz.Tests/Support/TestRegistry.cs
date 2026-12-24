using Microsoft.Win32;

namespace Tertemiz.Tests.Support;

/// <summary>Testler yalnızca HKCU altında kendi açtıkları bu geçici anahtara yazar, sonunda siler.</summary>
public sealed class TestRegistry : IDisposable
{
    public TestRegistry()
    {
        Path = @"Software\TertemizTest-" + Guid.NewGuid().ToString("N")[..12];
        Root = Registry.CurrentUser.CreateSubKey(Path);
    }

    /// <summary>HKCU'ya göre yol.</summary>
    public string Path { get; }

    public RegistryKey Root { get; }

    public void Set(string key, string name, object value)
    {
        using RegistryKey child = Root.CreateSubKey(key);
        child.SetValue(name, value);
    }

    public object? Get(string key, string name)
    {
        using RegistryKey? child = Root.OpenSubKey(key);
        return child?.GetValue(name);
    }

    public bool Exists(string key)
    {
        using RegistryKey? child = Root.OpenSubKey(key);
        return child is not null;
    }

    public void Dispose()
    {
        Root.Dispose();
        Registry.CurrentUser.DeleteSubKeyTree(Path, throwOnMissingSubKey: false);
    }
}
