using System.Diagnostics;
using System.Globalization;
using System.Windows;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Text;

namespace Tertemiz.App;

/// <summary>Programın başlangıcı: tek kopya olduğundan emin olur, parçaları birbirine bağlar.</summary>
public static class Program
{
    private const string InstanceName = "Tertemiz";
    private static readonly TimeSpan PreviousProcessTimeout = TimeSpan.FromSeconds(10);

    [STAThread]
    public static void Main(string[] arguments)
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = Format.Turkish;
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = Format.Turkish;

        KnownPaths paths = KnownPaths.ForThisComputer();
        using var log = new ErrorLog(paths.AppHome);
        Trace.Listeners.Add(log);
        AppDomain.CurrentDomain.UnhandledException += (_, failure) => Trace.TraceError($"{failure.ExceptionObject}");

        LaunchOptions options = LaunchOptions.Parse(arguments);
        WaitForPrevious(options.PreviousProcess);
        try
        {
            using SingleInstance? instance = SingleInstance.TryStart(InstanceName, notifyFirst: !options.Remind);
            if (instance is not null)
            {
                Run(paths, options, instance);
            }
        }
        catch (Exception error)
        {
            Trace.TraceError($"{error}");
            MessageBox.Show(
                $"Tertemiz açılamadı. Bilgisayarı yeniden başlatıp tekrar dene.\n\nAyrıntısı şu klasördeki hata.log dosyasında:\n{paths.AppHome}",
                "Tertemiz",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private static void Run(KnownPaths paths, LaunchOptions options, SingleInstance instance)
    {
        using BackgroundMode? background = options.Remind ? new BackgroundMode() : null;

        // Ne zaman kapanacağına Session karar verir: hatırlatmanın küçük penceresi kapanınca program kapanmaz.
        var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var computer = new Computer(paths);
        using var appearance = new Appearance(app);
        appearance.Apply(computer.Settings.Theme);

        var notifier = new CornerNotifier(
            (title, text) => new ReminderWindow(title, text, appearance, SystemParameters.WorkArea), UserAttention.Read);
        var session = new Session(computer, notifier, CreateWindow, app.Shutdown);
        app.Startup += (_, _) => session.Start(options);
        app.DispatcherUnhandledException += (_, failure) =>
        {
            // Pencere yoksa haber verilecek yer de yok: hata Main'e kadar çıkar, program kapanır.
            if (session.Shell is { } shell)
            {
                Trace.TraceError($"{failure.Exception}");
                shell.Prompts.Notify("Bir şeyler ters gitti. Tekrar dener misin?");
                failure.Handled = true;
            }
        };
        instance.Listen(() => app.Dispatcher.BeginInvoke(() => session.Open()));
        app.Run();

        MainWindow CreateWindow(ShellViewModel shell)
        {
            // Kullanıcı artık programın başında: hatırlatmanın düşük önceliği biter.
            background?.Dispose();
            shell.Settings.ThemeChanged += (_, _) => appearance.Apply(computer.Settings.Theme);
            return new MainWindow(shell, appearance);
        }
    }

    /// <summary>Yönetici olarak yeniden açılırken önceki pencerenin kapanmasını bekler.</summary>
    private static void WaitForPrevious(int? id)
    {
        if (id is null)
        {
            return;
        }

        try
        {
            using Process previous = Process.GetProcessById(id.Value);
            previous.WaitForExit(PreviousProcessTimeout);
        }
        catch (ArgumentException)
        {
            // Çoktan kapanmış.
        }
    }
}
