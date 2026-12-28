using System.IO.Enumeration;
using Tertemiz.Core.Safety;

namespace Tertemiz.Core.Scanning;

/// <summary>Bir klasörün içinde ne var? Boyutla birlikte tek geçişte toplanır; dosyaların içi okunmaz, adlarına bakılır.</summary>
internal sealed class FolderContents
{
    private static readonly string[] SaveFolders =
        ["save", "saves", "saved games", "savegame", "savegames", "save games", "savedata", "save data", "savefiles", "worlds"];

    private static readonly string[] SaveExtensions = [".sav", ".save", ".savegame", ".es3", ".sl2"];

    /// <summary>Adı bunlardan biriyse, sonundaki numaraya bakılmadan oyun kaydı sayılır: "save.hg", "SaveGame_01.dat".</summary>
    private static readonly string[] SaveNames = ["save", "saves", "savegame", "savedata", "savefile", "saveslot", "autosave", "quicksave"];

    /// <summary>Program düğmelerinin resimleri ve web dosyaları da "save" adını taşır.</summary>
    private static readonly string[] InterfaceExtensions = [".png", ".svg", ".ico", ".gif", ".bmp", ".cur", ".js", ".css", ".html", ".xaml"];

    private static readonly string[] DocumentExtensions =
    [
        ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".odt", ".ods", ".pdf", ".accdb", ".one",
        ".psd", ".ai", ".blend", ".prproj", ".aep", ".veg", ".drp", ".flp", ".als", ".cpr", ".dwg", ".sln", ".unity",
        ".mp4", ".mkv", ".mov", ".avi", ".wav", ".flac",
    ];

    private static readonly string[] SettingsExtensions = [".ini", ".cfg", ".conf", ".config"];

    private static readonly string[] BrowserFiles = ["logins.json", "key4.db", "places.sqlite"];

    private static readonly string[] DatabaseFiles = ["PG_VERSION", "ibdata1", "mongod.lock"];

    private static readonly string[] DatabaseExtensions = [".mdf", ".ldf", ".fdb"];

    private static readonly string[] SecretFiles = ["wallet.dat", "id_rsa", "id_ed25519"];

    private static readonly string[] SecretExtensions = [".wallet", ".kdbx", ".kdb", ".pst", ".ost", ".pfx", ".p12", ".jks"];

    public long Bytes { get; private set; }

    public int Files { get; private set; }

    public DateTime NewestUtc { get; private set; } = DateTime.MinValue;

    public bool HasProgram { get; private set; }

    public bool HasSaves { get; set; }

    public bool HasDocuments { get; private set; }

    public bool HasBrowserProfile { get; private set; }

    public bool HasDatabase { get; private set; }

    public bool HasSettings { get; private set; }

    public bool HasLogs { get; private set; }

    /// <summary>Cüzdan, şifre kasası, e-posta arşivi, güvenlik anahtarı. Böyle bir klasör hiç önerilmez.</summary>
    public bool HasSecrets { get; private set; }

    /// <summary>İçindeki bir klasör okunamadı; görünenden fazlası olabilir.</summary>
    public bool IsIncomplete { get; private set; }

    /// <summary>Silmeden önce söylenecek uyarı: içeride kişisel olabilecek ya da görülemeyen bir şey var. Uyarısı olan işaretli gelmez.</summary>
    public string? Warning => this switch
    {
        { HasSecrets: true } => "İçinde şifre kasası, cüzdan ya da anahtar dosyası var. Silmeden önce klasöre göz at.",
        { HasDatabase: true } => "İçinde veri tabanı var. O veriye ihtiyacın yoksa sil.",
        { HasBrowserProfile: true } => "Eski bir tarayıcı profili. Kayıtlı şifre ve yer imi içerebilir.",
        { HasSaves: true } => "İçinde oyun kaydı olabilir. Oyuna geri dönmeyi düşünüyorsan bırak.",
        { HasDocuments: true } => "İçinde belge, proje ya da video var. Silmeden önce klasöre göz at.",
        { IsIncomplete: true } => "İçindeki bir klasör okunamadı, görünenden fazlası olabilir. Silmeden önce klasöre göz at.",
        _ => null,
    };

