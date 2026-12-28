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

namespace Tertemiz.App.Services;

/// <summary>
/// Ekranların bilgisayardan istediği her şey. Ekranlar diske, kayıt defterine ve programlara yalnızca buradan ulaşır;
/// testlerde yerine sahtesi geçer. Uzun işler arka planda yürür, sonuç ekranın iş parçacığına döner.
/// </summary>
public interface IComputer
{
    /// <summary>Tertemiz yönetici olarak mı çalışıyor?</summary>
    bool IsElevated { get; }

    AppSettings Settings { get; }

    /// <summary>Ayarları diske yazar. Yazılamazsa yanlış döner; ayar yine de program kapanana kadar geçerlidir.</summary>
    bool SaveSettings();

    /// <summary>Hatırlatma görevini verilen sıklığa getirir. Olmazsa yanlış döner, eski görev yerinde kalır.</summary>
    Task<bool> ApplyReminderAsync(ReminderFrequency frequency);

    /// <summary>
    /// Pencere açılınca arkada yapılan bakım: karantinada süresi dolanları siler, Tertemiz.exe taşındıysa hatırlatma
    /// görevini ve kısayolları yeni yerine çevirir.
    /// </summary>
    Task MaintainAsync();

    /// <summary>Tertemiz'in kısayolunun durduğu yerler.</summary>
    Task<IReadOnlyList<ShortcutPlace>> ReadShortcutsAsync();

    /// <summary>Kısayolu ekler ya da kaldırır. Olmazsa yanlış döner.</summary>
    Task<bool> SetShortcutAsync(ShortcutPlace place, bool wanted);

    Task<IReadOnlyList<DriveUsage>> ReadDrivesAsync();

    Task<ScanResult> ScanAsync(IProgress<ScanProgress> progress, CancellationToken cancellation);

    /// <summary>Yalnızca hile kalıntılarını arar; tam taramadan kısa sürer.</summary>
    Task<ScanResult> FindCheatsAsync(IProgress<ScanProgress> progress, CancellationToken cancellation);

    Task<RunningProcesses> ReadRunningProgramsAsync();

    Task<CleanupPlan> PlanAsync(IReadOnlyList<Finding> selected);

    /// <summary>Planı uygular ve geçmişe yazar. Durdurulursa o ana kadar yapılanların dökümü döner.</summary>
    Task<CleanupReport> CleanAsync(CleanupPlan plan, IProgress<CleanupProgress> progress, CancellationToken cancellation);

    Task<DefenderResult> ScanWithDefenderAsync(string path, CancellationToken cancellation);

    Task<IReadOnlyList<QuarantineEntry>> ReadQuarantineAsync();

    Task<RestoreResult> RestoreAsync(QuarantineEntry entry);

    Task<DeletionSummary> DeleteAsync(QuarantineEntry entry);

    Task<CleanupHistory> ReadHistoryAsync();

    /// <summary>Geçmişin dökümünü siler. Silinemezse yanlış döner.</summary>
    Task<bool> ClearHistoryAsync();

    Task<IReadOnlyList<LargeFile>> FindLargeFilesAsync(long minimumBytes, IProgress<SearchProgress> progress, CancellationToken cancellation);

    /// <summary>Kopya aramasının ilk açılışta önerdiği klasörler.</summary>
    IReadOnlyList<string> DefaultSearchFolders { get; }

    /// <summary>Seçilen klasörde kopya aranabilir mi? Windows ve program klasörlerinde aranmaz.</summary>
    Task<bool> CanSearchAsync(string folder);

    Task<IReadOnlyList<DuplicateGroup>> FindDuplicatesAsync(
        IReadOnlyList<string> folders, long minimumBytes, IProgress<SearchProgress> progress, CancellationToken cancellation);

    /// <summary>Disklerin doluluğu, değişimi ve sağlığı, Windows'un kendi tuttuğu yerler. Birkaç saniye sürebilir.</summary>
    Task<SpaceOverview> ReadSpaceAsync();

    /// <summary>Diskte hangi klasörün ne kadar yer kapladığını ölçer ve sonraki karşılaştırma için özetini saklar.</summary>
    /// <exception cref="System.IO.IOException">Disk okunamadı.</exception>
    Task<ComparedMap> MapDriveAsync(DriveUsage drive, IProgress<SearchProgress> progress, CancellationToken cancellation);

    /// <summary>Klasörün ya da dosyanın ne işe yaradığı; bilinmiyorsa null.</summary>
    string? DescribePlace(string path);

    /// <summary>Hazırda bekletmeyi açar ya da kapatır, sonrasındaki gerçek durumu döner. Yönetici ister.</summary>
    Task<Hibernation> SetHibernationAsync(bool isOn);

    /// <summary>Kurulu programlar, oyunlar ve yardımcı parçalar. Boyutları ölçüldüğü için birkaç saniye sürebilir.</summary>
    Task<AppList> ReadAppsAsync(IProgress<double> progress);

    /// <summary>
    /// Programın kendi kaldırıcısını açar; kaldırmayı o yapar. Açılamazsa ya da kullanıcı Windows'un sorusuna hayır derse
    /// yanlış döner.
    /// </summary>
    Task<bool> StartUninstallAsync(InstalledApp app);

    /// <summary>Program kaldırılana kadar bekler. Kullanıcı kaldırmaktan vazgeçerse bekleyiş ancak iptal edilince biter.</summary>
    Task WaitUntilRemovedAsync(InstalledApp app, CancellationToken cancellation);

    /// <summary>Kaldırılan programdan geride kalanlar.</summary>
    Task<IReadOnlyList<Finding>> FindAppLeftoversAsync(InstalledApp app, CancellationToken cancellation);

    Task<IReadOnlyList<StartupInfo>> ReadStartupAsync();

    Task<bool> SetStartupAsync(StartupEntry entry, bool enabled);

    Task<IReadOnlyList<ProgramUsage>> MeasureProgramsAsync();

    /// <summary>Açılışta başlayan programın şu an kullandığı bellek; çalışmıyorsa 0.</summary>
    long MemoryOf(StartupEntry entry, IReadOnlyList<ProgramUsage> usage);

    Task<IReadOnlyList<ProtectionCheck>> CheckProtectionAsync();

    /// <summary>Microsoft Defender'ın yakaladıkları, en yenisi önde. Defender cevap vermiyorsa null.</summary>
    Task<IReadOnlyList<CaughtThreat>?> ReadThreatsAsync();

    Task<bool> RemoveExclusionAsync(DefenderExclusion exclusion);

    Task<bool> DisableHostsEntryAsync(HostsEntry entry);

    /// <summary>Klasörü, Windows ayar sayfasını ya da programı açar.</summary>
    bool Open(string target);

    /// <summary>Tertemiz'in ayar, geçmiş ve karantina dosyalarının durduğu klasörü açar.</summary>
    bool OpenAppFolder();

    /// <summary>Dosyayı Dosya Gezgini'nde seçili olarak gösterir.</summary>
    bool ShowInFolder(string path);

    bool CopyText(string text);

    /// <summary>Kullanıcıya klasör seçtirir; vazgeçerse null.</summary>
    string? PickFolder();

    /// <summary>
    /// Tertemiz'i yönetici olarak yeniden açar ve aynı sayfaya döner; bu pencere kapanır.
    /// Kullanıcı Windows'un sorusuna hayır derse yanlış döner.
    /// </summary>
    bool RestartElevated(PageKind page);
}
