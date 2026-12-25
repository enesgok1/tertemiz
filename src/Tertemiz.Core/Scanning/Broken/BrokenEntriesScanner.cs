using System.Globalization;
using Microsoft.Win32;
using Tertemiz.Core.Inventory;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;
using Tertemiz.Core.Startup;

namespace Tertemiz.Core.Scanning.Broken;

/// <summary>
/// Artık var olmayan bir dosyayı gösteren kısayolları, açılış kayıtlarını, görevleri, kaldırma kayıtlarını ve hizmetleri
/// bulur. Dosyanın yokluğundan emin olunamıyorsa (ağ yolu, takılı olmayan disk) hiçbir şey önerilmez.
/// </summary>
public sealed class BrokenEntriesScanner : IScanner
{
    public string Activity => "Bozuk kısayollar ve kayıtlar aranıyor";

    public IEnumerable<Finding> Scan(ScanContext context, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(context);
        InventorySources sources = context.Inventory.Sources;
        return
        [
            .. Shortcuts(context, cancellation),
            .. sources.Startup.Select(DescribeStartup).OfType<Finding>(),
            .. sources.Tasks.Select(DescribeTask).OfType<Finding>(),
            .. sources.Programs.Select(DescribeProgram).OfType<Finding>(),
            .. sources.Services.Select(service => DescribeService(service, context.Paths.Windows)).OfType<Finding>(),
        ];
    }

    private static IEnumerable<Finding> Shortcuts(ScanContext context, CancellationToken cancellation)
    {
        foreach (ShortcutFileEntry entry in ShortcutPlaces.Files(context.Paths))
        {
            cancellation.ThrowIfCancellationRequested();
            WalkEntry file = entry.File;
            string? reason = entry switch
            {
                _ when entry.HasExtension(".lnk") =>
                    MissingTarget(file.Path, context.Paths) is { } target ? $"Gösterdiği dosya artık yok: {target}" : null,
                _ when entry.HasExtension(".url") && IsForRemovedSteamGame(file, context.Inventory.Sources) =>
                    "Bu kısayolun açtığı Steam oyunu artık kurulu değil.",
                _ => null,
            };

            if (reason is not null)
            {
                yield return new Finding
                {
                    Key = "kisayol:" + file.Path.ToUpperInvariant(),
                    Category = FindingCategory.BrokenEntries,
                    Title = Path.GetFileNameWithoutExtension(file.Name),
                    Label = "Kısayol",
                    About = "Bir programı, oyunu ya da dosyayı açan simge.",
                    Reason = reason,
                    Effect = "Yalnızca simge gider. Zaten hiçbir şey açmıyordu.",
                    Location = file.Path,
                    LastActivity = file.NewestUtc.ToLocalTime(),
                    Risk = RiskLevel.Safe,
                    Recommended = true,
                    RequiresAdmin = entry.IsShared,
                    Targets = [new PathsTarget([new ScopedPath(file.Path, entry.Root, file.Length)], RemovalMethod.Quarantine)],
                };
            }
        }
    }

    /// <summary>Kısayolun kayıp hedefi. Hedef yerindeyse ya da yokluğundan emin olunamıyorsa null.</summary>
    private static string? MissingTarget(string shortcutPath, KnownPaths paths)
    {
        if (ShortcutFile.Read(shortcutPath) is not { IsAdvertised: false, Target: { } target }
            // Windows'un kendi bileşenleri isteğe bağlı özellik olarak açılıp kapanabilir.
            || PathGuard.IsSameOrInside(target, paths.Windows)
            || LocalFile.Check(target) != Presence.Missing)
        {
            return null;
        }

        // 32 bitlik kurulumlar "Program Files" yazıp dosyayı "Program Files (x86)" altına koyabiliyor.
        string? other = Swap(target, paths.ProgramFiles, paths.ProgramFilesX86) ?? Swap(target, paths.ProgramFilesX86, paths.ProgramFiles);
        return other is null || LocalFile.Check(other) == Presence.Missing ? target : null;
    }

    private static string? Swap(string path, string from, string to) =>
        PathGuard.IsSameOrInside(path, from) ? to + path[from.Length..] : null;

    private static bool IsForRemovedSteamGame(WalkEntry file, InventorySources sources)
    {
        // Steam yoksa ya da bir kitaplığın diski takılı değilse oyunun kaldırıldığı söylenemez.
        if (sources.SteamLibraries.Count == 0 || sources.SteamLibraryMissing || ReadSteamAppId(file) is not { } appId)
        {
            return false;
        }

        return !sources.Games.Any(game => game.AppId == appId);
    }