    /// <summary>İçinde tanınan dosya türleri, kullanıcının anlayacağı adlarla. Önemliler başta; hiçbiri tanınmadıysa boş.</summary>
    public IReadOnlyList<string> Kinds =>
    [
        .. new (bool IsThere, string Name)[]
        {
            (HasSaves, "oyun kaydı"),
            (HasDocuments, "belge, proje ya da video"),
            (HasBrowserProfile, "tarayıcı profili"),
            (HasDatabase, "veri tabanı"),
            (HasProgram, "program dosyası"),
            (HasSettings, "ayar dosyası"),
            (HasLogs, "eski işlem kaydı"),
        }.Where(kind => kind.IsThere).Select(kind => kind.Name),
    ];

    /// <summary>Klasörü gezip içeriğini özetler. Bağlantıların içine girilmez.</summary>
    public static FolderContents Read(string folder, CancellationToken cancellation) =>
        Sum(FolderCrawler.Crawl<FolderContents>(
            [folder],
            recurse: true,
            enter: null,
            static (ref FileSystemEntry entry, FolderContents contents) => contents.Add(ref entry),
            cancellation,
            unreadable: static contents => contents.IsIncomplete = true));

    public static FolderContents Sum(IEnumerable<FolderContents> parts)
    {
        var total = new FolderContents();
        foreach (FolderContents part in parts)
        {
            total.Merge(part);
        }

        return total;
    }

    private void Add(ref FileSystemEntry entry)
    {
        Files++;
        Bytes += entry.Length;
        DateTime newest = DirectoryWalker.NewestTimeUtc(ref entry);
        if (newest > NewestUtc)
        {
            NewestUtc = newest;
        }

        ReadOnlySpan<char> name = entry.FileName;
        ReadOnlySpan<char> extension = Path.GetExtension(name);
        HasProgram |= Is(extension, ".exe");
        HasSettings |= Any(extension, SettingsExtensions);
        HasLogs |= Is(extension, ".log");
        HasSaves |= Any(extension, SaveExtensions) || IsInSaveFolder(entry.Directory)
            || (Any(Path.GetFileNameWithoutExtension(name).TrimEnd("0123456789_- "), SaveNames) && !Any(extension, InterfaceExtensions));
        HasDocuments |= Any(extension, DocumentExtensions);
        HasBrowserProfile |= Any(name, BrowserFiles)
            || (Is(name, "Login Data") && entry.Directory.Contains(@"\User Data\", StringComparison.OrdinalIgnoreCase));
        HasDatabase |= Any(name, DatabaseFiles) || Any(extension, DatabaseExtensions);
        HasSecrets |= Any(name, SecretFiles) || Any(extension, SecretExtensions)
            || Is(Path.GetFileName(entry.Directory), "keystore");
    }

    private void Merge(FolderContents other)
    {
        Files += other.Files;
        Bytes += other.Bytes;
        NewestUtc = other.NewestUtc > NewestUtc ? other.NewestUtc : NewestUtc;
        HasProgram |= other.HasProgram;
        HasSettings |= other.HasSettings;
        HasLogs |= other.HasLogs;
        HasSaves |= other.HasSaves;
        HasDocuments |= other.HasDocuments;
        HasBrowserProfile |= other.HasBrowserProfile;
        HasDatabase |= other.HasDatabase;
        HasSecrets |= other.HasSecrets;
        IsIncomplete |= other.IsIncomplete;
    }

    private static bool IsInSaveFolder(ReadOnlySpan<char> folder)
    {
        foreach (Range part in folder.Split('\\'))
        {
            if (Any(folder[part], SaveFolders))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Is(ReadOnlySpan<char> text, string expected) => text.Equals(expected, StringComparison.OrdinalIgnoreCase);

    private static bool Any(ReadOnlySpan<char> text, string[] candidates)
    {
        foreach (string candidate in candidates)
        {
            if (Is(text, candidate))
            {
                return true;
            }
        }

        return false;
    }
}
