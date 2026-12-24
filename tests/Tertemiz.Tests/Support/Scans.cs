using Microsoft.Win32;
using Tertemiz.Core.Inventory;
using Tertemiz.Core.Model;
using Tertemiz.Core.Scanning;

namespace Tertemiz.Tests.Support;

/// <summary>Tarayıcıları sahte bilgisayarda çalıştırmak için kısayollar.</summary>
internal static class Scans
{
    public static ScanContext Context(Sandbox pc, InventorySources? sources = null, ScanOptions? options = null) =>
        new(pc.Paths, new SystemInventory(pc.Paths, sources ?? new InventorySources()), Sandbox.Now, options ?? new ScanOptions());

    public static IReadOnlyList<Finding> Run(IScanner scanner, Sandbox pc, InventorySources? sources = null, ScanOptions? options = null) =>
        [.. scanner.Scan(Context(pc, sources, options), CancellationToken.None)];

    public static InventorySources Installed(params string[] programs) =>
        new() { Programs = [.. programs.Select(name => Program(name))] };

    public static InstalledProgram Program(string name, string? folder = null, string? uninstall = null, string? icon = null) => new()
    {
        Name = name,
        InstallLocation = folder,
        UninstallCommand = uninstall,
        IconPath = icon,
        Hive = RegistryHive.CurrentUser,
        View = RegistryView.Registry64,
        KeyPath = @"Software\TertemizTest\" + name,
    };
}
