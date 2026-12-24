using System.Globalization;
using System.Security;
using Microsoft.Win32;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;
using Tertemiz.Core.Storage;

namespace Tertemiz.Core.Cleaning;

/// <summary>
/// Silinenlerin bir süre saklandığı yer. Her bulgu kendi klasöründe, neyin nereden alındığını anlatan bir kayıtla durur.
/// Kayıt her zaman taşımadan önce yazılır: bilgisayar o anda kapansa bile alınanların nereye ait olduğu bilinir.
/// </summary>
public sealed class QuarantineStore
{
    private const string StoreName = "Karantina";
    private const string RecordName = "kayit.json";
    private const string DateFormat = "yyyyMMdd-HHmmss";

    private readonly PathGuard _guard;
    private readonly RegistryGuard _registryGuard;
    private readonly KnownPaths _paths;
    private readonly bool _isElevated;
    private readonly string _userStore;
    private readonly string _adminStore;

    public QuarantineStore(KnownPaths paths, PathGuard guard)
        : this(paths, guard, RegistryGuard.Windows, KnownPaths.IsElevated)
    {
    }

    internal QuarantineStore(KnownPaths paths, PathGuard guard, RegistryGuard registryGuard, bool isElevated)
    {
        _paths = paths;
        _guard = guard;
        _registryGuard = registryGuard;
        _isElevated = isElevated;
        _userStore = Path.Combine(paths.AppHome, StoreName);
        _adminStore = Path.Combine(paths.ElevatedAppHome, StoreName);
    }

    /// <summary>Bulgunun parçalarını yerinden alıp karantinaya koyar. Alınamayan parça yerinde kalır.</summary>
    public DeletionSummary Take(Finding finding, DateTime nowUtc, CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(finding);

        string folder = Path.Combine(CreateStore(), NewFolderName(nowUtc));
        var summary = new DeletionSummary();
        var steps = new List<Step>();
        string[] removedPaths =
        [
            .. finding.Targets.OfType<PathsTarget>()
                .SelectMany(target => target.Items)
                .Where(item => _guard.CanRemove(item.Path, item.ScopeRoot).Allowed)
                .Select(item => item.Path),
        ];
        foreach (CleanupTarget target in finding.Targets)
        {
            summary = summary.Add(target is PathsTarget paths
                ? PlanFiles(paths, folder, steps)
                : PlanRecord(target, removedPaths, steps));
        }

        if (steps.Count == 0)
        {
            return summary;
        }

        var record = new QuarantineRecord(finding.Title, finding.Category, nowUtc, [.. steps.Select(step => step.Item)]);
        Save(folder, record);

        var taken = new List<QuarantineItem>();
        try
        {
            foreach (Step step in steps)
            {
                cancellation.ThrowIfCancellationRequested();
                DeletionSummary result = Execute(step, cancellation);
                summary = summary.Add(result);
                if (result.Deleted > 0)
                {
                    taken.Add(step.Item);
                }
            }
        }
        catch (OperationCanceledException)
        {
            summary = summary.Add(DeletionSummary.Stopped);
        }
        finally
        {
            // Yarıda kesilse de kayıtta yalnızca gerçekten alınanlar kalır.
            Update(folder, record, taken);
        }

        return summary;
    }

    /// <summary>Karantinadakiler, en yenisi başta.</summary>
    public IReadOnlyList<QuarantineEntry> List() =>
    [
        .. Stores()
            .SelectMany(store => Folders(store)
                .Select(folder => (Folder: folder, Record: WithoutMissingFiles(folder, Load(folder))))
                .Where(entry => entry.Record is { Items.Count: > 0 })
                .Select(entry => new QuarantineEntry(entry.Folder, entry.Record!, store == _adminStore && !_isElevated)))
            .OrderByDescending(entry => entry.Record.TakenUtc),
    ];

