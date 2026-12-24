using Tertemiz.App.Services;
using Tertemiz.Core.Model;
using Tertemiz.Core.Scanning;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Launch;

public sealed class ReminderTests
{
    private readonly FakeComputer _computer = new() { Scan = Samples.Scan };
    private readonly FakeNotifier _notifier = new();

    [Fact]
    public async Task Soylenecek_sey_yoksa_kullanici_rahatsiz_edilmez()
    {
        // Önerilen 1 GB'tan az; önerilmeyen 9 GB'lık paket önbelleği sayılmaz.
        _computer.Scan = ResultOf(Samples.Leftover, Samples.Packages);

        Assert.False(await CreateReminder().RunAsync(CancellationToken.None));

        Assert.Empty(_notifier.Shown);
    }

    [Fact]
    public async Task Gereksiz_dosya_birikince_boyutu_soylenir()
    {
        _computer.Scan = ResultOf(Samples.Temp, Samples.Chrome, Samples.Packages);

        await CreateReminder().RunAsync(CancellationToken.None);

        Assert.Equal(["3,6 GB gereksiz dosya birikti: Sen onaylamadan bir şey silinmez."], _notifier.Shown);
    }

    [Fact]
    public async Task Hile_kalintisi_one_gecer()
    {
        await CreateReminder().RunAsync(CancellationToken.None);

        Assert.Equal(
            ["Hile kalıntısı bulundu: 1 öğe hileye ait görünüyor. Ayrıca 4,3 GB gereksiz dosya birikti. Sen onaylamadan bir şey silinmez."],
            _notifier.Shown);
    }

    [Fact]
    public async Task Yalnizca_supheli_varsa_hile_bulundu_denmez()
    {
        _computer.Scan = ResultOf(Samples.Suspicious, Samples.Suspicious with { Key = "hile:ikinci" });

        await CreateReminder().RunAsync(CancellationToken.None);

        Assert.Equal(["2 şüpheli öğe bulundu: Hile kalıntısı olabilir. Sen onaylamadan bir şey silinmez."], _notifier.Shown);
    }

    [Fact]
    public async Task Gormek_istenince_sonuc_pencere_icin_saklanir()
    {
        _notifier.Answer = Task.FromResult<bool?>(true);
        Reminder reminder = CreateReminder();

        Assert.True(await reminder.RunAsync(CancellationToken.None));

        Assert.Same(_computer.Scan, reminder.Result);
    }

    [Fact]
    public async Task Oyun_acikken_ne_taranir_ne_haber_verilir()
    {
        var states = new Queue<Attention>([Attention.Busy, Attention.Busy, Attention.Available, Attention.Busy, Attention.Away, Attention.Available]);
        var log = new List<string>();
        _notifier.State = () =>
        {
            Attention state = states.Dequeue();
            log.Add($"{state}, tarama {_computer.Scans}, haber {_notifier.Shown.Count}");
            return state;
        };

        await CreateReminder().RunAsync(CancellationToken.None);

        Assert.Equal(
            [
                "Busy, tarama 0, haber 0",
                "Busy, tarama 0, haber 0",
                "Available, tarama 0, haber 0",
                "Busy, tarama 1, haber 0",
                "Away, tarama 1, haber 0",
                "Available, tarama 1, haber 0",
            ],
            log);
        Assert.Single(_notifier.Shown);
    }

    [Fact]
    public async Task Oyun_baslayinca_cekilen_haber_oyun_bitince_yeniden_gosterilir()
    {
        var states = new Queue<Attention>([Attention.Available, Attention.Available, Attention.Busy, Attention.Available]);
        _notifier.Answer = Task.FromResult<bool?>(null);
        _notifier.State = () =>
        {
            Attention state = states.Dequeue();
            if (state == Attention.Busy)
            {
                _notifier.Answer = Task.FromResult<bool?>(true);
            }

            return state;
        };

        Assert.True(await CreateReminder().RunAsync(CancellationToken.None));

        Assert.Equal((2, 1), (_notifier.Shown.Count, _computer.Scans));
    }

    [Fact]
    public async Task Kullanici_basinda_degilken_de_taranir()
    {
        _notifier.State = () => _computer.Scans == 0 ? Attention.Away : Attention.Available;

        await CreateReminder().RunAsync(CancellationToken.None);

        Assert.Single(_notifier.Shown);
    }

    [Fact]
    public async Task Kullanici_hic_uygun_olmazsa_vazgecilir()
    {
        _notifier.State = () => Attention.Busy;

        Assert.False(await CreateReminder().RunAsync(CancellationToken.None));

        Assert.Equal((0, 0), (_computer.Scans, _notifier.Shown.Count));
    }

    [Fact]
    public async Task Pencere_acilinca_tarama_da_haber_de_birakilir()
    {
        using var stop = new CancellationTokenSource();
        _notifier.Answer = new TaskCompletionSource<bool?>().Task;
        Task<bool> reminder = CreateReminder().RunAsync(stop.Token);
        Assert.Single(_notifier.Shown);

        await stop.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => reminder);
    }

    private static ScanResult ResultOf(params Finding[] findings) => new(findings, [], TimeSpan.Zero, DateTime.Now);

    private Reminder CreateReminder() => new(_computer, _notifier)
    {
        CheckInterval = TimeSpan.FromMilliseconds(1),
        LongestWait = TimeSpan.FromMilliseconds(20),
    };
}
