using System.Windows.Input;
using Tertemiz.App.Controls;
using Tertemiz.App.Mvvm;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Space;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

/// <summary>Haritası çıkarılabilen disk: doluluğu, ne hızla dolduğu ve sağlığı.</summary>
public sealed class SpaceDriveCard(DriveTrend trend, DiskHealth? health, Func<DriveUsage, Task> map)
{
    public DriveCard Card { get; } = new(trend.Usage);

    public string ChangeText { get; } = Describe(trend.Change);

    public string HealthText { get; } = health?.Condition switch
    {
        DiskCondition.Good => "Windows bu diskte bir sorun bildirmiyor.",
        DiskCondition.WornOut => "Bu disk yazma ömrünün sonuna yaklaştı. Önemli dosyalarını yedekle, yeni disk almayı düşün.",
        DiskCondition.Failing => "Bu disk arıza bildiriyor. Önemli dosyalarını hemen başka bir yere yedekle.",
        _ => "Diskin sağlığı okunamadı. Bazı diskler bu bilgiyi vermez.",
    };

    public Tone HealthTone { get; } = health?.Condition switch
    {
        DiskCondition.Good => Tone.Good,
        DiskCondition.WornOut => Tone.Warn,
        DiskCondition.Failing => Tone.Danger,
        _ => Tone.Neutral,
    };

    public ICommand Map { get; } = new AsyncCommand(() => map(trend.Usage));

    private static string Describe(UsageChange? change)
    {
        if (change is null)
        {
            return "Doluluk takibi başladı. Diskin ne kadar dolduğunu sonraki günlerde burada göreceksin.";
        }

        string since = change.Days == 1 ? "Dünden beri" : $"Son {Format.Number(change.Days)} günde";
        return Math.Abs(change.Bytes) < SpaceHistory.Noticeable ? $"{since} belirgin bir değişiklik yok."
            : change.Bytes > 0 ? $"{since} {Format.Size(change.Bytes)} doldu."
            : $"{since} {Format.Size(-change.Bytes)} boşaldı.";
    }
}

/// <summary>Windows'un kendi tuttuğu bir yer ve onu yöneten düğme.</summary>
public sealed record WindowsSpaceRow(string Title, string Size, string Text, string ActionText, string ActionIcon, ICommand Action)
{
    /// <summary>Ekran okuyucunun düğme için okuduğu.</summary>
    public string ActionName => $"{ActionText}: {Title}";
}