    /// <summary>Alınanları eski yerine koyar. Eski yerinde başka bir şey varsa üzerine yazmaz.</summary>
    public RestoreResult Restore(QuarantineEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        var problems = new List<string>();
        var notes = new List<string>();
        var remaining = new List<QuarantineItem>();
        bool isUntrusted = IsUntrusted(entry.Folder);
        foreach (QuarantineItem item in entry.Record.Items)
        {
            string? problem;
            try
            {
                problem = isUntrusted && !IsUserLevel(item) ? "Geri yüklemek için Tertemiz'i yönetici olarak değil, normal aç." : item switch
                {
                    StoredFile file => RestoreFile(entry.Folder, file, notes),
                    StoredValue value => RestoreValue(value),
                    StoredKey key => RestoreKey(key.Hive, key.View, key.KeyPath, key.Content),
                    StoredService service => RestoreService(service, notes),
                    StoredTask task => RestoreTask(task),
                    _ => "Bu tür geri yüklenemiyor.",
                };
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException)
            {
                problem = "Windows izin vermedi.";
            }

            if (problem is not null)
            {
                problems.Add($"{item.Origin}: {problem}");
                remaining.Add(item);
            }
        }

        Update(entry.Folder, entry.Record, remaining);
        return new RestoreResult(problems, notes);
    }

    /// <summary>Karantinadaki bir bulguyu kalıcı siler. Boşalan yeri döner.</summary>
    public DeletionSummary Delete(QuarantineEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return DeleteFolder(entry.Folder);
    }

    /// <summary>Verilen tarihten önce alınanları kalıcı siler. Boşalan yeri döner.</summary>
    public DeletionSummary DeleteOlderThan(DateTime cutoffUtc) =>
        Stores()
            .SelectMany(Folders)
            .Where(folder => (Load(folder)?.TakenUtc ?? DateOf(folder)) < cutoffUtc)
            .Select(DeleteFolder)
            .Aggregate(new DeletionSummary(), (total, next) => total.Add(next));

    /// <summary>
    /// Bakılacak karantinalar. Yönetici karantinası ancak onu yönetici açmışsa sayılır: herkesin yazabildiği üst klasöre
    /// başka biri sahte bir kayıt koyup Tertemiz'e istediği yere dosya yazdırabilirdi.
    /// </summary>
    private IEnumerable<string> Stores() =>
        Directory.Exists(_adminStore) && AdminFolder.IsTrusted(_paths.ElevatedAppHome) ? [_userStore, _adminStore] : [_userStore];

    /// <summary>Yalnızca karantinanın içindeki bir klasörü siler.</summary>
    private DeletionSummary DeleteFolder(string folder) =>
        SafeDeleter.DeleteTree(folder, PathGuard.IsSameOrInside(folder, _adminStore) ? _adminStore : _userStore);

    /// <summary>Karantinaya alınacak bir parça ve onu yerinden alan iş.</summary>
    private sealed record Step(QuarantineItem Item, Func<CancellationToken, MoveOutcome> Run);

    /// <summary>Dosya dışındaki hedefler. Koruma kuralının izin vermediği ya da kopyası alınamayan kayıt adım olmaz.</summary>
    private DeletionSummary PlanRecord(CleanupTarget target, string[] removedPaths, List<Step> steps)
    {
        if (_registryGuard.CanRemove(target, removedPaths) is { Allowed: false } verdict)
        {
            return new DeletionSummary { Refusal = verdict.Reason };
        }

        (bool exists, Step? step) = target switch
        {
            RegistryValueTarget value => PlanValue(value),
            RegistryKeyTarget key => PlanKey(key),
            ServiceTarget service => PlanService(service),
            ScheduledTaskTarget task => PlanTask(task),
            _ => throw new ArgumentException("Bu hedef karantinaya alınamaz.", nameof(target)),
        };
        if (step is not null)
        {
            steps.Add(step);
        }

        // Kopyası alınamayan kayıt silinmez: geri getirilemezdi.
        return new DeletionSummary { Denied = exists && step is null ? 1 : 0 };
    }

    private DeletionSummary PlanFiles(PathsTarget target, string folder, List<Step> steps)
    {
        string? refusal = null;
        foreach (ScopedPath item in target.Items)
        {
            if (_guard.CanRemove(item.Path, item.ScopeRoot) is { Allowed: false } verdict)
            {
                refusal = verdict.Reason;
                continue;
            }

            if (!Path.Exists(item.Path))
            {
                continue;
            }

            string name = (steps.Count + 1).ToString(CultureInfo.InvariantCulture);
            steps.Add(new Step(
                new StoredFile(item.Path, name, Directory.Exists(item.Path), item.Bytes),
                cancellation => SafeMover.Move(item.Path, item.ScopeRoot, Path.Combine(folder, name), _guard, cancellation)));
        }

        return new DeletionSummary { Refusal = refusal };
    }

