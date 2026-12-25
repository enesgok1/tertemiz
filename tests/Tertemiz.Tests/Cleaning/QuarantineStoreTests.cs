using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32;
using Tertemiz.Core.Cleaning;
using Tertemiz.Core.Model;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Safety;
using Tertemiz.Core.Storage;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Cleaning;

public sealed class QuarantineStoreTests : IDisposable
{
    private readonly Sandbox _pc = new();
    private readonly TestRegistry _registry = new();
    private readonly QuarantineStore _store;

    public QuarantineStoreTests() => _store = Store(isElevated: false);

    public void Dispose()
    {
        _registry.Dispose();
        _pc.Dispose();
    }

    private QuarantineStore Store(bool isElevated) => new(_pc.Paths, _pc.Guard, TestGuard(_registry), isElevated);

    internal static RegistryGuard TestGuard(TestRegistry registry) => new(
        [registry.Path + @"\Run"],
        registry.Path + @"\Uninstall",
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { registry.Path + @"\Araç" },
        _ => null);

    private string App(params string[] parts) => Path.Combine([_pc.Paths.LocalAppData, "Eski Program", .. parts]);

    private static Finding Leftover(params CleanupTarget[] targets) => new()
    {
        Key = "kalinti:eski program",
        Category = FindingCategory.Leftovers,
        Title = "Eski Program",
        About = "",
        Reason = "Program kaldırılmış.",
        Effect = "",
        Risk = RiskLevel.Safe,
        Targets = targets,
    };

    private Finding Files(params string[] paths) =>
        Leftover(new PathsTarget([.. paths.Select(path => new ScopedPath(path, _pc.Paths.LocalAppData, SizeOf(path)))], RemovalMethod.Quarantine));

    private static long SizeOf(string path) => File.Exists(path)
        ? new FileInfo(path).Length
        : Directory.Exists(path) ? new DirectoryInfo(path).EnumerateFiles("*", SearchOption.AllDirectories).Sum(file => file.Length) : 0;

    [Fact]
    public void Alınan_klasör_ve_dosya_geri_yüklenince_eski_yerine_döner()
    {
        Sandbox.TextFile(App("ayar.json"), "ayarlar", ageDays: 90);
        Sandbox.File(App("veri", "kayıt.db"), 5000);
        string single = Sandbox.File(Path.Combine(_pc.Paths.LocalAppData, "eski.log"), 300);

        DeletionSummary taken = _store.Take(Files(App(), single), Sandbox.Now);

        Assert.False(Directory.Exists(App()));
        Assert.False(File.Exists(single));
        Assert.Null(taken.Refusal);
        Assert.Equal(2, taken.Deleted);
        Assert.Equal(7 + 5000 + 300, taken.FreedBytes);

        QuarantineEntry entry = Assert.Single(_store.List());
        Assert.Equal("Eski Program", entry.Record.Title);
        Assert.Equal(FindingCategory.Leftovers, entry.Record.Category);
        Assert.Equal(Sandbox.Now, entry.Record.TakenUtc);
        Assert.Equal(7 + 5000 + 300, entry.Size);
        Assert.False(entry.RequiresAdmin);

        RestoreResult restored = _store.Restore(entry);

        Assert.True(restored.IsComplete);
        Assert.Empty(restored.Notes);
        Assert.Equal("ayarlar", File.ReadAllText(App("ayar.json")));
        Assert.Equal(Sandbox.Now.AddDays(-90), File.GetLastWriteTimeUtc(App("ayar.json")), TimeSpan.FromSeconds(2));
        Assert.Equal(5000, new FileInfo(App("veri", "kayıt.db")).Length);
        Assert.Equal(300, new FileInfo(single).Length);
        Assert.Empty(_store.List());
        Assert.False(Directory.Exists(entry.Folder));
    }

