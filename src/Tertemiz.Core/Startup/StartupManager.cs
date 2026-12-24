using System.Buffers.Binary;
using System.Security;
using Microsoft.Win32;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;

namespace Tertemiz.Core.Startup;

/// <summary>
/// Açılışta başlayan programları listeler, açıp kapatır. Kapatma, Görev Yöneticisi'nin kullandığı yöntemle yapılır:
/// girdi silinmez, yalnızca "devre dışı" işaretlenir ve oradan da geri açılabilir.
/// </summary>
public sealed class StartupManager
{
    internal const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedRoot = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved";

    private static readonly RegistryStartupLocation[] WindowsLocations =
    [
        new(RegistryHive.CurrentUser, RegistryView.Registry64, RunKey, ApprovedRoot + @"\Run"),
        new(RegistryHive.LocalMachine, RegistryView.Registry64, RunKey, ApprovedRoot + @"\Run"),
        new(RegistryHive.LocalMachine, RegistryView.Registry32, RunKey, ApprovedRoot + @"\Run32"),
    ];

    private readonly KnownPaths _paths;
    private readonly IReadOnlyList<RegistryStartupLocation> _locations;
    private readonly string _folderApprovedKey;

    public StartupManager(KnownPaths paths)
        : this(paths, WindowsLocations, ApprovedRoot + @"\StartupFolder")
    {
    }

    /// <summary>Testler gerçek başlangıç listesine dokunmasın diye kayıt defteri yerleri dışarıdan verilebilir.</summary>
    internal StartupManager(KnownPaths paths, IReadOnlyList<RegistryStartupLocation> locations, string folderApprovedKey)
    {
        _paths = paths;
        _locations = locations;
        _folderApprovedKey = folderApprovedKey;
    }

    public IReadOnlyList<StartupEntry> List(IReadOnlyList<ScheduledTask> tasks)
    {
        ArgumentNullException.ThrowIfNull(tasks);
        var entries = new List<StartupEntry>();
        foreach (RegistryStartupLocation location in _locations)
        {
            ReadRegistry(location, entries);
        }

        ReadFolder(_paths.Startup, RegistryHive.CurrentUser, entries);
        ReadFolder(_paths.CommonStartup, RegistryHive.LocalMachine, entries);

        foreach (ScheduledTask task in tasks.Where(task => task.StartsAtLogon && task.Command is not null))
        {
            entries.Add(new StartupEntry
            {
                Id = "gorev:" + task.Path,
                Name = task.Name,
                Source = StartupSource.ScheduledTask,
                Command = Join(task.Command, task.Arguments),
                ExecutablePath = CommandLine.ExecutablePath(task.Command),
                Enabled = task.Enabled,
                RequiresAdmin = true,
                ItemPath = task.Path,
            });
        }

        return entries;
    }

    /// <summary>Girdiyi açar ya da kapatır. İzin yoksa ya da yazılamazsa yanlış döner.</summary>
    public bool SetEnabled(StartupEntry entry, bool enabled)
    {
        ArgumentNullException.ThrowIfNull(entry);
        switch (entry.Source)
        {
            case StartupSource.ScheduledTask:
                return entry.ItemPath is { } taskPath && ScheduledTasks.SetEnabled(taskPath, enabled);
            case StartupSource.Folder:
                RegistryHive hive = entry.RequiresAdmin ? RegistryHive.LocalMachine : RegistryHive.CurrentUser;
                return entry.ItemPath is { } file
                    && WriteState(hive, _folderApprovedKey, Path.GetFileName(file), enabled);
            default:
                return entry.Location is { } location && WriteState(location.Hive, location.ApprovedKey, entry.Name, enabled);
        }
    }

    private static void ReadRegistry(RegistryStartupLocation location, List<StartupEntry> entries)
    {
        try
        {
            using RegistryKey root = RegistryKey.OpenBaseKey(location.Hive, location.View);
            using RegistryKey? run = root.OpenSubKey(location.RunKey);
            foreach (string name in run?.GetValueNames() ?? [])
            {
                if (name.Length == 0 || run!.GetValue(name) is not string command)
                {
                    continue;
                }

                entries.Add(new StartupEntry
                {
                    Id = $"{location.Hive}/{location.View}:{name}",
                    Name = name,
                    Source = StartupSource.Registry,
                    Command = command,
                    ExecutablePath = CommandLine.HostedLibraryPath(command) ?? CommandLine.ExecutablePath(command),
                    Enabled = ReadState(location.Hive, location.ApprovedKey, name),
                    RequiresAdmin = location.Hive == RegistryHive.LocalMachine,
                    Location = location,
                });
            }
        }
        catch (Exception error) when (error is SecurityException or UnauthorizedAccessException or IOException)
        {
            // Okunamayan liste atlanır.
        }
    }

    private void ReadFolder(string folder, RegistryHive hive, List<StartupEntry> entries)
    {
        foreach (WalkEntry file in DirectoryWalker.List(folder))
        {
            if (file.IsDirectory || file.Name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            ShortcutFile? shortcut = file.Name.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? ShortcutFile.Read(file.Path) : null;
            string? target = shortcut is null ? file.Path : shortcut.Target;
            entries.Add(new StartupEntry
            {
                Id = "klasor:" + file.Path,
                Name = Path.GetFileNameWithoutExtension(file.Name),
                Source = StartupSource.Folder,
                Command = target is null ? null : Join(target, shortcut?.Arguments),
                ExecutablePath = target,
                Enabled = ReadState(hive, _folderApprovedKey, file.Name),
                RequiresAdmin = hive == RegistryHive.LocalMachine,
                ItemPath = file.Path,
            });
        }
    }

    /// <summary>
    /// İlk bayt tekse kapalı, çiftse açık. Kayıt yoksa girdi hiç kapatılmamıştır.
    /// 32 bitlik programların durumu da 64 bitlik görünümde durur.
    /// </summary>
    private static bool ReadState(RegistryHive hive, string approvedKey, string name)
    {
        try
        {
            using RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using RegistryKey? key = root.OpenSubKey(approvedKey);
            return key?.GetValue(name) is not byte[] { Length: > 0 } state || (state[0] & 1) == 0;
        }
        catch (Exception error) when (error is SecurityException or UnauthorizedAccessException or IOException)
        {
            return true;
        }
    }

    private static bool WriteState(RegistryHive hive, string approvedKey, string name, bool enabled)
    {
        const int StateLength = 12;
        byte[] state = new byte[StateLength];
        state[0] = (byte)(enabled ? 2 : 3);
        if (!enabled)
        {
            BinaryPrimitives.WriteInt64LittleEndian(state.AsSpan(4), DateTime.UtcNow.ToFileTimeUtc());
        }

        try
        {
            using RegistryKey root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
            using RegistryKey key = root.CreateSubKey(approvedKey, writable: true);
            key.SetValue(name, state, RegistryValueKind.Binary);
            return true;
        }
        catch (Exception error) when (error is SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    private static string Join(string? command, string? arguments) =>
        string.IsNullOrWhiteSpace(arguments) ? command ?? "" : $"{command} {arguments}";
}
