using System.IO;
using Tertemiz.App.Services;
using Tertemiz.Core.Cleaning;
using Tertemiz.Core.Files;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Programs;
using Tertemiz.Core.Safety;
using Tertemiz.Core.Scanning;
using Tertemiz.Core.Security;
using Tertemiz.Core.Settings;
using Tertemiz.Core.Space;
using Tertemiz.Core.Startup;

namespace Tertemiz.Tests.Support;

/// <summary>
/// Ekran testlerindeki bilgisayar: her soruya hazır cevap verir, istenen işleri <see cref="Calls"/> listesine yazar,
/// gerçek bilgisayarda hiçbir şeye dokunmaz.
/// </summary>
internal sealed class FakeComputer : IComputer
{
    public List<string> Calls { get; } = [];

    /// <summary>Başlatılan tarama sayısı.</summary>
    public int Scans { get; private set; }

    /// <summary>Başlatılan hile araması sayısı.</summary>
    public int CheatScans { get; private set; }

    public bool IsElevated { get; set; } = true;

    public AppSettings Settings { get; } = new();

    /// <summary>İstenen iş yapılabiliyor mu? Yanlışsa ekranların hata yolu denenir.</summary>
    public bool Succeeds { get; set; } = true;

    public ScanResult Scan { get; set; } = new([], [], TimeSpan.Zero, DateTime.Now);

    public IReadOnlyList<string> RunningPrograms { get; set; } = [];

    /// <summary>Onaylanan plan için temizliğin sonucu.</summary>
    public Func<CleanupPlan, CleanupReport> Clean { get; set; } = plan => new CleanupReport(
        [.. plan.Items.Select(item => new CleanupOutcome(item, CleanupStatus.Done, item.Size, null))], false, TimeSpan.Zero, DateTime.Now);

    /// <summary>Bitene kadar silme sorusu hazırlanıyor sayılır.</summary>
    public Task Planning { get; set; } = Task.CompletedTask;

    public DefenderResult DefenderResult { get; set; } = new(DefenderVerdict.Clean, []);

    public List<QuarantineEntry> Quarantine { get; } = [];

    public RestoreResult RestoreResult { get; set; } = new([], []);

    public CleanupHistory History { get; set; } = CleanupHistory.Empty;

    public IReadOnlyList<LargeFile> LargeFiles { get; set; } = [];

    public IReadOnlyList<DuplicateGroup> Duplicates { get; set; } = [];

    public IReadOnlyList<StartupInfo> Startup { get; set; } = [];

    public IReadOnlyList<ProgramUsage> Programs { get; set; } = [];

    public SpaceOverview Space { get; set; } = new([], [], new WindowsSpace(0, new Hibernation(false, 0), 0));

    public ComparedMap? Map { get; set; }

    /// <summary>Kurulu programlar; bekletmek ya da hata verdirmek için başka bir görev verilir.</summary>
    public Task<AppList> Apps { get; set; } = Task.FromResult(AppList.Empty);

    /// <summary>Bitince, kaldırıcısı açılan program kaldırılmış sayılır.</summary>
    public Task Uninstalling { get; set; } = Task.CompletedTask;

    /// <summary>Kaldırılan programdan geride kalanlar.</summary>
    public Task<IReadOnlyList<Finding>> AppLeftovers { get; set; } = Task.FromResult<IReadOnlyList<Finding>>([]);

    /// <summary>Koruma ayarları. Menüdeki işaret için açılışta da okunur, o yüzden <see cref="Gate"/>'i beklemez; bekletmek için bitmeyen görev verilir.</summary>
    public Task<IReadOnlyList<ProtectionCheck>> Protection { get; set; } = Task.FromResult<IReadOnlyList<ProtectionCheck>>([]);

    /// <summary>Defender'ın yakaladıkları; koruma ayarları gibi açılışta da okunur.</summary>
    public Task<IReadOnlyList<CaughtThreat>?> Threats { get; set; } = Task.FromResult<IReadOnlyList<CaughtThreat>?>([]);

    /// <summary>Tertemiz'in kısayolunun durduğu yerler.</summary>
    public List<ShortcutPlace> Shortcuts { get; } = [];

    public string? PickedFolder { get; set; }

    /// <summary>Doluysa uzun işler bu görev bitene kadar sürer; "çalışıyor" ekranları böyle denenir.</summary>
    public Task? Gate { get; set; }

