using System.Windows.Input;
using Tertemiz.App.Mvvm;
using Tertemiz.App.Services;

namespace Tertemiz.App.Shell;

/// <summary>Satırların "…" menüsündeki ortak işler. Bulunan bir dosya hiçbir zaman açılmaz, yalnızca yeri gösterilir.</summary>
internal static class PathCommands
{
    public static ICommand Show(string path, IComputer computer, Prompts prompts) => new Command(() =>
    {
        if (!computer.ShowInFolder(path))
        {
            prompts.Notify("Klasör açılamadı. Dosya bu arada silinmiş ya da taşınmış olabilir.");
        }
    });

    public static ICommand Copy(string path, IComputer computer, Prompts prompts) => new Command(() =>
        prompts.Notify(computer.CopyText(path) ? "Konum kopyalandı." : "Kopyalanamadı. Tekrar dene."));
}
