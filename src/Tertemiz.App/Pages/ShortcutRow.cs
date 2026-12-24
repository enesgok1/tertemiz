using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Settings;

namespace Tertemiz.App.Pages;

/// <summary>Tertemiz'in kısayolunun konabileceği bir yer ve yanındaki aç/kapat düğmesi.</summary>
public sealed class ShortcutRow(ShortcutPlace place, IComputer computer, Prompts prompts) : SwitchRow(isOn: false, prompts)
{
    public ShortcutPlace Place => place;

    public string Title => place == ShortcutPlace.Desktop ? "Masaüstü" : "Başlat menüsü";

    public string Description => place == ShortcutPlace.Desktop
        ? "Masaüstüne Tertemiz simgesi koyar."
        : "Başlat'ta “Tertemiz” yazınca çıkar.";

    /// <summary>Ekran okuyucu düğmenin yanındaki başlığı görmez; neyin açılıp kapandığı adında yazar.</summary>
    public string Announcement => $"{Title} kısayolu";

    protected override Task<bool> ApplyAsync(bool isOn) => computer.SetShortcutAsync(place, isOn);

    protected override string FailureText(bool isOn) => isOn
        ? $"{Announcement} eklenemedi. Orada “Tertemiz” adında başka bir dosya olabilir."
        : $"{Announcement} kaldırılamadı. Tekrar dene.";
}