    [Fact]
    public void Karantinadaki_program_uzantısız_durur_ve_kayıt_okunaklıdır()
    {
        string cheat = Sandbox.File(Path.Combine(_pc.Paths.LocalAppData, "şüpheli ğüiş.exe"));

        _store.Take(Files(cheat), Sandbox.Now);

        QuarantineEntry entry = Assert.Single(_store.List());
        Assert.Equal(["1", "kayit.json"], Directory.EnumerateFileSystemEntries(entry.Folder).Select(Path.GetFileName).Order());
        string record = File.ReadAllText(Path.Combine(entry.Folder, "kayit.json"));
        Assert.Contains("şüpheli ğüiş.exe", record, StringComparison.Ordinal);
        Assert.Contains("\"Leftovers\"", record, StringComparison.Ordinal);
    }

    [Fact]
    public void Kayıt_defteri_parçaları_bütün_türleriyle_geri_gelir()
    {
        using (RegistryKey tool = _registry.Root.CreateSubKey(@"Araç\Alt\Daha alt"))
        {
            tool.SetValue("yazı", "çğıöşü");
            tool.SetValue("yol", @"%ProgramFiles%\x", RegistryValueKind.ExpandString);
            tool.SetValue("liste", new[] { "a", "", "b" });
            tool.SetValue("sayı", -1);
            tool.SetValue("büyük", long.MaxValue, RegistryValueKind.QWord);
            tool.SetValue("ham", new byte[] { 0, 1, 255 });
            tool.SetValue("türsüz", Array.Empty<byte>(), RegistryValueKind.None);
            tool.SetValue("", "varsayılan");
        }

        _registry.Set("Run", "Eski", @"""C:\eski\eski.exe"" -sessiz");
        _registry.Set("Run", "Kalan", "kalan.exe");
        _registry.Set(@"Uninstall\{0000}", "DisplayName", "Eski Program");

        DeletionSummary taken = _store.Take(
            Leftover(
                new RegistryValueTarget(RegistryHive.CurrentUser, RegistryView.Registry64, _registry.Path + @"\Run", "Eski"),
                new RegistryKeyTarget(RegistryHive.CurrentUser, RegistryView.Registry64, _registry.Path + @"\Uninstall\{0000}"),
                new RegistryKeyTarget(RegistryHive.CurrentUser, RegistryView.Default, _registry.Path + @"\Araç")),
            Sandbox.Now);

        Assert.Equal(3, taken.Deleted);
        Assert.Null(taken.Refusal);
        Assert.Null(_registry.Get("Run", "Eski"));
        Assert.Equal("kalan.exe", _registry.Get("Run", "Kalan"));
        Assert.False(_registry.Exists(@"Uninstall\{0000}"));
        Assert.False(_registry.Exists("Araç"));

        RestoreResult restored = _store.Restore(Assert.Single(_store.List()));

        Assert.True(restored.IsComplete);
        Assert.Equal(@"""C:\eski\eski.exe"" -sessiz", _registry.Get("Run", "Eski"));
        Assert.Equal("Eski Program", _registry.Get(@"Uninstall\{0000}", "DisplayName"));
        using RegistryKey back = _registry.Root.OpenSubKey(@"Araç\Alt\Daha alt")!;
        Assert.Equal("çğıöşü", back.GetValue("yazı"));
        Assert.Equal(@"%ProgramFiles%\x", back.GetValue("yol", null, RegistryValueOptions.DoNotExpandEnvironmentNames));
        Assert.Equal(RegistryValueKind.ExpandString, back.GetValueKind("yol"));
        Assert.Equal(["a", "", "b"], (string[])back.GetValue("liste")!);
        Assert.Equal(-1, back.GetValue("sayı"));
        Assert.Equal(long.MaxValue, back.GetValue("büyük"));
        Assert.Equal([0, 1, 255], (byte[])back.GetValue("ham")!);
        Assert.Equal(RegistryValueKind.None, back.GetValueKind("türsüz"));
        Assert.Equal("varsayılan", back.GetValue(""));
        Assert.Empty(_store.List());
    }

    [Fact]
    public void Eski_yerinde_başka_dosya_varsa_üzerine_yazılmaz()
    {
        string file = Sandbox.TextFile(App("ayar.json"), "eski");
        _store.Take(Files(file), Sandbox.Now);
        Sandbox.TextFile(file, "yeni");
        Sandbox.TextFile(App("ayar (geri yüklenen).json"), "daha önceki");

        RestoreResult restored = _store.Restore(Assert.Single(_store.List()));

        Assert.True(restored.IsComplete);
        Assert.Equal("yeni", File.ReadAllText(file));
        Assert.Equal("daha önceki", File.ReadAllText(App("ayar (geri yüklenen).json")));
        Assert.Equal("eski", File.ReadAllText(App("ayar (geri yüklenen 2).json")));
        Assert.Contains("ayar (geri yüklenen 2).json", Assert.Single(restored.Notes), StringComparison.Ordinal);
    }

    [Fact]
    public void Aynı_adda_kayıt_varsa_geri_yüklenmez_karantinada_kalır()
    {
        _registry.Set("Run", "Eski", "eski.exe");
        _store.Take(
            Leftover(new RegistryValueTarget(RegistryHive.CurrentUser, RegistryView.Registry64, _registry.Path + @"\Run", "Eski")), Sandbox.Now);
        _registry.Set("Run", "Eski", "yeni.exe");

        RestoreResult restored = _store.Restore(Assert.Single(_store.List()));

        Assert.False(restored.IsComplete);
        Assert.Equal("yeni.exe", _registry.Get("Run", "Eski"));
        Assert.Single(_store.List());
    }

    [Fact]
    public void Kullanımdaki_dosya_yerinde_kalır_kayıtta_görünmez()
    {
        string open = Sandbox.File(Path.Combine(_pc.Paths.LocalAppData, "açık.db"), 10);
        string free = Sandbox.File(Path.Combine(_pc.Paths.LocalAppData, "boşta.db"), 20);
        using (new FileStream(open, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            DeletionSummary taken = _store.Take(Files(open, free), Sandbox.Now);

            Assert.Equal(1, taken.InUse);
            Assert.Equal(1, taken.Deleted);
            Assert.Equal(20, taken.FreedBytes);
        }

        Assert.True(File.Exists(open));
        QuarantineEntry entry = Assert.Single(_store.List());
        Assert.Equal(free, Assert.IsType<StoredFile>(Assert.Single(entry.Record.Items)).Source);
    }

    [Fact]
    public void Hiçbir_şey_alınamadıysa_boş_kayıt_kalmaz()
    {
        string open = Sandbox.File(Path.Combine(_pc.Paths.LocalAppData, "açık.db"));
        using (new FileStream(open, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            _store.Take(Files(open), Sandbox.Now);
        }

        DeletionSummary missing = _store.Take(Files(App("çoktan silinmiş.txt")), Sandbox.Now);

        Assert.Equal(new DeletionSummary(), missing);
        Assert.Empty(_store.List());
        Assert.Empty(Directory.EnumerateFileSystemEntries(Path.Combine(_pc.Paths.AppHome, "Karantina")));
    }

    [Fact]
    public void Korunan_yer_ve_kayıt_alınmaz()
    {
        string system = Sandbox.File(Path.Combine(_pc.Paths.Windows, "System32", "kernel32.dll"));
        _registry.Set("Önemli", "Ayar", "değer");

        DeletionSummary taken = _store.Take(
            Leftover(
                new PathsTarget([new ScopedPath(system, _pc.Paths.SystemDrive, 100)], RemovalMethod.Quarantine),
                new RegistryKeyTarget(RegistryHive.CurrentUser, RegistryView.Registry64, _registry.Path + @"\Önemli")),
            Sandbox.Now);

        Assert.NotNull(taken.Refusal);
        Assert.Equal(0, taken.Deleted);
        Assert.True(File.Exists(system));
        Assert.Equal("değer", _registry.Get("Önemli", "Ayar"));
        Assert.Empty(_store.List());
    }

    [Fact]
    public void Durdurulunca_alınanlar_kayıtta_kalanlar_yerinde_kalır()
    {
        string file = Sandbox.File(App("a.txt"));
        using var stop = new CancellationTokenSource();
        stop.Cancel();

        DeletionSummary taken = _store.Take(Files(file), Sandbox.Now, stop.Token);

        Assert.NotNull(taken.Refusal);
        Assert.True(File.Exists(file));
        Assert.Empty(_store.List());
    }

    [Fact]
    public void Bilgisayar_yarıda_kapandıysa_taşınmamış_dosya_listede_görünmez()
    {
        string folder = WriteRecord(
            new StoredFile(App("taşınan.txt"), "1", IsFolder: false, 10), new StoredFile(App("taşınmayan.txt"), "2", IsFolder: false, 20));
        Sandbox.File(Path.Combine(folder, "1"), 10);
        Sandbox.File(App("taşınmayan.txt"), 20);

        QuarantineEntry entry = Assert.Single(_store.List());

        Assert.Equal(10, entry.Size);
        Assert.True(_store.Restore(entry).IsComplete);
        Assert.True(File.Exists(App("taşınan.txt")));
        Assert.Equal(20, new FileInfo(App("taşınmayan.txt")).Length);
        Assert.Empty(_store.List());
    }

    [Theory]
    [InlineData(@"..\..\gizli.txt")]
    [InlineData("gizli.txt")]
    [InlineData("-1")]
    [InlineData("")]
    public void Kayıt_dosyası_kurcalanmışsa_karantinanın_dışından_dosya_taşınmaz(string name)
    {
        string secret = Sandbox.File(Path.Combine(_pc.Paths.AppHome, "gizli.txt"));
        string folder = WriteRecord(new StoredFile(App("a.txt"), name, IsFolder: false, 10));
        Sandbox.File(Path.Combine(folder, "gizli.txt"));

        foreach (QuarantineEntry entry in _store.List())
        {
            Assert.False(_store.Restore(entry).IsComplete);
        }

        Assert.True(File.Exists(secret));
        Assert.False(File.Exists(App("a.txt")));
    }

    [Fact]
    public void Kurcalanmış_kayıt_korunan_yere_ya_da_kullanıcı_klasörünün_dışına_yazdıramaz()
    {
        string windows = Path.Combine(_pc.Paths.Windows, "System32", "version.dll");
        string program = Path.Combine(_pc.Paths.ProgramFiles, "Oyun", "version.dll");
        string folder = WriteRecord(new StoredFile(windows, "1", false, 10), new StoredFile(program, "2", false, 10));
        Sandbox.File(Path.Combine(folder, "1"), 10);
        Sandbox.File(Path.Combine(folder, "2"), 10);

        QuarantineStore elevated = Store(isElevated: true);
        RestoreResult restored = elevated.Restore(Assert.Single(elevated.List()));

        Assert.Equal(2, restored.Problems.Count);
        Assert.False(File.Exists(windows));
        Assert.False(File.Exists(program));
        Assert.Equal(2, Assert.Single(elevated.List()).Record.Items.Count);
    }

    /// <summary>Örnekler bilerek bu bilgisayarda zaten var olan ya da kurulamayacak kayıtlar: kural çalışmasa bile bir şey yazılmaz.</summary>
    [Fact]
    public void Yönetici_olarak_açıkken_kullanıcının_karantinasından_sisteme_kayıt_yazılmaz()
    {
        const string Software = @"SOFTWARE\Microsoft";
        var empty = new RegistryKeyCopy("Microsoft", [], []);
        WriteRecord(
            new StoredKey(RegistryHive.LocalMachine, RegistryView.Registry64, Software, empty),
            new StoredValue(
                RegistryHive.LocalMachine, RegistryView.Registry64, Software + @"\Windows NT\CurrentVersion",
                new RegistryValueCopy("ProductName", RegistryValueKind.String) { Text = "x" }),
            new StoredService("Schedule", empty),
            new StoredTask(@"\TertemizTest-bozuk", "görev değil"));
        QuarantineStore elevated = Store(isElevated: true);

        RestoreResult restored = elevated.Restore(Assert.Single(elevated.List()));

        Assert.Equal(4, restored.Problems.Count);
        Assert.All(restored.Problems, problem => Assert.EndsWith("yönetici olarak değil, normal aç.", problem, StringComparison.Ordinal));
        Assert.Equal(4, Assert.Single(elevated.List()).Record.Items.Count);
    }

    [Fact]
    public void Yönetici_olarak_açıkken_kullanıcının_kendi_kaydı_geri_yüklenir()
    {
        WriteRecord(new StoredValue(
            RegistryHive.CurrentUser, RegistryView.Default, _registry.Path + @"\Run",
            new RegistryValueCopy("Eski Program", RegistryValueKind.String) { Text = "eski.exe" }));
        QuarantineStore elevated = Store(isElevated: true);

        Assert.True(elevated.Restore(Assert.Single(elevated.List())).IsComplete);

        Assert.Equal("eski.exe", _registry.Get("Run", "Eski Program"));
    }

    [Fact]
    public void Eski_klasör_korunan_yere_bağlanmışsa_geri_yüklenmez()
    {
        string file = Sandbox.File(App("a.dll"));
        _store.Take(Files(file), Sandbox.Now);
        Directory.Delete(App());
        Sandbox.Junction(App(), Sandbox.Folder(Path.Combine(_pc.Paths.Windows, "System32")));

        RestoreResult restored = _store.Restore(Assert.Single(_store.List()));

        Assert.False(restored.IsComplete);
        Assert.False(File.Exists(Path.Combine(_pc.Paths.Windows, "System32", "a.dll")));
    }

    [Fact]
    public void Bize_kapalı_klasör_karantinada_listeden_kaybolmaz()
    {
        Sandbox.File(App("veri.bin"));
        _store.Take(Files(App()), Sandbox.Now);
        using IDisposable hidden = Sandbox.Hide(Path.Combine(Assert.Single(_store.List()).Folder, "1"));

        Assert.Single(Assert.Single(_store.List()).Record.Items);
    }

    [Fact]
    public void Süresi_dolanlar_silinir_yeniler_kalır()
    {
        _store.Take(Files(Sandbox.File(App("eski.txt"), 100)), Sandbox.Now.AddDays(-31));
        _store.Take(Files(Sandbox.File(App("yeni.txt"), 200)), Sandbox.Now.AddDays(-29));

        DeletionSummary deleted = _store.DeleteOlderThan(Sandbox.Now.AddDays(-30));

        // Silinen klasörde kayıt dosyası da vardı.
        Assert.InRange(deleted.FreedBytes, 100, 100 + 2000);
        Assert.Equal(200, Assert.Single(_store.List()).Size);
    }

    [Fact]
    public void Kalıcı_silinen_listeden_çıkar_ötekiler_kalır()
    {
        _store.Take(Files(Sandbox.File(App("bir.txt"), 100)), Sandbox.Now.AddMinutes(-5));
        _store.Take(Files(Sandbox.File(App("iki.txt"), 200)), Sandbox.Now);
        IReadOnlyList<QuarantineEntry> entries = _store.List();
        Assert.Equal([200, 100], entries.Select(entry => entry.Size));

        _store.Delete(entries[0]);

        Assert.Equal(100, Assert.Single(_store.List()).Size);
        Assert.False(File.Exists(App("iki.txt")));
    }

    [Fact]
    public void Karantinanın_dışındaki_bir_klasör_silinemez()
    {
        string precious = Sandbox.File(Path.Combine(_pc.Paths.Documents, "tez.docx"));
        var forged = new QuarantineEntry(_pc.Paths.Documents, new QuarantineRecord("x", FindingCategory.Cheats, Sandbox.Now, []), false);

        Assert.NotNull(_store.Delete(forged).Refusal);

        Assert.True(File.Exists(precious));
    }

    [AdminFact]
    public void Yönetici_yetkisiyle_alınan_korumalı_klasörde_durur()
    {
        QuarantineStore elevated = Store(isElevated: true);
        string program = Sandbox.TextFile(Path.Combine(_pc.Paths.ProgramFiles, "Eski Program", "a.txt"), "a");

        elevated.Take(
            Leftover(new PathsTarget([new ScopedPath(Path.GetDirectoryName(program)!, _pc.Paths.ProgramFiles, 1)], RemovalMethod.Quarantine)),
            Sandbox.Now);

        QuarantineEntry entry = Assert.Single(elevated.List());
        Assert.StartsWith(_pc.Paths.ElevatedAppHome, entry.Folder, StringComparison.OrdinalIgnoreCase);
        Assert.False(entry.RequiresAdmin);
        Assert.True(Assert.Single(_store.List()).RequiresAdmin);

        // Yönetici ve Windows dışında kimse yazamaz.
        AuthorizationRuleCollection rules = new DirectoryInfo(entry.Folder).GetAccessControl()
            .GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier));
        var writers = rules.Cast<FileSystemAccessRule>()
            .Where(rule => (rule.FileSystemRights & (FileSystemRights.Write | FileSystemRights.Delete | FileSystemRights.ChangePermissions)) != 0)
            .Select(rule => (SecurityIdentifier)rule.IdentityReference)
            .ToList();
        Assert.NotEmpty(writers);
        Assert.All(writers, sid => Assert.True(
            sid.IsWellKnown(WellKnownSidType.BuiltinAdministratorsSid) || sid.IsWellKnown(WellKnownSidType.LocalSystemSid), sid.Value));

        Assert.True(elevated.Restore(entry).IsComplete);
        Assert.Equal("a", File.ReadAllText(program));
    }

    [AdminFact]
    public void Yöneticinin_açmadığı_karantinaya_güvenilmez()
    {
        using WindowsIdentity user = WindowsIdentity.GetCurrent();
        string home = Sandbox.Folder(_pc.Paths.ElevatedAppHome);
        var security = new DirectorySecurity();
        security.SetOwner(user.User!);
        new DirectoryInfo(home).SetAccessControl(security);
        string planted = Path.Combine(home, "Karantina", "20260101-000000-abcdef01");
        JsonFile.Write(
            Path.Combine(planted, "kayit.json"),
            new QuarantineRecord("Sahte", FindingCategory.Cheats, Sandbox.Now, [new StoredFile(Path.Combine(_pc.Paths.ProgramFiles, "x.dll"), "1", false, 10)]),
            CoreJson.Readable.QuarantineRecord);
        Sandbox.File(Path.Combine(planted, "1"), 10);
        QuarantineStore elevated = Store(isElevated: true);

        Assert.Empty(elevated.List());

        // İlk temizlikte sahte klasör kenara alınır, silinmez.
        elevated.Take(Files(Sandbox.File(App("a.txt"))), Sandbox.Now);
        Assert.Equal("Eski Program", Assert.Single(elevated.List()).Record.Title);
        Assert.Single(Directory.GetDirectories(_pc.Paths.ProgramData, "Tertemiz-*"));
    }

    /// <summary>Taşıma yapmadan yalnızca kayıt yazar: yarıda kalmış ya da elle değiştirilmiş karantina.</summary>
    private string WriteRecord(params QuarantineItem[] items)
    {
        string folder = Path.Combine(_pc.Paths.AppHome, "Karantina", "20261224-120000-0123abcd");
        JsonFile.Write(
            Path.Combine(folder, "kayit.json"),
            new QuarantineRecord("Eski Program", FindingCategory.Leftovers, Sandbox.Now, items),
            CoreJson.Readable.QuarantineRecord);
        return folder;
    }

    [Fact]
    public void Bağlantıyla_korunan_yere_çıkan_dosya_alınmaz()
    {
        string system = Sandbox.File(Path.Combine(_pc.Paths.Windows, "System32", "a.dll"));
        string link = Path.Combine(_pc.Root, "geçiş");
        Sandbox.Junction(link, Path.GetDirectoryName(system)!);

        DeletionSummary taken = _store.Take(
            Leftover(new PathsTarget([new ScopedPath(Path.Combine(link, "a.dll"), _pc.Root, 100)], RemovalMethod.Quarantine)),
            Sandbox.Now);

        Assert.NotNull(taken.Refusal);
        Assert.True(File.Exists(system));
        Assert.Empty(_store.List());
    }

    [Fact]
    public void Karantina_başka_klasöre_bağlanmışsa_oradakiler_silinmez()
    {
        string thesis = Sandbox.File(Path.Combine(_pc.Paths.Documents, "Eski proje", "tez.docx"), ageDays: 400);
        Sandbox.Age(Path.GetDirectoryName(thesis)!, 400);
        Sandbox.Junction(Path.Combine(_pc.Paths.AppHome, "Karantina"), _pc.Paths.Documents);

        DeletionSummary deleted = _store.DeleteOlderThan(Sandbox.Now.AddDays(-30));

        Assert.Equal(0, deleted.Deleted);
        Assert.True(File.Exists(thesis));
    }

    [Fact]
    public void Kaydı_okunamayan_klasör_adındaki_tarihe_göre_silinir()
    {
        string store = Path.Combine(_pc.Paths.AppHome, "Karantina");
        string old = Sandbox.TextFile(Path.Combine(store, "20250101-120000-0123abcd", "kayit.json"), "bozuk");
        string fresh = Sandbox.TextFile(
            Path.Combine(store, $"{Sandbox.Now.ToLocalTime():yyyyMMdd-HHmmss}-0123abcd", "kayit.json"), "bozuk", ageDays: 400);
        Sandbox.Age(Path.GetDirectoryName(fresh)!, 400);

        _store.DeleteOlderThan(Sandbox.Now.AddDays(-30));

        Assert.False(File.Exists(old));
        Assert.True(File.Exists(fresh));
    }

    [Fact]
    public void Silinmiş_üst_klasörler_geri_yüklenirken_yeniden_oluşturulur()
    {
        string file = Sandbox.TextFile(App("alt", "daha alt", "a.txt"), "a");
        _store.Take(Files(file), Sandbox.Now);
        Directory.Delete(App(), recursive: true);

        Assert.True(_store.Restore(Assert.Single(_store.List())).IsComplete);

        Assert.Equal("a", File.ReadAllText(file));
    }

    [Fact]
    public void Geri_yüklenmeyecek_dosya_için_klasör_de_oluşturulmaz()
    {
        string program = Path.Combine(_pc.Paths.ProgramFiles, "Yeni", "x.dll");
        string folder = WriteRecord(new StoredFile(program, "1", IsFolder: false, 10));
        Sandbox.File(Path.Combine(folder, "1"), 10);
        QuarantineStore elevated = Store(isElevated: true);

        Assert.False(elevated.Restore(Assert.Single(elevated.List())).IsComplete);

        Assert.False(Directory.Exists(Path.GetDirectoryName(program)));
    }

    [Fact]
    public void Eski_yerine_ulaşılamıyorsa_dosya_karantinada_kalır_nedeni_söylenir()
    {
        char unplugged = "QXYZW".First(letter => !Directory.Exists(letter + @":\"));
        string folder = WriteRecord(
            new StoredFile(unplugged + @":\Eski\a.txt", "1", IsFolder: false, 10),
            new StoredFile(Path.GetPathRoot(_pc.Root)!, "2", IsFolder: false, 10));
        Sandbox.File(Path.Combine(folder, "1"), 10);
        Sandbox.File(Path.Combine(folder, "2"), 10);

        RestoreResult restored = _store.Restore(Assert.Single(_store.List()));

        Assert.Equal(2, restored.Problems.Count);
        Assert.All(restored.Problems, problem => Assert.Contains("Eski yerine ulaşılamadı", problem, StringComparison.Ordinal));
        Assert.Equal(2, Assert.Single(_store.List()).Record.Items.Count);
    }
}
