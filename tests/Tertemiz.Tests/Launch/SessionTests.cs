using Tertemiz.App;
using Tertemiz.App.Pages;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Launch;

[Collection(UiTests.Name)]
public sealed class SessionTests(Ui ui)
{
    private static readonly LaunchOptions Normal = LaunchOptions.Parse([]);
    private static readonly LaunchOptions Remind = LaunchOptions.Parse(["--hatirlat"]);

    private readonly FakeComputer _computer = new() { Scan = Samples.Scan };
    private readonly FakeNotifier _notifier = new();
    private readonly List<TestWindow> _windows = [];
    private int _exits;

    [Fact]
    public Task Program_acilinca_pencere_gelir_ve_bakim_yapilir() => RunAsync(Normal, session =>
    {
        Assert.Equal(PageKind.Scan, session.Shell?.Current.Kind);
        Assert.Equal((0, 0), (_computer.Scans, _exits));
        Assert.Equal(["bakım"], _computer.Calls);
    });

    [Fact]
    public Task Pencere_kapaninca_program_da_kapanir() => RunAsync(Normal, _ =>
    {
        Assert.Equal(0, _exits);

        _windows.ForEach(window => window.Window.Close());

        Assert.Equal(1, _exits);
    });

    [Fact]
    public Task Yonetici_olarak_yeniden_acilinca_kalinan_sayfa_gelir() =>
        RunAsync(LaunchOptions.Parse(LaunchOptions.ForRestart(PageKind.Startup, 1)), session =>
            Assert.Equal(PageKind.Startup, session.Shell?.Current.Kind));

    [Fact]
    public Task Hatirlatmaya_bakilmazsa_pencere_acilmadan_kapanir() => RunAsync(Remind, session =>
    {
        Assert.Single(_notifier.Shown);
        Assert.Null(session.Shell);
        Assert.Equal(1, _exits);

        // Karantina yalnızca pencere açılınca boşaltılır; hatırlatma kendiliğinden bir şey silmez.
        Assert.Empty(_computer.Calls);
    });

    [Fact]
    public Task Gormek_istenince_sonuclar_yeniden_taranmadan_gelir()
    {
        _notifier.Answer = Task.FromResult<bool?>(true);
        return RunAsync(Remind, session =>
        {
            Assert.Equal(ScanStage.Results, Assert.IsType<ScanPageModel>(session.Shell?.Current).Stage);
            Assert.Equal((1, 0), (_computer.Scans, _exits));
        });
    }

    [Fact]
    public Task Hatirlatma_tararken_program_acilirsa_tarama_birakilir()
    {
        _computer.Gate = new TaskCompletionSource().Task;
        return RunAsync(Remind, session =>
        {
            Assert.Equal(ScanStage.Ready, Assert.IsType<ScanPageModel>(session.Shell?.Current).Stage);
            Assert.Empty(_notifier.Shown);
            Assert.Equal(0, _exits);
        }, opensMeanwhile: true);
    }

    [Fact]
    public Task Haber_ekrandayken_program_acilirsa_bulunanlar_gelir()
    {
        _notifier.Answer = new TaskCompletionSource<bool?>().Task;
        return RunAsync(Remind, session =>
        {
            Assert.Equal(ScanStage.Results, Assert.IsType<ScanPageModel>(session.Shell?.Current).Stage);
            Assert.Equal((1, 0), (_computer.Scans, _exits));
        }, opensMeanwhile: true);
    }

    [Fact]
    public Task Hatirlatmanin_hatasi_kullanicinin_onune_cikmaz()
    {
        _computer.Gate = Task.FromException(new IOException("deneme"));
        return RunAsync(Remind, session =>
        {
            Assert.Null(session.Shell);
            Assert.Equal(1, _exits);
        });
    }

    /// <summary>Programı verilen seçeneklerle başlatır, işler durulunca bakar.</summary>
    /// <param name="opensMeanwhile">Hatırlatma sürerken kullanıcı programı açsın mı?</param>
    private Task RunAsync(LaunchOptions options, Action<Session> check, bool opensMeanwhile = false) => ui.Run(async () =>
    {
        var session = new Session(_computer, _notifier, CreateWindow, () => _exits++);
        try
        {
            session.Start(options);
            await Ui.SettleAsync();
            if (opensMeanwhile)
            {
                session.Open();
                await Ui.SettleAsync();
            }

            check(session);
        }
        finally
        {
            _windows.ForEach(window => window.Dispose());
        }

        MainWindow CreateWindow(ShellViewModel shell)
        {
            _windows.Add(new TestWindow(shell));
            return _windows[^1].Window;
        }
    });
}
