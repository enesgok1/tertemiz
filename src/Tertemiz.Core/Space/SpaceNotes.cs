using Tertemiz.Core.Platform;

namespace Tertemiz.Core.Space;

/// <summary>Çoğu bilgisayarda çok yer kaplayan ama adından ne olduğu anlaşılmayan klasör ve dosyaları bir cümleyle anlatır.</summary>
public sealed class SpaceNotes
{
    /// <summary>Her diskin kökünde olabilenler.</summary>
    private static readonly Dictionary<string, string> s_atRoot = new(StringComparer.OrdinalIgnoreCase)
    {
        ["pagefile.sys"] = "Bellek dolunca kullanılan dosya. Boyutunu Windows ayarlar.",
        ["swapfile.sys"] = "Store uygulamalarının bellek dosyası. Windows yönetir.",
        ["hiberfil.sys"] = "Hazırda bekletme ve hızlı başlatma dosyası.",
        ["System Volume Information"] = "Geri yükleme noktaları ve diskin kayıtları.",
        ["$Recycle.Bin"] = "Geri Dönüşüm Kutusu.",
        ["Recovery"] = "Windows'un kurtarma araçları.",
        ["Windows.old"] = "Önceki Windows sürümü.",
        ["$WINDOWS.~BT"] = "Windows güncellemesinin kurulum dosyaları.",
        ["$Windows.~WS"] = "Windows güncellemesinin kurulum dosyaları.",
        ["$GetCurrent"] = "Windows güncellemesinin kurulum dosyaları.",
        ["$WinREAgent"] = "Windows güncellemesinin geçici dosyaları.",
        ["SteamLibrary"] = "Steam oyunları.",
        ["XboxGames"] = "Xbox uygulamasından kurulan oyunlar.",
        ["WindowsApps"] = "Microsoft Store uygulamaları ve oyunları.",
    };

    /// <summary>Nerede olursa olsun aynı işe yarayanlar.</summary>
    private static readonly Dictionary<string, string> s_anywhere = new(StringComparer.OrdinalIgnoreCase)
    {
        ["steamapps"] = "Steam oyunları ve Atölye dosyaları.",
        ["shadercache"] = "Ekran kartı için hazırlanan dosyalar. Oyun açılınca yeniden oluşur.",
        ["node_modules"] = "Bir yazılım projesinin indirdiği paketler.",
        [".git"] = "Bir yazılım projesinin değişiklik geçmişi.",
        [".gradle"] = "Android ve Java projelerinin indirdiği paketler.",
        [".nuget"] = ".NET projelerinin indirdiği paketler.",
        [".cargo"] = "Rust projelerinin indirdiği paketler.",
        [".android"] = "Android geliştirme araçlarının dosyaları, sanal telefonlar dahil.",
        [".cache"] = "Programların önbelleği.",
        ["ext4.vhdx"] = "Windows içinde çalışan Linux'un (WSL) diski.",
        ["docker_data.vhdx"] = "Docker'ın diski.",
        ["User Data"] = "Bir tarayıcının profilleri: geçmiş, oturumlar, eklentiler, önbellek.",
    };

    private readonly Dictionary<string, string> _places;
    private readonly HashSet<string> _roots;

    public SpaceNotes(KnownPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        _roots = new HashSet<string>(paths.FixedDrives, StringComparer.OrdinalIgnoreCase);
        _places = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach ((string? place, string note) in new[]
        {
            (paths.Windows, "Windows'un kendisi."),
            (Path.Combine(paths.Windows, "WinSxS"), "Windows bileşenlerinin deposu. Burada yalnızca başka yerde sayılmayan kısmı görünür."),
            (Path.Combine(paths.Windows, "System32"), "Windows'un temel dosyaları ve sürücüler."),
            (Path.Combine(paths.Windows, "Installer"), "Programları onarmak ve kaldırmak için saklanan kurulum dosyaları."),
            (Path.Combine(paths.Windows, "SoftwareDistribution"), "İndirilen Windows güncellemeleri."),
            (Path.Combine(paths.Windows, "Temp"), "Geçici dosyalar."),
            (paths.ProgramFiles, "Kurulu programlar."),
            (paths.ProgramFilesX86, "Kurulu programlar (32 bit)."),
            (Path.Combine(paths.ProgramFiles, "WindowsApps"), "Microsoft Store uygulamaları."),
            (paths.ProgramData, "Programların bütün kullanıcılar için tuttuğu dosyalar."),
            (Path.GetDirectoryName(paths.UserProfile), "Kullanıcıların dosyaları: masaüstü, indirilenler, belgeler, program verileri."),
            (paths.UserProfile, "Senin dosyaların ve programların senin için tuttuğu veriler."),
            (Path.GetDirectoryName(paths.LocalAppData), "Programların senin için tuttuğu veriler."),
            (paths.LocalAppData, "Program verileri ve önbellekler."),
            (paths.LocalAppDataLow, "Çoğunlukla oyunların tuttuğu veriler."),
            (paths.RoamingAppData, "Program ayarları ve verileri."),
            (Path.Combine(paths.LocalAppData, "Packages"), "Microsoft Store uygulamalarının verileri."),
            (Path.Combine(paths.LocalAppData, "Programs"), "Yalnızca senin hesabına kurulan programlar."),
            (paths.Temp, "Geçici dosyalar."),
            (paths.OneDrive, "OneDrive dosyaların. Yalnızca bulutta duranlar yer kaplamaz, sayılmaz."),
            (paths.Desktop, "Masaüstün."),
            (paths.Downloads, "İndirdiğin dosyalar."),
            (paths.Documents, "Belgelerin."),
            (paths.Pictures, "Resimlerin."),
            (paths.Videos, "Videoların."),
            (paths.Music, "Müziklerin."),
            (paths.SavedGames, "Oyun kayıtların."),
            (paths.AppHome, "Tertemiz'in karantinası ve kayıtları."),
            (paths.ElevatedAppHome, "Tertemiz'in karantinası."),
        })
        {
            if (place is not null)
            {
                _places.TryAdd(Path.TrimEndingDirectorySeparator(place), note);
            }
        }
    }

    /// <summary>Klasör ya da dosya ne işe yarıyor? Bilinmiyorsa null.</summary>
    /// <param name="path">Tam yolu, sonunda ters eğik çizgi olmadan.</param>
    public string? Describe(string path)
    {
        string name = Path.GetFileName(path);
        return _places.GetValueOrDefault(path)
            ?? (_roots.Contains(Path.GetDirectoryName(path) ?? "") ? s_atRoot.GetValueOrDefault(name) : null)
            ?? s_anywhere.GetValueOrDefault(name);
    }
}
