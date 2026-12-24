using Microsoft.Win32;
using Tertemiz.Core.Inventory;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Scanning.Cheats;
using Tertemiz.Core.Startup;

namespace Tertemiz.Core.Safety;

/// <summary>
/// Dosya dışındaki silmelerin son kapısı. Yalnızca bu uygulamanın önerdiği türden kayıtlara izin verir: açılış kaydı,
/// yüklü uygulama kaydı, bilinen hile aracının ayarı, Windows'a ait olmayan görev, programı kalmamış hizmet. Genel bir
/// "kayıt defteri temizliği" bilerek yapılmaz: hız kazandırmaz, program bozar.
/// </summary>
public sealed class RegistryGuard
{
    private readonly IReadOnlyList<string> _valueKeys;
    private readonly string _uninstallKey;
    private readonly IReadOnlySet<string> _settingsKeys;
    private readonly Func<string, WindowsService?> _findService;

    /// <summary>Testler kendi geçici anahtarlarını ve sahte hizmetlerini verebilir.</summary>
    internal RegistryGuard(
        IReadOnlyList<string> valueKeys, string uninstallKey, IReadOnlySet<string> settingsKeys, Func<string, WindowsService?> findService)
    {
        _valueKeys = valueKeys;
        _uninstallKey = uninstallKey;
        _settingsKeys = settingsKeys;
        _findService = findService;
    }

    public static RegistryGuard Windows { get; } = new(
        [StartupManager.RunKey],
        InstalledPrograms.UninstallKey,
        CheatCatalog.SettingsKeys,
        name => WindowsServices.Find(name, Environment.GetFolderPath(Environment.SpecialFolder.Windows)));

    /// <param name="removedTogether">Aynı bulguda kaldırılan dosya ve klasörler.</param>
    public GuardResult CanRemove(CleanupTarget target, IReadOnlyList<string>? removedTogether = null) => target switch
    {
        RegistryValueTarget value when value.ValueName.Length > 0 && _valueKeys.Contains(value.KeyPath, StringComparer.OrdinalIgnoreCase) =>
            GuardResult.Ok,
        RegistryKeyTarget key when IsUninstallEntry(key.KeyPath) || IsCheatSetting(key) => GuardResult.Ok,
        ScheduledTaskTarget task when IsOwnTask(task.TaskPath) => GuardResult.Ok,
        ServiceTarget service when IsPlainName(service.ServiceName)
            && !AntiCheat.Contains(service.ServiceName)
            && IsUselessService(service.ServiceName, removedTogether ?? []) => GuardResult.Ok,
        _ => GuardResult.No("Bu kayıt korunuyor."),
    };

    /// <summary>Yüklü uygulamalar listesinin tam bir altındaki kayıt; listenin kendisi ya da daha derini değil.</summary>
    private bool IsUninstallEntry(string keyPath) =>
        keyPath.StartsWith(_uninstallKey + "\\", StringComparison.OrdinalIgnoreCase) && IsPlainName(keyPath[(_uninstallKey.Length + 1)..]);

    private bool IsCheatSetting(RegistryKeyTarget key) => key.Hive == RegistryHive.CurrentUser && _settingsKeys.Contains(key.KeyPath);

    private static bool IsOwnTask(string taskPath) =>
        taskPath.StartsWith('\\')
        && taskPath.Length > 1
        && !taskPath.StartsWith(@"\Microsoft\", StringComparison.OrdinalIgnoreCase)
        && !AntiCheat.Contains(taskPath[(taskPath.LastIndexOf('\\') + 1)..]);

    /// <summary>
    /// Programı diskte kalmamış, programı da aynı anda kaldırılan ya da bilinen bir hile aracına ait hizmet.
    /// Programının yeri anlaşılamayan hizmete dokunulmaz.
    /// </summary>
    private bool IsUselessService(string name, IReadOnlyList<string> removedTogether)
    {
        if (CheatCatalog.Tools.Any(tool => tool.OwnsService(name)) || _findService(name) is not { } service)
        {
            return true;
        }

        return service.ExecutablePath is { } program
            && (LocalFile.Check(program) == Presence.Missing || removedTogether.Any(path => PathGuard.IsSameOrInside(program, path)));
    }

    private static bool IsPlainName(string name) => !string.IsNullOrWhiteSpace(name) && !name.Contains('\\', StringComparison.Ordinal);
}