    private static (bool Exists, Step? Step) PlanValue(RegistryValueTarget target)
    {
        using RegistryKey root = RegistryKey.OpenBaseKey(target.Hive, target.View);
        using RegistryKey? key = root.OpenSubKey(target.KeyPath);
        if (key is null || !key.GetValueNames().Contains(target.ValueName, StringComparer.OrdinalIgnoreCase))
        {
            return (false, null);
        }

        return RegistryValueCopy.Read(key, target.ValueName) is not { } copy
            ? (true, null)
            : (true, new Step(new StoredValue(target.Hive, target.View, target.KeyPath, copy), _ =>
            {
                using RegistryKey hive = RegistryKey.OpenBaseKey(target.Hive, target.View);
                using RegistryKey? writable = hive.OpenSubKey(target.KeyPath, writable: true);
                writable?.DeleteValue(target.ValueName, throwOnMissingValue: false);
                return MoveOutcome.Moved;
            }));
    }

    private static (bool Exists, Step? Step) PlanKey(RegistryKeyTarget target)
    {
        (string parent, string name) = RegistryPlace.Split(target.KeyPath);
        using RegistryKey root = RegistryKey.OpenBaseKey(target.Hive, target.View);
        using RegistryKey? key = root.OpenSubKey(target.KeyPath);
        if (key is null)
        {
            return (false, null);
        }

        return RegistryKeyCopy.Read(key, name) is not { } copy
            ? (true, null)
            : (true, new Step(new StoredKey(target.Hive, target.View, target.KeyPath, copy), _ =>
            {
                using RegistryKey hive = RegistryKey.OpenBaseKey(target.Hive, target.View);
                using RegistryKey? writable = hive.OpenSubKey(parent, writable: true);
                writable?.DeleteSubKeyTree(name, throwOnMissingSubKey: false);
                return MoveOutcome.Moved;
            }));
    }

    private static (bool Exists, Step? Step) PlanService(ServiceTarget target)
    {
        using RegistryKey? key = Registry.LocalMachine.OpenSubKey($@"{WindowsServices.RegistryPath}\{target.ServiceName}");
        if (key is null)
        {
            return (false, null);
        }

        return RegistryKeyCopy.Read(key, target.ServiceName) is not { } copy
            ? (true, null)
            : (true, new Step(new StoredService(target.ServiceName, copy), _ => WindowsServices.Remove(target.ServiceName) switch
            {
                Win32.ERROR_SUCCESS or Win32.ERROR_SERVICE_DOES_NOT_EXIST or Win32.ERROR_SERVICE_MARKED_FOR_DELETE => MoveOutcome.Moved,
                _ => MoveOutcome.Denied,
            }));
    }

    private static (bool Exists, Step? Step) PlanTask(ScheduledTaskTarget target) =>
        ScheduledTasks.ReadXml(target.TaskPath) is { } xml
            ? (true, new Step(
                new StoredTask(target.TaskPath, xml),
                _ => ScheduledTasks.Delete(target.TaskPath) ? MoveOutcome.Moved : MoveOutcome.Denied))
            : (ScheduledTasks.Exists(target.TaskPath), null);

    private static DeletionSummary Execute(Step step, CancellationToken cancellation)
    {
        MoveOutcome outcome;
        try
        {
            outcome = step.Run(cancellation);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or SecurityException)
        {
            outcome = MoveOutcome.Denied;
        }

        return outcome switch
        {
            MoveOutcome.Moved => new DeletionSummary { Deleted = 1, FreedBytes = (step.Item as StoredFile)?.Bytes ?? 0 },
            MoveOutcome.Missing => new DeletionSummary(),
            MoveOutcome.InUse => new DeletionSummary { InUse = 1 },
            MoveOutcome.Denied => new DeletionSummary { Denied = 1 },
            _ => new DeletionSummary { Refusal = SafeMover.Explain(outcome) },
        };
    }

