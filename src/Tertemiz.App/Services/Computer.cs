using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.Win32;
using Tertemiz.Core.Cleaning;
using Tertemiz.Core.Files;
using Tertemiz.Core.Inventory;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Programs;
using Tertemiz.Core.Safety;
using Tertemiz.Core.Scanning;
using Tertemiz.Core.Scanning.Broken;
using Tertemiz.Core.Scanning.Cheats;
using Tertemiz.Core.Scanning.Junk;
using Tertemiz.Core.Scanning.Leftovers;
using Tertemiz.Core.Scanning.Personal;
using Tertemiz.Core.Security;
using Tertemiz.Core.Settings;
using Tertemiz.Core.Space;
using Tertemiz.Core.Startup;

namespace Tertemiz.App.Services;

/// <summary>Gerçek bilgisayar.</summary>
public sealed class Computer : IComputer
{
    private readonly KnownPaths _paths;
    private readonly PathGuard _guard;
    private readonly SettingsStore _settings;
    private readonly HistoryStore _history;
    private readonly QuarantineStore _quarantine;
    private readonly StartupAdvisor _startupAdvisor;
    private readonly ProgramShortcuts _shortcuts;
    private readonly UsageLog _usage;
    private readonly SpaceNotes _spaceNotes;

    public Computer(KnownPaths paths)
    {
        _paths = paths;
        _guard = new PathGuard(paths);
        _settings = new SettingsStore(paths);
        _history = new HistoryStore(paths);
        _quarantine = new QuarantineStore(paths, _guard);
        _startupAdvisor = new StartupAdvisor(paths);
        _shortcuts = new ProgramShortcuts(paths, ProgramPath);
        _usage = new UsageLog(paths);
        _spaceNotes = new SpaceNotes(paths);
        Settings = _settings.Read();
        DefaultSearchFolders = DuplicateFinder.DefaultFolders(paths);
    }

    public bool IsElevated => KnownPaths.IsElevated;

    public AppSettings Settings { get; }

    public IReadOnlyList<string> DefaultSearchFolders { get; }

    /// <summary>Tertemiz.exe'nin tam yolu.</summary>
    private static string ProgramPath => Environment.ProcessPath ?? throw new InvalidOperationException("Programın yolu okunamadı.");

    public bool SaveSettings() => _settings.Write(Settings);

    public Task<bool> ApplyReminderAsync(ReminderFrequency frequency) =>
        Task.Run(() => ReminderTask.Apply(frequency, ProgramPath, DateTime.Now));

    public Task MaintainAsync()
    {
        (int days, ReminderFrequency reminder) = (Settings.QuarantineDays, Settings.Reminder);
        return Task.Run(() =>
        {
            if (days != 0)
            {
                _quarantine.DeleteOlderThan(DateTime.UtcNow.AddDays(-days));
            }

            if (reminder != ReminderFrequency.Off && !ReminderTask.Opens(ProgramPath))
            {
                ReminderTask.Apply(reminder, ProgramPath, DateTime.Now);
            }

            _shortcuts.Repair();
            RecordUsage(DriveUsage.ReadAll(_paths));
        });
    }

    public Task<IReadOnlyList<ShortcutPlace>> ReadShortcutsAsync() => Task.Run(_shortcuts.Read);

    public Task<bool> SetShortcutAsync(ShortcutPlace place, bool wanted) => Task.Run(() => _shortcuts.Set(place, wanted));

    public Task<IReadOnlyList<DriveUsage>> ReadDrivesAsync() => Task.Run(() => DriveUsage.ReadAll(_paths));

    public Task<ScanResult> ScanAsync(IProgress<ScanProgress> progress, CancellationToken cancellation) => RunScannersAsync(
        [
            new CheatScanner(),
            new LeftoverScanner(),
            new BrokenEntriesScanner(),
            new JunkScanner(),
            new OldDownloadsScanner(),
            new RecycleBinScanner(),
        ],
        progress,
        cancellation);

    public Task<ScanResult> FindCheatsAsync(IProgress<ScanProgress> progress, CancellationToken cancellation) =>
        RunScannersAsync([new CheatScanner()], progress, cancellation);

    private Task<ScanResult> RunScannersAsync(
        IReadOnlyList<IScanner> scanners, IProgress<ScanProgress> progress, CancellationToken cancellation)
    {
        var options = new ScanOptions
        {
            LeftoverAgeDays = Settings.LeftoverAgeDays,
            DownloadAgeDays = Settings.DownloadAgeDays,
            IgnoredKeys = ReadIgnoredKeys(),
        };
        return new ScanEngine(_paths, _guard, scanners).RunAsync(options, progress, cancellation);
    }

    public Task<RunningProcesses> ReadRunningProgramsAsync() => Task.Run(RunningProcesses.Capture);

    public Task<CleanupPlan> PlanAsync(IReadOnlyList<Finding> selected) => Task.Run(() => CleanupPlan.Create(selected, IsElevated));

