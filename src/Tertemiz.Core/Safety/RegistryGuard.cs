using Microsoft.Win32;
using Tertemiz.Core.Inventory;
using Tertemiz.Core.Model;
using Tertemiz.Core.Scanning.Cheats;
using Tertemiz.Core.Startup;

namespace Tertemiz.Core.Safety;

/// <summary>
/// Dosya dışındaki silmelerin son kapısı. Yalnızca bu uygulamanın önerdiği türden kayıtlara izin verir: açılış kaydı,
/// yüklü uygulama kaydı, bilinen hile aracının ayarı, Windows'a ait olmayan görev ve hizmet. Genel bir "kayıt defteri
/// temizliği" bilerek yapılmaz: hız kazandırmaz, program bozar.
/// </summary>
public sealed class RegistryGuard
{
    private readonly IReadOnlyList<string> _valueKeys;
    private readonly string _uninstallKey;
    private readonly IReadOnlySet<string> _settingsKeys;

    /// <summary>Testler kendi geçici anahtarlarını verebilir.</summary>
    internal RegistryGuard(IReadOnlyList<string> valueKeys, string uninstallKey, IReadOnlySet<string> settingsKeys)
    {
        _valueKeys = valueKeys;
        _uninstallKey = uninstallKey;
        _settingsKeys = settingsKeys;
    }

    public static RegistryGuard Windows { get; } =
        new([StartupManager.RunKey], InstalledPrograms.UninstallKey, CheatCatalog.SettingsKeys);

    public GuardResult CanRemove(CleanupTarget target) => target switch
    {
        RegistryValueTarget value when value.ValueName.Length > 0 && _valueKeys.Contains(value.KeyPath, StringComparer.OrdinalIgnoreCase) =>
            GuardResult.Ok,
        RegistryKeyTarget key when IsUninstallEntry(key.KeyPath) || IsCheatSetting(key) => GuardResult.Ok,
        ScheduledTaskTarget task when IsOwnTask(task.TaskPath) => GuardResult.Ok,
        ServiceTarget service when IsPlainName(service.ServiceName) && !AntiCheat.Contains(service.ServiceName) => GuardResult.Ok,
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

    private static bool IsPlainName(string name) => !string.IsNullOrWhiteSpace(name) && !name.Contains('\\', StringComparison.Ordinal);
}