    private string? RestoreFile(string folder, StoredFile file, List<string> notes)
    {
        // Ad kayıt dosyasından geliyor; "..\" ile karantinanın dışını göstermesin.
        string stored = Path.Combine(folder, file.Name);
        if (!int.TryParse(file.Name, NumberStyles.None, CultureInfo.InvariantCulture, out _) || !Path.Exists(stored))
        {
            return "Karantinadaki dosyası bulunamadı.";
        }

        if (_guard.CanRestore(file.Source) is { Allowed: false } verdict)
        {
            return verdict.Reason;
        }

        // Eski klasör bu arada bir bağlantıya çevrilmiş olabilir: gerçek yer de aynı kurallardan geçer, klasör ancak ondan sonra oluşturulur.
        string source = PathGuard.Normalize(file.Source)!;
        if (FinalFolder(Path.GetDirectoryName(source)) is not { } parent)
        {
            return "Eski yerine ulaşılamadı. Harici bir diskten alındıysa diski takıp tekrar dene.";
        }

        string target = FreePath(parent, Path.GetFileName(source), file.IsFolder);
        if (_guard.CanRestore(target) is { Allowed: false } finalVerdict)
        {
            return finalVerdict.Reason;
        }

        if (IsUntrusted(folder) && !IsInsideProfile(target))
        {
            return "Bu kayıt yalnızca kullanıcı klasörüne geri konabilir.";
        }

        Directory.CreateDirectory(parent);
        MoveOutcome outcome = SafeMover.Move(stored, folder, target);
        if (outcome == MoveOutcome.Moved && !Path.GetFileName(target).Equals(Path.GetFileName(source), StringComparison.OrdinalIgnoreCase))
        {
            notes.Add($"Eski yerinde aynı adda bir şey olduğu için adı değişti: {target}");
        }

        return SafeMover.Explain(outcome);
    }

    /// <summary>
    /// Kullanıcının karantinasına başka bir program da kayıt koyabilir. Tertemiz yönetici olarak açıkken oradaki kayıtla yalnızca
    /// kullanıcının kendi alanına yazılır; yoksa o program yönetici yetkisini dolaylı yoldan almış olurdu.
    /// </summary>
    private bool IsUntrusted(string folder) => _isElevated && PathGuard.IsSameOrInside(folder, _userStore);

    /// <summary>Dosyanın gidebileceği yere <see cref="RestoreFile"/> ayrıca bakar.</summary>
    private static bool IsUserLevel(QuarantineItem item) => item switch
    {
        StoredFile => true,
        StoredValue value => value.Hive == RegistryHive.CurrentUser,
        StoredKey key => key.Hive == RegistryHive.CurrentUser,
        _ => false,
    };

    private bool IsInsideProfile(string target) =>
        FileHandle.ResolveFinalPath(_paths.UserProfile) is { } profile && PathGuard.IsSameOrInside(target, profile);

    /// <summary>Klasörün bağlantıları çözülmüş yolu. Klasör artık yoksa hâlâ duran en yakın üst klasöründen hesaplanır.</summary>
    private static string? FinalFolder(string? folder)
    {
        for (string? existing = folder; existing is not null; existing = Path.GetDirectoryName(existing))
        {
            if (Directory.Exists(existing))
            {
                return FileHandle.ResolveFinalPath(existing) is { } final
                    ? Path.Combine(final, folder![existing.Length..].TrimStart('\\'))
                    : null;
            }
        }

        return null;
    }

    private static string FreePath(string folder, string name, bool isFolder)
    {
        string path = Path.Combine(folder, name);
        string stem = isFolder ? name : Path.GetFileNameWithoutExtension(name);
        string extension = isFolder ? "" : Path.GetExtension(name);
        for (int number = 1; Path.Exists(path); number++)
        {
            path = Path.Combine(folder, number == 1 ? $"{stem} (geri yüklenen){extension}" : $"{stem} (geri yüklenen {number}){extension}");
        }

        return path;
    }

    private static string? RestoreValue(StoredValue item)
    {
        using RegistryKey root = RegistryKey.OpenBaseKey(item.Hive, item.View);
        using RegistryKey key = root.CreateSubKey(item.KeyPath);
        if (key.GetValueNames().Contains(item.Value.Name, StringComparer.OrdinalIgnoreCase))
        {
            return "Aynı adda bir kayıt zaten var.";
        }

        item.Value.Write(key);
        return null;
    }