    public async Task<CleanupReport> CleanAsync(CleanupPlan plan, IProgress<CleanupProgress> progress, CancellationToken cancellation)
    {
        CleanupReport report = await new CleanupEngine(_guard, _quarantine).RunAsync(plan, progress, cancellation);
        TryWrite(() => _history.Add(report), "Geçmiş");
        return report;
    }

    public Task<DefenderResult> ScanWithDefenderAsync(string path, CancellationToken cancellation) =>
        new DefenderScan(_paths).RunAsync(path, cancellation);

    public Task<IReadOnlyList<QuarantineEntry>> ReadQuarantineAsync() => Task.Run(_quarantine.List);

    public Task<RestoreResult> RestoreAsync(QuarantineEntry entry) => RunToEndAsync(() => _quarantine.Restore(entry));

    public Task<DeletionSummary> DeleteAsync(QuarantineEntry entry) => RunToEndAsync(() => _quarantine.Delete(entry));

    public Task<CleanupHistory> ReadHistoryAsync() => Task.Run(_history.Read);

    public Task<bool> ClearHistoryAsync() => Task.Run(() =>
    {
        try
        {
            _history.Clear();
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    });

    public Task<IReadOnlyList<LargeFile>> FindLargeFilesAsync(
        long minimumBytes, IProgress<SearchProgress> progress, CancellationToken cancellation) =>
        Task.Run(() => new LargeFileFinder(_paths, ReadFileScope(cancellation)).Find(minimumBytes, progress, cancellation), cancellation);

    public Task<bool> CanSearchAsync(string folder) => Task.Run(() => ReadFileScope(CancellationToken.None).CanSearch(folder));

    public Task<IReadOnlyList<DuplicateGroup>> FindDuplicatesAsync(
        IReadOnlyList<string> folders, long minimumBytes, IProgress<SearchProgress> progress, CancellationToken cancellation) =>
        Task.Run(
            () => new DuplicateFinder(_paths, ReadFileScope(cancellation)).Find(folders, minimumBytes, progress, cancellation), cancellation);

    public Task<SpaceOverview> ReadSpaceAsync() => Task.Run(() =>
    {
        IReadOnlyList<DriveUsage> drives = DriveUsage.ReadAll(_paths);
        RecordUsage(drives);
        DateOnly today = DateOnly.FromDateTime(DateTime.Now);
        return new SpaceOverview(
            [.. drives.Select(drive => new DriveTrend(drive, _usage.FindChange(drive, today)))],
            DiskHealth.ReadAll(),
            WindowsSpace.Read(_paths, CancellationToken.None));
    });

    public Task<ComparedMap> MapDriveAsync(DriveUsage drive, IProgress<SearchProgress> progress, CancellationToken cancellation) =>
        Task.Run(
            () =>
            {
                // Sayfa açıldıktan sonra doluluk değişmiş olabilir.
                DriveUsage current = DriveUsage.ReadAll(_paths).FirstOrDefault(found => found.Name == drive.Name) ?? drive;
                SpaceMap map = SpaceMapper.Read(_paths, current, progress, cancellation);
                var history = new SpaceHistory(_paths);
                PastMap? before = history.FindBaseline(map);
                TryWrite(() => history.Add(map), "Harita özeti");
                return new ComparedMap(map, before);
            },
            cancellation);

    public string? DescribePlace(string path) => _spaceNotes.Describe(path);

    public Task<Hibernation> SetHibernationAsync(bool isOn) =>
        Task.Run(() => isOn ? Hibernation.TurnOnAsync(_paths) : Hibernation.TurnOffAsync(_paths));

    public Task<AppList> ReadAppsAsync(IProgress<double> progress) =>
        Task.Run(() => new AppCatalog(_paths, _guard, KnownPaths.IsElevated && !KnownPaths.IsElevatedSilently).Read(progress));

    public Task<bool> StartUninstallAsync(InstalledApp app)
    {
        ArgumentNullException.ThrowIfNull(app);

        // Windows'un yönetici sorusu ekrandayken pencere donmasın diye arkada.
        return Task.Run(() => app.Uninstall.Target is { } target
            && Start(new ProcessStartInfo(target, app.Uninstall.Arguments) { UseShellExecute = true }));
    }

    public Task WaitUntilRemovedAsync(InstalledApp app, CancellationToken cancellation) =>
        Task.Run(() => UninstallWatch.WaitAsync(app, TimeSpan.FromSeconds(1), cancellation), cancellation);

    public Task<IReadOnlyList<Finding>> FindAppLeftoversAsync(InstalledApp app, CancellationToken cancellation) =>
        RemovedApp.FindLeftoversAsync(_paths, _guard, app, ReadIgnoredKeys(), cancellation);

    public Task<IReadOnlyList<StartupInfo>> ReadStartupAsync() => Task.Run<IReadOnlyList<StartupInfo>>(
        () => [.. new StartupManager(_paths).List(ScheduledTasks.List()).AsParallel().AsOrdered().Select(_startupAdvisor.Describe)]);

    public Task<bool> SetStartupAsync(StartupEntry entry, bool enabled) => Task.Run(() => new StartupManager(_paths).SetEnabled(entry, enabled));

    /// <summary>Tertemiz'in kendisi sayılmaz: ölçüm sürerken açılış listesini de okuduğu için olduğundan yorucu görünürdü.</summary>
    public async Task<IReadOnlyList<ProgramUsage>> MeasureProgramsAsync()
    {
        IReadOnlyList<ProgramUsage> programs =
            await Task.Run(() => ProcessUsage.MeasureAsync(_paths, TimeSpan.FromSeconds(1), CancellationToken.None));
        return [.. programs.Where(program => !ProgramPath.Equals(program.Path, StringComparison.OrdinalIgnoreCase))];
    }

    public long MemoryOf(StartupEntry entry, IReadOnlyList<ProgramUsage> usage) => _startupAdvisor.MemoryOf(entry, usage);

    public Task<IReadOnlyList<ProtectionCheck>> CheckProtectionAsync() =>
        Task.Run(() => ProtectionReport.Create(ProtectionState.Read(new HostsFile(_paths)), DateTime.Now));

    public Task<IReadOnlyList<CaughtThreat>?> ReadThreatsAsync() => Task.Run(ThreatHistory.Read);

    public Task<bool> RemoveExclusionAsync(DefenderExclusion exclusion) =>
        Task.Run(() => DefenderExclusions.RemoveAsync(exclusion, CancellationToken.None));

    public Task<bool> DisableHostsEntryAsync(HostsEntry entry) => Task.Run(() => new HostsFile(_paths).Disable(entry, DateTime.Now));

    public bool Open(string target)
    {
        ArgumentNullException.ThrowIfNull(target);

        // Yalnızca Windows'un kendi ayar programı çalıştırılır; taramada bulunan bir dosya buradan asla açılmaz.
        bool isProgram = target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
        string path = isProgram ? Path.Combine(_paths.Windows, "System32", Path.GetFileName(target)) : target;
        return (isProgram || !File.Exists(path)) && Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    public bool OpenAppFolder()
    {
        try
        {
            // Henüz bir ayar değişmediyse ve temizlik yapılmadıysa klasör yoktur.
            Directory.CreateDirectory(_paths.AppHome);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return false;
        }

        return Start(new ProcessStartInfo(_paths.AppHome) { UseShellExecute = true });
    }

    public bool ShowInFolder(string path) => Path.Exists(path)
        && Start(new ProcessStartInfo(Path.Combine(_paths.Windows, "explorer.exe"), $"/select,\"{path}\""));

    public bool CopyText(string text)
    {
        try
        {
            Clipboard.SetDataObject(text, copy: true);
            return true;
        }
        catch (ExternalException)
        {
            // Panoyu o anda başka bir program tutuyor.
            return false;
        }
    }

    public string? PickFolder()
    {
        var dialog = new OpenFolderDialog { Title = "Kopya aranacak klasörü seç" };
        return dialog.ShowDialog() == true ? dialog.FolderName : null;
    }

    public bool RestartElevated(PageKind page)
    {
        var start = new ProcessStartInfo(ProgramPath) { UseShellExecute = true, Verb = "runas" };
        foreach (string argument in LaunchOptions.ForRestart(page, Environment.ProcessId))
        {
            start.ArgumentList.Add(argument);
        }

        if (!Start(start))
        {
            return false;
        }

        Application.Current.Shutdown();
        return true;
    }

    /// <summary>
    /// İş yarıda kalmaz: o sırada pencere kapatılırsa program, iş bitene kadar arkada açık kalır.
    /// Task.Run'daki iş ise program kapanırken olduğu yerde kesilir.
    /// </summary>
    private static Task<T> RunToEndAsync<T>(Func<T> work)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                completion.SetResult(work());
            }
            catch (Exception error)
            {
                // Bekleyene iletilir; burada bırakılırsa programın tamamı kapanır.
                completion.SetException(error);
            }
        });
        thread.Start();
        return completion.Task;
    }

    private void RecordUsage(IReadOnlyList<DriveUsage> drives) =>
        TryWrite(() => _usage.Record(drives, DateOnly.FromDateTime(DateTime.Now)), "Doluluk");

    /// <summary>İş yapıldı, yalnızca kaydı yazılıyor. Yazılamazsa bunun için kullanıcıya "olmadı" denmez.</summary>
    private static void TryWrite(Action write, string what)
    {
        try
        {
            write();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Trace.TraceError($"{what} yazılamadı: {error}");
        }
    }

    private HashSet<string> ReadIgnoredKeys() => Settings.Ignored.Select(item => item.Key).ToHashSet();

    /// <summary>Kurulu programlar arada değişebildiği için her aramada yeniden okunur.</summary>
    private FileScope ReadFileScope(CancellationToken cancellation) => new(_paths, _guard, InventorySources.Read(_paths, cancellation));

    /// <summary>Program açılamazsa ya da kullanıcı yönetici sorusuna hayır derse yanlış döner.</summary>
    private static bool Start(ProcessStartInfo start)
    {
        try
        {
            using Process? process = Process.Start(start);
            return true;
        }
        catch (Exception error) when (error is Win32Exception or FileNotFoundException)
        {
            return false;
        }
    }
}
