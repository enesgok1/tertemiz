using System.Windows.Input;
using Tertemiz.App.Controls;
using Tertemiz.App.Mvvm;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Model;
using Tertemiz.Core.Security;
using Tertemiz.Core.Settings;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

/// <summary>Sonuçlardaki tek bir öneri.</summary>
public sealed class FindingRow : SelectableRow
{
    private const int LocationLength = 90;

    private readonly IComputer _computer;
    private readonly Prompts _prompts;

    /// <param name="ignore">"Bir daha önerme" seçilince çağrılır: satırı listeden çıkarır, sonra <see cref="StopSuggesting"/>.</param>
    public FindingRow(Finding finding, IComputer computer, Prompts prompts, Action<FindingRow> ignore, Action onSelectionChanged)
        : base(computer.IsElevated || !finding.RequiresAdmin, finding.Recommended, onSelectionChanged)
    {
        Finding = finding;
        _computer = computer;
        _prompts = prompts;
        string path = finding.OpenablePath ?? finding.Location ?? finding.Title;
        ShowInFolder = PathCommands.Show(path, computer, prompts);
        CopyLocation = PathCommands.Copy(path, computer, prompts);
        ScanWithDefender = new AsyncCommand(ScanWithDefenderAsync);
        Ignore = new Command(() => ignore(this));
    }

    public Finding Finding { get; }

    public string Title => Finding.Title;

    public string About => Finding.About;

    public string Reason => Finding.Reason;

    /// <summary>Silinince ne olacağı ve geri alınıp alınamayacağı.</summary>
    public string Effect => Finding.Effect + Finding.Method switch
    {
        RemovalMethod.Quarantine => " Karantinada bekler, yanlışsa geri yükleyebilirsin.",
        RemovalMethod.RecycleBin => " Geri Dönüşüm Kutusu'na gider, istersen oradan geri alırsın.",
        _ => " Kalıcı silinir.",
    };

    /// <summary>Ekran okuyucunun satır adından sonra okuduğu açıklama.</summary>
    public string Explanation => $"{About} Neden önerildi? {Reason} Silersen ne olur? {Effect}";

    /// <summary>Boyutu; yer kaplamıyorsa boş.</summary>
    public string Size => Finding.Size == 0 ? "" : Format.Size(Finding.Size);

    /// <summary>Yeri ve son kullanıldığı zaman, tek satırda.</summary>
    public string Place => string.Join(" · ", new[]
    {
        Finding.Location is { } location ? Format.ShortenPath(location, LocationLength) : null,
        Finding.LastActivity is { } activity ? $"Son hareket: {Format.Ago(activity.ToLocalTime(), DateTime.Now)}" : null,
    }.OfType<string>());

    public string? BadgeText => Finding.Label ?? Finding.Risk switch
    {
        RiskLevel.Review => "Gözden geçir",
        RiskLevel.Caution => "Dikkat",
        _ => null,
    };

    public Tone BadgeTone => Finding switch
    {
        { Category: FindingCategory.Cheats } => CertaintyOf(Finding) switch
        {
            0 => Tone.Danger,
            1 => Tone.Warn,
            _ => Tone.Neutral,
        },
        { Risk: RiskLevel.Caution } => Tone.Warn,
        _ => Tone.Neutral,
    };

    public string? Warning => Finding.Warning;

    /// <summary>Yönetici izni olmadığı için seçilemiyor.</summary>
    public bool NeedsAdmin => !IsSelectable;

    /// <summary>Programı şu an açık olduğu için temizlenemez.</summary>
    public bool IsProgramOpen
    {
        get;
        set => Set(ref field, value);
    }

    /// <summary>Defender taramasının durumu ya da sonucu; taranmadıysa null.</summary>
    public string? DefenderText
    {
        get;
        private set => Set(ref field, value);
    }

    public Tone DefenderTone
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>Dosya sisteminde bir yeri var mı? Kayıt defteri önerilerinde yoktur.</summary>
    public bool HasFolder => Finding.OpenablePath is not null;

    public ICommand ShowInFolder { get; }

    public ICommand CopyLocation { get; }

    public ICommand ScanWithDefender { get; }

    public ICommand Ignore { get; }

    /// <summary>Ekran okuyucunun satır için okuduğu.</summary>
    public string Announcement => string.Join(", ", new[] { Title, Size, BadgeText }.Where(text => !string.IsNullOrEmpty(text)));

    /// <summary>Hile bulgusunun kesinliği: 0 kesin, 1 muhtemel, 2 şüpheli.</summary>
    internal static int CertaintyOf(Finding finding) => finding.Label switch
    {
        "Kesin" => 0,
        "Muhtemel" => 1,
        _ => 2,
    };

    /// <summary>Öneriyi "Bir daha önerme" listesine yazar ve geri alma düğmesiyle haber verir.</summary>
    /// <param name="restore">Geri alınırsa satırı listedeki yerine koyar.</param>
    public void StopSuggesting(Action restore)
    {
        var ignored = new IgnoredItem(Finding.Key, Title);
        List<IgnoredItem> list = _computer.Settings.Ignored;
        list.Add(ignored);
        string notice = _computer.SaveSettings() ? "Bir daha önerilmeyecek" : "Ayar kaydedilemedi, yalnızca Tertemiz kapanana kadar önerilmeyecek";
        _prompts.Notify($"{notice}: {Title}", "Geri al", () =>
        {
            list.Remove(ignored);
            restore();
            if (!_computer.SaveSettings())
            {
                _prompts.Notify($"Ayar kaydedilemedi, sonraki açılışta yine önerilmeyecek: {Title}");
            }
        });
    }

    private async Task ScanWithDefenderAsync()
    {
        if (Finding.OpenablePath is not { } path)
        {
            return;
        }

        (DefenderText, DefenderTone) = ("Microsoft Defender tarıyor…", Tone.Neutral);
        DefenderResult result = await _computer.ScanWithDefenderAsync(path, CancellationToken.None);
        (DefenderText, DefenderTone) = result.Verdict switch
        {
            DefenderVerdict.Clean => ("Microsoft Defender burada zararlı bir şey bulmadı.", Tone.Good),
            DefenderVerdict.Threat => ($"Microsoft Defender bunu zararlı sayıyor: {string.Join(", ", result.Threats)}", Tone.Danger),
            _ => ("Microsoft Defender tarayamadı. Kapalı olabilir; Koruma sayfasına bak.", Tone.Warn),
        };
    }
}
