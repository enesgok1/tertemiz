using Tertemiz.Core.Platform;
using Tertemiz.Core.Settings;
using Tertemiz.Tests.Support;

namespace Tertemiz.Tests.Settings;

public sealed class SettingsTests : IDisposable
{
    private readonly Sandbox _pc = new();
    private readonly SettingsStore _store;

    public SettingsTests() => _store = new SettingsStore(_pc.Paths);

    private string SettingsFile => Path.Combine(_pc.Paths.AppHome, "ayarlar.json");

    public void Dispose() => _pc.Dispose();

    [Fact]
    public void Dosya_yoksa_varsayilan_ayarlar_gelir()
    {
        AppSettings settings = _store.Read();

        Assert.Equal((AppTheme.System, ReminderFrequency.Off, 30, 30, 30), (settings.Theme, settings.Reminder, settings.QuarantineDays, settings.LeftoverAgeDays, settings.DownloadAgeDays));
        Assert.Empty(settings.Ignored);
    }

    [Fact]
    public void Ayarlar_kaydedilip_aynen_okunur()
    {
        var settings = new AppSettings { Theme = AppTheme.Dark, Reminder = ReminderFrequency.Weekly, QuarantineDays = 0, LeftoverAgeDays = 90, DownloadAgeDays = 180 };
        settings.Ignored.Add(new IgnoredItem("kalinti:örnek", "Örnek kalıntı"));

        Assert.True(_store.Write(settings));

        AppSettings read = _store.Read();
        Assert.Equal((AppTheme.Dark, ReminderFrequency.Weekly, 0, 90, 180), (read.Theme, read.Reminder, read.QuarantineDays, read.LeftoverAgeDays, read.DownloadAgeDays));
        Assert.Equal(new IgnoredItem("kalinti:örnek", "Örnek kalıntı"), Assert.Single(read.Ignored));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "QuarantineDays": -5, "LeftoverAgeDays": 1 }""")]
    [InlineData("""{ "Ignored": null }""")]
    [InlineData("""{ "Theme": "Mor" }""")]
    [InlineData("bozuk")]
    public void Eksik_ya_da_gecersiz_deger_varsayilana_doner(string content)
    {
        Sandbox.TextFile(SettingsFile, content);

        AppSettings settings = _store.Read();

        Assert.Equal((AppTheme.System, 30, 30), (settings.Theme, settings.QuarantineDays, settings.LeftoverAgeDays));
        Assert.Empty(settings.Ignored);
    }

    [Theory]
    [InlineData(ReminderFrequency.Weekly, "2026-12-31T19:00:00")]
    [InlineData(ReminderFrequency.Monthly, "2027-01-23T19:00:00")]
    public void Hatirlatma_ilk_kez_bir_sonraki_donemde_calisir(ReminderFrequency frequency, string start)
    {
        string xml = ReminderTask.Describe(frequency, @"C:\Araçlar & Oyun\Tertemiz.exe", new DateTime(2026, 12, 24, 10, 0, 0));

        Assert.Contains($"<StartBoundary>{start}</StartBoundary>", xml, StringComparison.Ordinal);
        ScheduledTask task = ScheduledTasks.Parse(@"\Deneme", xml, enabled: true);
        Assert.Equal(@"""C:\Araçlar & Oyun\Tertemiz.exe""", task.Command);
        Assert.Equal("--hatirlat", task.Arguments);
        Assert.False(task.StartsAtLogon);
    }

    [Fact]
    public void Tasinan_programin_hatirlatma_gorevi_taninir()
    {
        string xml = ReminderTask.Describe(ReminderFrequency.Weekly, @"C:\Araçlar & Oyun\Tertemiz.exe", DateTime.Now);

        Assert.True(ReminderTask.Opens(xml, @"c:\araçlar & oyun\Tertemiz.exe"));
        Assert.False(ReminderTask.Opens(xml, @"D:\Tertemiz.exe"));
    }

    [Fact]
    public void Hatirlatma_tanimini_windows_kabul_eder()
    {
        // Deneme görevi birkaç saniye bile yaşasa tetiklenmez: ilk çalışması günler sonra.
        foreach (ReminderFrequency frequency in new[] { ReminderFrequency.Weekly, ReminderFrequency.Monthly })
        {
            string task = $@"\TertemizTest-{Guid.NewGuid():N}";
            try
            {
                Assert.True(ScheduledTasks.Create(task, ReminderTask.Describe(frequency, @"C:\yok\Tertemiz.exe", DateTime.Now)));
            }
            finally
            {
                Assert.True(ScheduledTasks.Delete(task));
            }
        }
    }
}
