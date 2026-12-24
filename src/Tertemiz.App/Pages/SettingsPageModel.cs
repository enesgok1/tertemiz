using System.Windows.Input;
using Tertemiz.App.Controls;
using Tertemiz.App.Mvvm;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Model;
using Tertemiz.Core.Settings;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

/// <summary>Kullanıcının tercihleri. Kaydet düğmesi yok: seçilen hemen geçerli olur.</summary>
public sealed class SettingsPageModel : PageModel
{
    private readonly IComputer _computer;
    private readonly Prompts _prompts;
    private readonly Choices<ReminderFrequency> _reminder;
    private bool _isApplyingReminder;

    public SettingsPageModel(IComputer computer, Prompts prompts)
        : base(PageKind.Settings, "Ayarlar", Glyphs.Settings)
    {
        ArgumentNullException.ThrowIfNull(computer);
        _computer = computer;
        _prompts = prompts;
        AppSettings settings = computer.Settings;
        _reminder = new Choices<ReminderFrequency>(
            [new(ReminderFrequency.Off, "Kapalı"), new(ReminderFrequency.Weekly, "Haftada bir"), new(ReminderFrequency.Monthly, "Ayda bir")],
            settings.Reminder,
            _ => ApplyReminder());
        Rows =
        [
            new("Görünüm", null, new Choices<AppTheme>(
                [new(AppTheme.System, "Windows'a uy"), new(AppTheme.Light, "Açık"), new(AppTheme.Dark, "Koyu")],
                settings.Theme,
                theme =>
                {
                    settings.Theme = theme;
                    ThemeChanged?.Invoke(this, EventArgs.Empty);
                    Save();
                })),
            new(
                "Hatırlatma",
                "Seçtiğin aralıkla akşam 19:00'da bilgisayarı arkada tarar; tam ekran oyun ya da film açıksa bitmesini bekler. "
                    + "Hile kalıntısı bulursa ya da en az 1 GB gereksiz dosya birikmişse ekranın köşesinde haber verir. Kendiliğinden bir şey silmez.",
                _reminder),
            new(
                "Karantinada saklama süresi",
                "Silinen hile ve program kalıntıları bu süre içinde geri yüklenebilir. Süresi dolanlar Tertemiz açılınca silinir.",
                Days(AppSettings.QuarantineChoices, settings.QuarantineDays, days => settings.QuarantineDays = days)),
            new(
                CategoryInfo.For(FindingCategory.Leftovers).Title,
                "Kaldırılmış programlardan kalanlar, en az bu kadar süredir dokunulmadıysa önerilir. Sonraki taramada geçerli olur.",
                Days(AppSettings.AgeChoices, settings.LeftoverAgeDays, days => settings.LeftoverAgeDays = days)),
            new(
                CategoryInfo.For(FindingCategory.OldDownloads).Title,
                "İndirilenler klasöründeki kurulum dosyaları ve arşivler, en az bu kadar süredir duruyorsa önerilir. "
                    + "Sonraki taramada geçerli olur.",
                Days(AppSettings.AgeChoices, settings.DownloadAgeDays, days => settings.DownloadAgeDays = days)),
        ];
        OpenAppFolder = new Command(() =>
        {
            if (!_computer.OpenAppFolder())
            {
                _prompts.Notify("Klasör açılamadı. Tekrar dene.");
            }
        });
        ShowIgnored();
    }

    /// <summary>Kullanıcı başka bir görünüm seçti; yeni değer ayarlarda.</summary>
    public event EventHandler? ThemeChanged;

    public IReadOnlyList<SettingRow> Rows { get; }

    /// <summary>Tertemiz'in masaüstündeki ve Başlat menüsündeki kısayolları. Yerlerinde olup olmadıkları okunana kadar boş.</summary>
    public IReadOnlyList<ShortcutRow> Shortcuts
    {
        get;
        private set => Set(ref field, value);
    } = [];

    /// <summary>Kullanıcının "bir daha önerme" dedikleri, en son gizlenen üstte.</summary>
    public IReadOnlyList<IgnoredRow> Ignored
    {
        get;
        private set => Set(ref field, value);
    } = [];

    /// <summary>"Tertemiz 1.0.0" gibi.</summary>
    public string Version { get; } = $"Tertemiz {typeof(SettingsPageModel).Assembly.GetName().Version?.ToString(3)}";

    public ICommand OpenAppFolder { get; }

    /// <summary>Temizlik sayfasında yeni bir öğe gizlenmiş, kısayollardan biri elle silinmiş olabilir.</summary>
    public override async Task ShowAsync()
    {
        ShowIgnored();
        IReadOnlyList<ShortcutPlace> places = await _computer.ReadShortcutsAsync();
        if (Shortcuts.Count == 0)
        {
            Shortcuts = [.. Enum.GetValues<ShortcutPlace>().Select(place => new ShortcutRow(place, _computer, _prompts))];
        }

        foreach (ShortcutRow row in Shortcuts)
        {
            row.Show(places.Contains(row.Place));
        }
    }

    private Choices<int> Days(IReadOnlyList<int> values, int selected, Action<int> apply) => new(
        [.. values.Select(days => new Choice<int>(days, days == 0 ? "Ben silene kadar" : $"{Format.Number(days)} gün"))],
        selected,
        days =>
        {
            apply(days);
            Save();
        });

    private void ShowIgnored()
    {
        IgnoredItem[] items = [.. Enumerable.Reverse(_computer.Settings.Ignored)];

        // Değişen bir şey yoksa satırlar yeniden kurulmaz: klavye odağı yerinde kalır.
        if (!items.SequenceEqual(Ignored.Select(row => row.Item)))
        {
            Ignored = [.. items.Select(item => new IgnoredRow(item, RestoreIgnored))];
        }
    }

    private void RestoreIgnored(IgnoredItem item)
    {
        _computer.Settings.Ignored.Remove(item);
        ShowIgnored();
        if (Save())
        {
            _prompts.Notify($"Sonraki taramada yeniden önerilecek: {item.Title}");
        }
    }

    /// <summary>
    /// Hatırlatma görevini seçime uydurur. Kullanıcı sonucu beklemeden başka birini seçerse istekler üst üste binmez,
    /// son seçime uyana kadar sırayla denenir. Kurulamazsa ekran eskisine döner: açık görünüp çalışmayan hatırlatma olmaz.
    /// </summary>
    private async void ApplyReminder()
    {
        if (_isApplyingReminder)
        {
            return;
        }

        _isApplyingReminder = true;
        try
        {
            AppSettings settings = _computer.Settings;
            while (_reminder.Value != settings.Reminder)
            {
                ReminderFrequency wanted = _reminder.Value;
                if (await _computer.ApplyReminderAsync(wanted))
                {
                    settings.Reminder = wanted;
                    Save();
                }
                else if (_reminder.Value == wanted)
                {
                    _reminder.Selected = _reminder.Items.First(item => item.Value == settings.Reminder);
                    _prompts.Notify(_computer.IsElevated
                        ? "Hatırlatma ayarlanamadı. Tekrar dene."
                        : "Hatırlatma ayarlanamadı. Tertemiz'i yönetici olarak açıp tekrar dene.");
                }
            }
        }
        finally
        {
            _isApplyingReminder = false;
        }
    }

    /// <summary>Ayarlar dosyaya yazılamazsa kullanıcıya söyler ve yanlış döner.</summary>
    private bool Save()
    {
        bool saved = _computer.SaveSettings();
        if (!saved)
        {
            _prompts.Notify("Ayar kaydedilemedi, Tertemiz kapanınca eski haline döner. Tekrar dene.");
        }

        return saved;
    }
}
