using System.Collections.ObjectModel;
using Tertemiz.App.Mvvm;
using Tertemiz.App.Pages;
using Tertemiz.App.Services;
using Tertemiz.Core.Scanning;

namespace Tertemiz.App.Shell;

/// <summary>Ana pencere: menü, açık sayfa, silme onayı ve bildirimler.</summary>
public sealed class ShellViewModel : Observable
{
    public ShellViewModel(IComputer computer)
    {
        Flow = new CleanupFlow(computer, () => Open(PageKind.Quarantine));
        Settings = new SettingsPageModel(computer, Prompts);
        var protection = new ProtectionPageModel(computer, Prompts);
        Pages =
        [
            new ScanPageModel(computer, Prompts, Flow),
            new CheatsPageModel(computer, Prompts, Flow),
            new SpacePageModel(computer, Prompts),
            new LargeFilesPageModel(computer, Prompts, Flow),
            new DuplicatesPageModel(computer, Prompts, Flow),
            new ProgramsPageModel(computer, Prompts, Flow),
            new StartupPageModel(computer, Prompts),
            protection,
            new QuarantinePageModel(computer, Prompts),
            Settings,
        ];
        Current = Pages[0];

        // Önemli bir koruma sorunu varsa kullanıcı sayfayı açmadan da menüde görsün.
        Load(protection);
    }

    public IReadOnlyList<PageModel> Pages { get; }

    /// <summary>
    /// En az bir kez açılan sayfalar. Ekranları pencerede durur, yalnızca biri görünür; böylece sayfaya dönünce
    /// kaydırma yeri ve açık başlıklar kaybolmaz, hiç açılmayanlar da boşuna hazırlanmaz.
    /// </summary>
    public ObservableCollection<PageModel> Opened { get; } = [];

    public Prompts Prompts { get; } = new();

    public CleanupFlow Flow { get; }

    public SettingsPageModel Settings { get; }

    public PageModel Current
    {
        get;
        set
        {
            // Liste, seçimi kaldırmak isterse (Ctrl ile tıklama) null gönderir; bkz. ChoiceList.
            if (value is null || value == field)
            {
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
        if (Current is ScanPageModel { Stage: ScanStage.Ready } scan)
        {
            scan.Scan.Execute(null);
        }
    }

    /// <summary>Hatırlatmanın bitirdiği taramayı gösterir; kullanıcı aynı taramayı bir daha beklemez.</summary>
    public void ShowResults(ScanResult result)
    {
        Open(PageKind.Scan);
        ((ScanPageModel)Current).ShowResults(result);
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

    private static async void Load(PageModel page) => await page.ShowAsync();
}