    private static string? ReadSteamAppId(WalkEntry file)
    {
        const int LargestShortcut = 16 * 1024;
        const string Prefix = "URL=steam://rungameid/";
        if (file.Length > LargestShortcut)
        {
            return null;
        }

        try
        {
            string? line = File.ReadLines(file.Path).FirstOrDefault(line => line.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase));

            // Steam'e elle eklenen programların numarası çok daha uzundur; onlar kitaplık listesinde görünmez.
            return int.TryParse(line?[Prefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out int id)
                ? id.ToString(CultureInfo.InvariantCulture)
                : null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static Finding? DescribeStartup(StartupEntry entry) =>
        entry is { Source: StartupSource.Registry, Location: { } location, ExecutablePath: { } path }
        && LocalFile.Check(path) == Presence.Missing
            ? new Finding
            {
                Key = "acilis:" + entry.Id,
                Category = FindingCategory.BrokenEntries,
                Title = entry.Name,
                Label = "Açılış kaydı",
                About = "Bilgisayar açılınca bir programı kendiliğinden başlatan ayar.",
                Reason = "Windows her açılışta bu programı başlatmaya çalışıyor ama dosyası artık yok.",
                Effect = "Windows olmayan programı aramayı bırakır. Hiçbir program silinmez.",
                Location = path,
                Risk = RiskLevel.Safe,
                Recommended = true,
                RequiresAdmin = entry.RequiresAdmin,
                Targets = [new RegistryValueTarget(location.Hive, location.View, location.RunKey, entry.Name)],
            }
            : null;

    private static Finding? DescribeTask(ScheduledTask task)
    {
        string? path = CommandLine.HostedLibraryPath($"{task.Command} {task.Arguments}") ?? CommandLine.ExecutablePath(task.Command);
        return LocalFile.Check(path) != Presence.Missing || AntiCheat.Contains(task.Name)
            ? null
            : new Finding
            {
                Key = "gorev:" + task.Path,
                Category = FindingCategory.BrokenEntries,
                Title = task.Name,
                Label = "Zamanlanmış görev",
                About = "Bir programı belli zamanlarda kendiliğinden çalıştıran ayar.",
                Reason = "Windows bu programı kendiliğinden çalıştırmayı deniyor ama dosyası artık yok.",
                Effect = "Windows olmayan programı çalıştırmayı denemez. Hiçbir program silinmez.",
                Location = path,
                Risk = RiskLevel.Safe,
                Recommended = true,
                RequiresAdmin = true,
                Targets = [new ScheduledTaskTarget(task.Path)],
            };
    }

    private static Finding? DescribeProgram(InstalledProgram program)
    {
        bool isGone = program is { IsWindowsInstaller: false, IsHidden: false }
            && LocalFile.Check(program.UninstallerPath) == Presence.Missing
            && IsMissingOrUnknown(program.InstallLocation)
            && IsMissingOrUnknown(program.IconPath);
        return !isGone
            ? null
            : new Finding
            {
                Key = $"program:{program.Hive}/{program.View}:{program.KeyPath}",
                Category = FindingCategory.BrokenEntries,
                Title = program.Name,
                Label = "Yüklü uygulama kaydı",
                About = "Windows Ayarları'ndaki yüklü uygulamalar listesinde bir satır.",
                Reason = "Program bilgisayarda yok ama Windows'un yüklü uygulamalar listesinde duruyor.",
                Effect = "Satır listeden kalkar. Hiçbir program silinmez.",
                Location = program.InstallLocation ?? program.UninstallerPath,
                Risk = RiskLevel.Safe,
                Recommended = true,
                RequiresAdmin = program.Hive == RegistryHive.LocalMachine,
                Targets = [new RegistryKeyTarget(program.Hive, program.View, program.KeyPath)],
            };
    }

    /// <summary>Kayıtta hiç yazmıyorsa sorun değil; yazıyorsa kesin olarak yok olmalı (takılı olmayan disk "yok" sayılmaz).</summary>
    private static bool IsMissingOrUnknown(string? path) => path is null || LocalFile.Check(path) == Presence.Missing;

    private static Finding? DescribeService(WindowsService service, string windowsFolder) =>
        service.ExecutablePath is { } path
        && !PathGuard.IsSameOrInside(path, windowsFolder)
        && LocalFile.Check(path) == Presence.Missing
        && !AntiCheat.Contains(service.Name)
        && !AntiCheat.Contains(Path.GetFileNameWithoutExtension(path))
            ? new Finding
            {
                Key = "hizmet:" + service.Name,
                Category = FindingCategory.BrokenEntries,
                Title = service.DisplayName,
                Label = service.IsDriver ? "Sürücü kaydı" : "Hizmet kaydı",
                About = service.IsDriver
                    ? "Bir donanımı ya da programı Windows'a tanıtan parçanın kaydı."
                    : "Arka planda kendiliğinden çalışan bir programın kaydı.",
                Reason = service.IsDriver
                    ? "Dosyası artık yok, Windows'ta yalnızca kaydı kalmış."
                    : "Bu programın dosyası artık yok, Windows'ta yalnızca kaydı kalmış.",
                Effect = "Windows olmayan dosyayı aramayı bırakır. Hiçbir program silinmez.",
                Location = path,
                Risk = RiskLevel.Review,
                RequiresAdmin = true,
                Targets = [new ServiceTarget(service.Name)],
            }
            : null;
}