    public IReadOnlyList<string> DefaultSearchFolders { get; set; } = [@"C:\Users\deneme\Desktop", @"C:\Users\deneme\Downloads", @"D:\"];

    public bool SaveSettings() => Record("ayarları yaz");

    public async Task<bool> ApplyReminderAsync(ReminderFrequency frequency)
    {
        bool succeeds = Record($"hatırlatma: {frequency}");
        await WaitAsync(CancellationToken.None);
        return succeeds;
    }

    public Task MaintainAsync()
    {
        Calls.Add("bakım");
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<ShortcutPlace>> ReadShortcutsAsync() => Task.FromResult<IReadOnlyList<ShortcutPlace>>([.. Shortcuts]);

    public async Task<bool> SetShortcutAsync(ShortcutPlace place, bool wanted)
    {
        bool succeeds = Record($"kısayol {(wanted ? "ekle" : "kaldır")}: {place}");
        await WaitAsync(CancellationToken.None);
        if (succeeds)
        {
            Shortcuts.Remove(place);
            Shortcuts.AddRange(wanted ? [place] : []);
        }

        return succeeds;
    }

    public Task<IReadOnlyList<DriveUsage>> ReadDrivesAsync() => Task.FromResult<IReadOnlyList<DriveUsage>>(
    [
        new("C:", "", 1000L << 30, 412L << 30),
        new("D:", "DEPO", 932L << 30, 41L << 30),
    ]);

    public async Task<ScanResult> ScanAsync(IProgress<ScanProgress> progress, CancellationToken cancellation)
    {
        Scans++;
        progress.Report(new ScanProgress("Eski program kalıntıları aranıyor", 1, 4, 3L << 30, 12));
        await WaitAsync(cancellation);
        return Scan;
    }

    public async Task<ScanResult> FindCheatsAsync(IProgress<ScanProgress> progress, CancellationToken cancellation)
    {
        CheatScans++;
        progress.Report(new ScanProgress("Hile kalıntıları aranıyor", 1, 2, 0, 0));
        await WaitAsync(cancellation);
        return Scan with { Findings = [.. Scan.Findings.Where(finding => finding.Category == FindingCategory.Cheats)] };
    }

    public Task<RunningProcesses> ReadRunningProgramsAsync() => Task.FromResult(new RunningProcesses(RunningPrograms, []));

    public async Task<CleanupPlan> PlanAsync(IReadOnlyList<Finding> selected)
    {
        await Planning;
        return CleanupPlan.Create(selected, IsElevated, (_, _) => RecycleBinFit.Fits);
    }

    public async Task<CleanupReport> CleanAsync(CleanupPlan plan, IProgress<CleanupProgress> progress, CancellationToken cancellation)
    {
        Calls.Add("sil: " + string.Join(", ", plan.Items.Select(item => item.Title)));
        progress.Report(new CleanupProgress(plan.Items[0].Title, 0, plan.Items.Count, 0));
        try
        {
            await WaitAsync(cancellation);
        }
        catch (OperationCanceledException)
        {
            // Gerçek motor da durdurulunca hata vermez; o ana kadar yapılanı döner.
            return new CleanupReport([], true, TimeSpan.Zero, DateTime.Now);
        }

        return Clean(plan);
    }

    public Task<DefenderResult> ScanWithDefenderAsync(string path, CancellationToken cancellation) => Task.FromResult(DefenderResult);

    public async Task<IReadOnlyList<QuarantineEntry>> ReadQuarantineAsync()
    {
        await WaitAsync(CancellationToken.None);
        return [.. Quarantine];
    }

    public async Task<RestoreResult> RestoreAsync(QuarantineEntry entry)
    {
        Calls.Add("geri yükle: " + entry.Record.Title);
        await WaitAsync(CancellationToken.None);
        if (RestoreResult.IsComplete)
        {
            Quarantine.Remove(entry);
        }

        return RestoreResult;
    }

    public Task<DeletionSummary> DeleteAsync(QuarantineEntry entry)
    {
        Calls.Add("karantinadan sil: " + entry.Record.Title);
        if (!Succeeds)
        {
            return Task.FromResult(new DeletionSummary { Refusal = "Windows izin vermedi." });
        }

        Quarantine.Remove(entry);
        return Task.FromResult(new DeletionSummary { FreedBytes = entry.Size, Deleted = 1 });
    }

    public Task<CleanupHistory> ReadHistoryAsync() => Task.FromResult(History);

    public Task<bool> ClearHistoryAsync()
    {
        if (Succeeds)
        {
            History = History with { Recent = [] };
        }

        return Task.FromResult(Record("geçmişi sil"));
    }

    public async Task<IReadOnlyList<LargeFile>> FindLargeFilesAsync(
        long minimumBytes, IProgress<SearchProgress> progress, CancellationToken cancellation)
    {
        Calls.Add($"büyük dosya ara: {minimumBytes}");
        progress.Report(new SearchProgress("Büyük dosyalar aranıyor", null, 120_000));
        await WaitAsync(cancellation);
        return LargeFiles;
    }

    public Task<bool> CanSearchAsync(string folder) => Task.FromResult(Succeeds);

    public async Task<IReadOnlyList<DuplicateGroup>> FindDuplicatesAsync(
        IReadOnlyList<string> folders, long minimumBytes, IProgress<SearchProgress> progress, CancellationToken cancellation)
    {
        Calls.Add($"kopya ara: {string.Join("|", folders)}, {minimumBytes}");
        progress.Report(new SearchProgress("İçerikler karşılaştırılıyor", 0.4, 84_200));
        await WaitAsync(cancellation);
        return Duplicates;
    }

    public async Task<SpaceOverview> ReadSpaceAsync()
    {
        await WaitAsync(CancellationToken.None);
        return Space;
    }

    public async Task<ComparedMap> MapDriveAsync(DriveUsage drive, IProgress<SearchProgress> progress, CancellationToken cancellation)
    {
        Calls.Add("harita: " + drive.Name);
        progress.Report(new SearchProgress("Klasörler ölçülüyor", 0.4, 84_200));
        await WaitAsync(cancellation);
        return Map ?? throw new IOException("deneme");
    }

    public string? DescribePlace(string path) => path == @"C:\Windows" ? "Windows'un kendisi." : null;

    public Task<Hibernation> SetHibernationAsync(bool isOn)
    {
        bool succeeds = Record($"hazırda bekletme: {(isOn ? "açık" : "kapalı")}");
        return Task.FromResult(succeeds ? new Hibernation(isOn, isOn ? 6L << 30 : 0) : Space.Windows.Hibernation);
    }

    public async Task<AppList> ReadAppsAsync(IProgress<double> progress)
    {
        progress.Report(0.35);
        await WaitAsync(CancellationToken.None);
        return await Apps;
    }

    public Task<bool> StartUninstallAsync(InstalledApp app) => Task.FromResult(Record("kaldırıcıyı aç: " + app.Name));

    public Task WaitUntilRemovedAsync(InstalledApp app, CancellationToken cancellation) => Uninstalling.WaitAsync(cancellation);

    public Task<IReadOnlyList<Finding>> FindAppLeftoversAsync(InstalledApp app, CancellationToken cancellation) =>
        AppLeftovers.WaitAsync(cancellation);

    public async Task<IReadOnlyList<StartupInfo>> ReadStartupAsync()
    {
        await WaitAsync(CancellationToken.None);
        return Startup;
    }

    public Task<bool> SetStartupAsync(StartupEntry entry, bool enabled) =>
        Task.FromResult(Record($"açılış: {entry.Name} {(enabled ? "açık" : "kapalı")}"));

    public Task<IReadOnlyList<ProgramUsage>> MeasureProgramsAsync() => Task.FromResult(Programs);

    public long MemoryOf(StartupEntry entry, IReadOnlyList<ProgramUsage> usage) =>
        usage.Where(program => program.Path == entry.ExecutablePath).Sum(program => program.Memory);

    public Task<IReadOnlyList<ProtectionCheck>> CheckProtectionAsync() => Protection;

    public Task<IReadOnlyList<CaughtThreat>?> ReadThreatsAsync() => Threats;

    public Task<bool> RemoveExclusionAsync(DefenderExclusion exclusion) => Task.FromResult(Record("tarama dışından çıkar: " + exclusion.Value));

    public Task<bool> DisableHostsEntryAsync(HostsEntry entry) => Task.FromResult(Record("hosts kapat: " + entry.Text));

    public bool Open(string target) => Record("aç: " + target);

    public bool OpenAppFolder() => Record("kayıt klasörünü aç");

    public bool ShowInFolder(string path) => Record("göster: " + path);

    public bool CopyText(string text) => Record("kopyala: " + text);

    public string? PickFolder() => PickedFolder;

    public bool RestartElevated(PageKind page) => Record($"yönetici: {page}");

    private async Task WaitAsync(CancellationToken cancellation)
    {
        if (Gate is { } gate)
        {
            await gate.WaitAsync(cancellation);
        }
    }

    private bool Record(string call)
    {
        Calls.Add(call);
        return Succeeds;
    }
}