    private static string? RestoreKey(RegistryHive hive, RegistryView view, string keyPath, RegistryKeyCopy content)
    {
        using RegistryKey root = RegistryKey.OpenBaseKey(hive, view);
        using (RegistryKey? existing = root.OpenSubKey(keyPath))
        {
            if (existing is not null)
            {
                return "Aynı adda bir kayıt zaten var.";
            }
        }

        using RegistryKey key = root.CreateSubKey(keyPath);
        content.Write(key);
        return null;
    }

    private static string? RestoreService(StoredService item, List<string> notes)
    {
        string? problem = RestoreKey(
            RegistryHive.LocalMachine, RegistryView.Registry64, $@"{WindowsServices.RegistryPath}\{item.ServiceName}", item.Content);
        if (problem is null)
        {
            notes.Add($"{item.Origin}. Bilgisayarı yeniden başlatınca geçerli olur.");
        }

        return problem;
    }

    private static string? RestoreTask(StoredTask item) =>
        ScheduledTasks.Create(item.TaskPath, item.Xml) ? null : "Görev yeniden oluşturulamadı ya da aynı adda bir görev var.";

    private string CreateStore()
    {
        if (!_isElevated)
        {
            return Directory.CreateDirectory(_userStore).FullName;
        }

        AdminFolder.Ensure(_paths.ElevatedAppHome);
        return Directory.CreateDirectory(_adminStore).FullName;
    }

    private static string NewFolderName(DateTime nowUtc) =>
        nowUtc.ToLocalTime().ToString(DateFormat, CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N")[..8];

    /// <summary>Klasörün adındaki alınma tarihi. Ad <see cref="NewFolderName"/> biçiminde değilse null: o klasör karantinanın değildir.</summary>
    private static DateTime? DateOf(string folder)
    {
        string name = Path.GetFileName(folder);
        return name.Length == DateFormat.Length + 9
            && uint.TryParse(name.AsSpan(DateFormat.Length + 1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _)
            && DateTime.TryParseExact(
                name.AsSpan(0, DateFormat.Length), DateFormat, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeLocal | DateTimeStyles.AdjustToUniversal, out DateTime taken)
                ? taken
                : null;
    }

    /// <summary>
    /// Karantinadaki bulgu klasörleri. Yalnızca adını Tertemiz'in verdikleri sayılır: karantina klasörü başka bir yere
    /// bağlanmışsa oradaki klasörler süresi dolmuş sanılıp silinmesin.
    /// </summary>
    private static IEnumerable<string> Folders(string store)
    {
        try
        {
            return Directory.Exists(store) ? [.. Directory.GetDirectories(store).Where(folder => DateOf(folder) is not null)] : [];
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static QuarantineRecord? Load(string folder) =>
        JsonFile.Read(Path.Combine(folder, RecordName), CoreJson.Readable.QuarantineRecord);

    private static void Save(string folder, QuarantineRecord record) =>
        JsonFile.Write(Path.Combine(folder, RecordName), record, CoreJson.Readable.QuarantineRecord);

    /// <summary>Bilgisayar tam o sırada kapandıysa kayıtta yazan dosya hiç taşınmamış olabilir; hâlâ eski yerindedir.</summary>
    private static QuarantineRecord? WithoutMissingFiles(string folder, QuarantineRecord? record) => record is null ? null : record with
    {
        Items = [.. record.Items.Where(item => item is not StoredFile file || Path.Exists(Path.Combine(folder, file.Name)))],
    };

    /// <summary>Kayıtta yalnızca karantinada duranları bırakır; bir şey kalmadıysa klasörü siler.</summary>
    private void Update(string folder, QuarantineRecord record, List<QuarantineItem> items)
    {
        if (items.Count > 0)
        {
            if (items.Count != record.Items.Count)
            {
                Save(folder, record with { Items = items });
            }

            return;
        }

        // Klasör ancak içinde saklanan hiçbir dosya yoksa silinir; kayıtta görünmeyen bir dosya kalmışsa dokunulmaz.
        bool holdsFiles = Directory.EnumerateFileSystemEntries(folder)
            .Any(path => !Path.GetFileName(path).StartsWith(RecordName, StringComparison.OrdinalIgnoreCase));
        if (!holdsFiles)
        {
            DeleteFolder(folder);
        }
    }
}
