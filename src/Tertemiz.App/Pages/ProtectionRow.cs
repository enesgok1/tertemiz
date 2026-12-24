using System.Windows.Input;
using Tertemiz.App.Controls;
using Tertemiz.App.Mvvm;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Security;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

/// <summary>Bir ayarın altında tek tek kaldırılabilen kayıt: virüs taramasının atladığı bir yer ya da hosts dosyasının bir satırı.</summary>
/// <param name="Remove">Buradan kaldırılamıyorsa null.</param>
public sealed record ProtectionItem(string Text, string Description, string RemoveText, ICommand? Remove)
{
    /// <summary>Ekran okuyucunun düğme için okuduğu.</summary>
    public string RemoveAnnouncement => $"{RemoveText}: {Text}";
}

/// <summary>Bir güvenlik ayarı ve onun için yapılabilecekler. Yolunda olan ayarda yapılacak bir şey gösterilmez.</summary>
public sealed class ProtectionRow
{
    /// <summary>Reklam engelleyenlerin hosts dosyasında binlerce satır olabiliyor; önemliler listenin başında gelir.</summary>
    private const int HostsLimit = 20;

    private readonly IComputer _computer;
    private readonly Prompts _prompts;
    private readonly Func<Task> _reload;

    public ProtectionRow(ProtectionCheck check, IComputer computer, Prompts prompts, Func<Task> reload)
    {
        ArgumentNullException.ThrowIfNull(check);
        ArgumentNullException.ThrowIfNull(computer);
        _computer = computer;
        _prompts = prompts;
        _reload = reload;
        Level = check.Level;
        Title = check.Title;
        Detail = check.Detail;
        if (Level == ProtectionLevel.Good)
        {
            return;
        }

        (LevelText, Tone) = Level switch
        {
            ProtectionLevel.Danger => ("Önemli", Tone.Danger),
            ProtectionLevel.Attention => ("Göz at", Tone.Warn),
            _ => ("Bilinmiyor", Tone.Neutral),
        };
        Script = check.Command;
        Items = [.. check.Exclusions.Select(Item), .. check.Hosts.Take(HostsLimit).Select(Item)];
        MoreText = check.Hosts.Count > HostsLimit
            ? $"{Format.Number(check.Hosts.Count - HostsLimit)} satır daha var. Üsttekileri kapattıkça sıradakiler gelir."
            : null;
        if (check.SettingsPage is { } settingsPage)
        {
            OpenSettings = new Command(() => Report(_computer.Open(settingsPage), null, "Ayar sayfası açılamadı. Windows Ayarları'ndan elle aç."));
        }

        if (check.Command is { } script)
        {
            CopyScript = new Command(() => Report(_computer.CopyText(script), "Komut kopyalandı.", "Kopyalanamadı. Tekrar dene."));
        }

        if (!computer.IsElevated && (check.NeedsAdmin || check.Hosts.Count > 0))
        {
            RestartElevated = new Command(() => _computer.RestartElevated(PageKind.Protection));
        }
    }

    public ProtectionLevel Level { get; }

    public string? LevelText { get; }

    public Tone Tone { get; }

    public string Title { get; }

    public string Detail { get; }

    /// <summary>Windows'ta düğmesi olmayan ayarı düzelten komut; kullanıcı kendisi çalıştırır.</summary>
    public string? Script { get; }

    public IReadOnlyList<ProtectionItem> Items { get; } = [];

    public string? MoreText { get; }

    public ICommand? OpenSettings { get; }

    public ICommand? CopyScript { get; }

    public ICommand? RestartElevated { get; }

    private ProtectionItem Item(DefenderExclusion exclusion)
    {
        string kind = exclusion.Kind switch
        {
            ExclusionKind.Extension => "Dosya türü",
            ExclusionKind.Process => "Programın açtığı dosyalar",
            _ => "Klasör ya da dosya",
        };
        return exclusion.FromPolicy
            ? new ProtectionItem(exclusion.Value, $"{kind} · Bir yönetici ilkesiyle eklenmiş, buradan kaldırılamaz.", "Kaldır", null)
            : new ProtectionItem(exclusion.Value, kind, "Kaldır", new AsyncCommand(() => RemoveAsync(exclusion)));
    }

    private ProtectionItem Item(HostsEntry entry) => new(
        string.Join(", ", entry.Names),
        entry.Blocks ? "Açılması engellenmiş" : $"Yönlendirildiği adres: {entry.Address}",
        "Kapat",
        _computer.IsElevated ? new AsyncCommand(() => DisableAsync(entry)) : null);

    /// <summary>Kaldırılan yer hemen taranır ve içindeki dosyalar karantinaya alınabilir; o yüzden önce sorulur.</summary>
    private async Task RemoveAsync(DefenderExclusion exclusion)
    {
        var question = new Question(
            "Artık taransın mı?",
            $"{exclusion.Value}\n\nVirüs taraması bunu atlamayacak. Zararlı bulduğu dosyaları karantinaya alabilir.",
            "Taransın");
        if (await _prompts.AskAsync(question))
        {
            _prompts.Notify("Listeden kaldırılıyor…");
            Report(
                await _computer.RemoveExclusionAsync(exclusion),
                "Listeden kaldırıldı, artık taranıyor.",
                "Kaldırılamadı. Windows Güvenliği'nden kaldırmayı dene.");
            await _reload();
        }
    }

    private async Task DisableAsync(HostsEntry entry)
    {
        Report(
            await _computer.DisableHostsEntryAsync(entry),
            "Yönlendirme kapatıldı. Dosyanın eski hali yedeklendi.",
            "Kapatılamadı. Bir virüs koruma programı bu dosyayı kilitlemiş olabilir.");
        await _reload();
    }

    private void Report(bool done, string? success, string failure)
    {
        if ((done ? success : failure) is { } message)
        {
            _prompts.Notify(message);
        }
    }
}
