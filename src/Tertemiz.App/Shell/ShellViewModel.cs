using System.Collections.ObjectModel;
using Tertemiz.App.Mvvm;
using Tertemiz.App.Pages;
using Tertemiz.App.Services;

namespace Tertemiz.App.Shell;

/// <summary>Ana pencere: menü, açık sayfa, silme onayı ve bildirimler.</summary>
public sealed class ShellViewModel : Observable
{
    public ShellViewModel(IComputer computer)
    {
        Flow = new CleanupFlow(computer, () => Open(PageKind.Quarantine));
        Pages =
        [
            new ScanPageModel(computer, Prompts, Flow),
        ];
        Current = Pages[0];
    }

    public IReadOnlyList<PageModel> Pages { get; }

    /// <summary>
    /// En az bir kez açılan sayfalar. Ekranları pencerede durur, yalnızca biri görünür; böylece sayfaya dönünce
    /// kaydırma yeri ve açık başlıklar kaybolmaz, hiç açılmayanlar da boşuna hazırlanmaz.
    /// </summary>
    public ObservableCollection<PageModel> Opened { get; } = [];

    public Prompts Prompts { get; } = new();

    public CleanupFlow Flow { get; }

    public PageModel Current
    {
        get;
        set
        {
            // Menüde seçili satıra Ctrl ile tıklanınca liste seçimi kaldırmaya çalışır; açık sayfa yine açık kalır.
            if (value is null || value == field)
            {
                Raise();
                return;
            }

            if (field is not null)
            {
                field.IsCurrent = false;
            }

            if (!Opened.Contains(value))
            {
                Opened.Add(value);
            }

            field = value;
            field.IsCurrent = true;
            Raise();
            Refresh();
        }
    }

    public void Open(PageKind kind) => Current = Pages.First(page => page.Kind == kind);

    /// <summary>Yönetici olarak yeniden açılınca kalınan yerden sürer; sonuçlar kapanan pencerede kaldığı için tarama baştan yapılır.</summary>
    public void Resume(PageKind kind)
    {
        Open(kind);
        if (Current is ScanPageModel scan)
        {
            scan.Scan.Execute(null);
        }
    }

    /// <summary>
    /// Açık sayfanın bilgisini tazeler. Sonucu beklenmez; hata olursa uygulamanın genel yakalayıcısına gider.
    /// </summary>
    public async void Refresh()
    {
        await Current.ShowAsync();
        if (Flow.Stage == CleanupStage.Confirm)
        {
            await Flow.RefreshOpenProgramsAsync();
        }
    }
}
