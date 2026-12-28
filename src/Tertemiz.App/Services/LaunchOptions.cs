using System.Globalization;
using Tertemiz.Core.Settings;

namespace Tertemiz.App.Services;

/// <summary>Menüdeki sayfalar, menüdeki sırasıyla.</summary>
public enum PageKind
{
    Scan,
    Cheats,
    Space,
    LargeFiles,
    Duplicates,
    Programs,
    Startup,
    Protection,
    Quarantine,
    Settings,
}

/// <summary>
/// Programın başlangıç seçenekleri. Bunları kullanıcı yazmaz; hatırlatma görevi ve yönetici olarak yeniden açılış verir.
/// </summary>
/// <param name="Remind">Pencere açmadan bak, gerekiyorsa bildirim göster.</param>
/// <param name="PreviousProcess">Yerini aldığımız, kapanması beklenecek program.</param>
/// <param name="Page">Açılınca gösterilecek sayfa. Verildiyse kullanıcı yarıda kalan işine dönüyordur.</param>
public sealed record LaunchOptions(bool Remind, int? PreviousProcess, PageKind? Page)
{
    private const string WaitArgument = "--bekle";
    private const string PageArgument = "--sayfa";

    /// <summary>Tanınmayan ya da bozuk seçenek yok sayılır; program normal açılır.</summary>
    public static LaunchOptions Parse(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        return new LaunchOptions(
            arguments.Contains(ReminderTask.Argument),
            int.TryParse(ValueOf(WaitArgument), NumberStyles.None, CultureInfo.InvariantCulture, out int process) ? process : null,
            Enum.TryParse(ValueOf(PageArgument), out PageKind page) && Enum.IsDefined(page) ? page : null);

        string? ValueOf(string name)
        {
            int index = arguments.ToList().IndexOf(name);
            return index >= 0 && index + 1 < arguments.Count ? arguments[index + 1] : null;
        }
    }

    public static IReadOnlyList<string> ForRestart(PageKind page, int process) =>
        [WaitArgument, process.ToString(CultureInfo.InvariantCulture), PageArgument, page.ToString()];
}
