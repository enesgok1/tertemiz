using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace Tertemiz.Tests.Support;

/// <summary>Ekran testleri sırayla ve aynı arayüz iş parçacığında çalışır.</summary>
[CollectionDefinition(Name)]
public sealed class UiTests : ICollectionFixture<Ui>
{
    public const string Name = "Arayüz";
}

/// <summary>
/// Ekran testlerinin paylaştığı arayüz iş parçacığı ve uygulama nesnesi (WPF bir süreçte yalnızca bir tane kabul eder).
/// Bağlama ve kaynak hatalarını da toplar: WPF bunları ekranda sessizce yutar.
/// </summary>
public sealed class Ui : IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly ErrorCollector _errors = new();

    public Ui()
    {
        using var ready = new ManualResetEventSlim();
        Dispatcher? dispatcher = null;
        var thread = new Thread(() =>
        {
            dispatcher = Dispatcher.CurrentDispatcher;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
            _ = new Tertemiz.App.App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            ListenForErrors();
            ready.Set();
            Dispatcher.Run();
        })
        { IsBackground = true, Name = "Arayüz testleri" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait();
        _dispatcher = dispatcher!;
    }

    /// <summary>Testi arayüz iş parçacığında çalıştırır. Ekranda bağlama hatası olduysa test kırılır.</summary>
    public async Task Run(Func<Task> test)
    {
        await _dispatcher.InvokeAsync(test).Task.Unwrap();
        if (_errors.Take() is { Count: > 0 } errors)
        {
            Assert.Fail(string.Join(Environment.NewLine, errors));
        }
    }

    /// <summary>Düğmeye basar, başlattığı iş bitene ya da kullanıcıdan cevap bekleyene kadar bekler.</summary>
    public static async Task RunAsync(ICommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        command.Execute(null);
        await SettleAsync();
    }

    /// <summary>Arayüzde bekleyen bağlama, yerleşim, çizim ve devam işleri bitene kadar bekler.</summary>
    public static async Task SettleAsync() =>
        await Dispatcher.CurrentDispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);

    public void Dispose() => _dispatcher.InvokeShutdown();

    private void ListenForErrors()
    {
        PresentationTraceSources.Refresh();
        foreach (TraceSource source in new[]
        {
            PresentationTraceSources.DataBindingSource,
            PresentationTraceSources.ResourceDictionarySource,
            PresentationTraceSources.MarkupSource,
        })
        {
            source.Switch.Level = SourceLevels.Warning;
            source.Listeners.Add(_errors);
        }
    }

    private sealed class ErrorCollector : TraceListener
    {
        private readonly List<string> _messages = [];

        public IReadOnlyList<string> Take()
        {
            string[] messages = [.. _messages];
            _messages.Clear();
            return messages;
        }

        public override void Write(string? message)
        {
        }

        public override void WriteLine(string? message) => _messages.Add(message ?? "");

        public override void TraceEvent(
            TraceEventCache? eventCache, string source, TraceEventType eventType, int id, string? format, params object?[]? args) =>
            _messages.Add(args is null || format is null ? format ?? "" : string.Format(null, format, args));

        public override void TraceEvent(TraceEventCache? eventCache, string source, TraceEventType eventType, int id, string? message) =>
            _messages.Add(message ?? "");
    }
}
