using System.Diagnostics;
using System.Security.Principal;
using System.Windows.Automation;

namespace Tertemiz.SmokeTest;

/// <summary>Programı ekran okuyucunun gördüğü yerden kullanır: açar, tarar, bütün sayfaları gezer, kapatır; sonra hatırlatmayı dener.</summary>
internal sealed class Tour(string program, TextWriter log)
{
    private static readonly TimeSpan OpenLimit = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan ScanLimit = TimeSpan.FromSeconds(100);
    private static readonly TimeSpan PageLimit = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan ReminderLimit = TimeSpan.FromSeconds(45);

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private int _failures;

    public int Run()
    {
        Note(IsAdministrator() ? "Yönetici yetkisiyle deneniyor" : "Yönetici yetkisi olmadan deneniyor");
        Try([], Walk);
        Try(["--hatirlat"], Remind);
        return _failures;
    }

    private void Try(string[] arguments, Action<Process> steps)
    {
        using Process app = Process.Start(program, arguments);
        try
        {
            steps(app);
        }
#pragma warning disable CA1031 // Deneme aracı: her türlü hata günlüğe yazılır ve olumsuz sayılır.
        catch (Exception error)
#pragma warning restore CA1031
        {
            Check(false, $"Deneme yarıda kaldı: {error}");
        }

        if (!app.HasExited)
        {
            app.Kill();
        }
    }

    private void Walk(Process app)
    {
        var clock = Stopwatch.StartNew();
        AutomationElement window = WaitFor(() => FindWindow(app), OpenLimit) ?? throw new TimeoutException("Pencere açılmadı.");
        Check(true, $"Pencere {clock.ElapsedMilliseconds} ms sonra açıldı");

        Press(window, "Taramayı başlat");
        bool scanned = WaitFor(() => Find(window, "Yeniden tara"), ScanLimit) is not null;
        string result = Title(window);
        Check(scanned && result.Length > 0, $"Tarama bitti. {result}");

        AutomationElement menu = Find(window, "Sayfalar") ?? throw new InvalidOperationException("Menü yok.");
        foreach (AutomationElement item in menu.FindAll(TreeScope.Children, Is(AutomationElement.ControlTypeProperty, ControlType.ListItem)))
        {
            // Menüdeki ad durumu da söyleyebilir: "Koruma, 1 önemli sorun". Temizlik sayfasının başlığı ise tarama sonucudur.
            string name = item.Current.Name;
            string title = name == "Temizlik" ? result : name.Split(',')[0];
            bool isCheats = name == "Hile kalıntıları";

            // Her çağrı yaklaşık 2 saniye sürer. Bekleyen UI Automation'dır, program değil: pencere bu sırada anında cevap veriyor.
            ((SelectionItemPattern)item.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
            bool opened = isCheats
                // Bu sayfa açılınca kendiliğinden arar; başlığı aramanın sonucudur.
                ? WaitFor(() => Find(window, "Yeniden tara"), ScanLimit) is not null
                : WaitFor(() => Title(window) == title ? window : null, PageLimit) is not null;
            Check(opened, $"Sayfa: {name}" + (isCheats ? $". {Title(window)}" : ""));
        }

        using (Process second = Process.Start(program))
        {
            bool closed = second.WaitForExit(OpenLimit);
            Check(closed && !app.HasExited && app.Responding, "İkinci kez açılınca yalnızca ilk pencere kalıyor");
            if (!closed)
            {
                second.Kill();
            }
        }

        app.Refresh();
        Check(true, $"Bellek {app.WorkingSet64 >> 20} MB, harcanan işlemci süresi {app.TotalProcessorTime.TotalSeconds:0.0} saniye");

        Close(app, window);
    }

    /// <summary>Hatırlatma sessizce tarar ve köşede haber verir; "Göster" denince bulunanlar yeniden taranmadan gelir.</summary>
    private void Remind(Process app)
    {
        AutomationElement? notice = WaitFor(() => app.HasExited ? null : FindWindow(app), ReminderLimit);
        if (notice is null)
        {
            Note(app.HasExited
                ? "Hatırlatma söyleyecek bir şey bulmadı, sessizce kapandı"
                : "Hatırlatma çıkmadı, denenemedi. Bilgisayarın başında kimse yokken ya da tam ekran bir program açıkken beklemesi normaldir");
            return;
        }

        Check(Title(notice).Length > 0, $"Hatırlatma haber verdi: {Title(notice)}");
        Press(notice, "Göster");
        AutomationElement? window = WaitFor(() => FindWindow(app) is { } found && Find(found, "Yeniden tara") is not null ? found : null, OpenLimit);
        Check(window is not null, $"Bulunanlar yeniden taranmadan geldi. {(window is null ? "" : Title(window))}");
        Close(app, window);
    }

    private void Close(Process app, AutomationElement? window)
    {
        ((WindowPattern?)window?.GetCurrentPattern(WindowPattern.Pattern))?.Close();
        Check(app.WaitForExit(PageLimit) && app.ExitCode == 0, "Pencere kapanınca program da kapanıyor");
    }

    private static bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    private void Note(string text) => log.WriteLine($"– {_clock.Elapsed.TotalSeconds,5:0.0} sn  {text}");

    private void Check(bool succeeded, string text)
    {
        _failures += succeeded ? 0 : 1;
        log.WriteLine($"{(succeeded ? '✓' : '✗')} {_clock.Elapsed.TotalSeconds,5:0.0} sn  {text}");
    }

    private static AutomationElement? FindWindow(Process app) =>
        AutomationElement.RootElement.FindFirst(TreeScope.Children, new AndCondition(
            Is(AutomationElement.ProcessIdProperty, app.Id), Is(AutomationElement.NameProperty, "Tertemiz")));

    /// <remarks>Gizli sayfalar aranmaz: WPF görünmeyen öğeleri ekran okuyucuya hiç vermez.</remarks>
    private static AutomationElement? Find(AutomationElement window, string name) =>
        window.FindFirst(TreeScope.Descendants, Is(AutomationElement.NameProperty, name));

    /// <summary>Açık sayfanın en üst başlığı; yoksa boş.</summary>
    private static string Title(AutomationElement window) =>
        window.FindFirst(TreeScope.Descendants, Is(AutomationElement.HeadingLevelProperty, AutomationHeadingLevel.Level1))?.Current.Name ?? "";

    private static void Press(AutomationElement window, string name)
    {
        AutomationElement button = Find(window, name) ?? throw new InvalidOperationException($"Düğme yok: {name}");
        ((InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    }

    private static PropertyCondition Is(AutomationProperty property, object value) => new(property, value);

    private static AutomationElement? WaitFor(Func<AutomationElement?> find, TimeSpan limit)
    {
        var clock = Stopwatch.StartNew();
        AutomationElement? found;
        while ((found = find()) is null && clock.Elapsed < limit)
        {
            Thread.Sleep(50);
        }

        return found;
    }
}
