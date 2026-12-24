using Tertemiz.Core.Platform;
using Tertemiz.Core.Programs;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Programs;

public sealed class UninstallWatchTests : IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(5);
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    private readonly Sandbox _pc = new();

    public void Dispose() => _pc.Dispose();

    /// <summary>"Kaldırıldı mı" sorusuna sırayla verilen cevaplar; sonuncusu hep tekrarlanır.</summary>
    private sealed record Scripted(Func<int, bool?> Answer) : AppRemoval
    {
        public int Asked { get; private set; }

        public override bool? IsGone() => Answer(Asked++);

        internal override UninstallStart Start(KnownPaths paths, bool isOverpowered) => UninstallStart.WindowsList;
    }

    private static InstalledApp App(AppRemoval removal, string? folder = null) => new()
    {
        Id = "x",
        Name = "Oynatıcı",
        Kind = AppKind.Program,
        Folder = folder,
        Removal = removal,
        Uninstall = UninstallStart.WindowsList,
    };

    [Fact]
    public async Task Kayıt_silinene_kadar_beklenir_okunamayan_kayıt_silinmiş_sayılmaz()
    {
        var removal = new Scripted(asked => asked switch { < 3 => false, < 6 => null, _ => true });

        await UninstallWatch.WaitAsync(App(removal), Interval, CancellationToken.None).WaitAsync(Patience);

        Assert.True(removal.Asked > 6);
    }

    [Fact]
    public async Task Kaldırıcı_dosyaları_silmeyi_bitirmeden_arama_başlamaz()
    {
        string folder = Path.Combine(_pc.Paths.ProgramFiles, "Oynatıcı");
        var files = new Queue<string>(Enumerable.Range(0, 6).Select(number => Sandbox.File(Path.Combine(folder, $"{number}.dll"))));

        // Kaldırıcı her iki bakış arasında bir dosya siler.
        Task DeleteNext()
        {
            if (files.TryDequeue(out string? file))
            {
                File.Delete(file);
            }

            return Task.CompletedTask;
        }

        await UninstallWatch.WaitAsync(App(new Scripted(_ => true), folder), DeleteNext, CancellationToken.None);

        Assert.Empty(files);
    }

    [Fact]
    public async Task Güncellenen_program_kaldırılmış_sayılmaz()
    {
        // Kayıt bir an yok olur, dosyalar durulunca geri gelmiştir; program ancak ikinci kez silinince gitmiş olur.
        var removal = new Scripted(asked => asked switch { 0 => true, < 5 => false, _ => true });

        await UninstallWatch.WaitAsync(App(removal), Interval, CancellationToken.None).WaitAsync(Patience);

        Assert.True(removal.Asked > 5);
    }

    [Fact]
    public async Task Vazgeçilen_kaldırmayı_beklemek_durdurulabilir()
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromMilliseconds(40));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            UninstallWatch.WaitAsync(App(new Scripted(_ => false)), Interval, stop.Token).WaitAsync(Patience));
    }
}
