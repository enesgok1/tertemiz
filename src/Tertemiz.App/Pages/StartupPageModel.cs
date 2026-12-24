using System.Windows.Input;
using Tertemiz.App.Controls;
using Tertemiz.App.Mvvm;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Platform;
using Tertemiz.Core.Startup;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

public enum StartupStage
{
    Reading,
    Ready,
    Failed,
}

/// <summary>Windows açılınca kendiliğinden başlayan programlar ve şu an bilgisayarı en çok yoranlar.</summary>
public sealed class StartupPageModel : PageModel
{
    private const string TaskManager = "taskmgr.exe";
    private const int ProgramCount = 8;

    /// <summary>İşlemcinin bu kadarını tek başına kullanan program, belleği az olsa da listeye girer.</summary>
    private const double HeavyCpu = 0.1;

    private readonly IComputer _computer;
    private readonly Prompts _prompts;
    private bool _wasRead;

    public StartupPageModel(IComputer computer, Prompts prompts)
        : base(PageKind.Startup, "Açılışta başlayanlar", Glyphs.Power)
    {
        _computer = computer;
        _prompts = prompts;
        Read = new AsyncCommand(ReadAsync);
        RestartElevated = new Command(() => _computer.RestartElevated(Kind));
        OpenTaskManager = new Command(() =>
        {
            if (!_computer.Open(TaskManager))
            {
                _prompts.Notify("Görev Yöneticisi açılamadı.");
            }
        });
    }

    public StartupStage Stage
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>"23 program açılışta başlıyor, 5 tanesini kapatabilirsin." gibi; hiç girdi yoksa null.</summary>
    public string? Summary
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>Başlıklar yalnızca liste okununca kurulur: bir program kapatılınca satırı elin altından kaçmaz.</summary>
    public IReadOnlyList<StartupSection> Sections
    {
        get;
        private set => Set(ref field, value);
    } = [];

    public IReadOnlyList<ProgramLoad> Programs
    {
        get;
        private set => Set(ref field, value);
    } = [];

    /// <summary>Yönetici izni olmadığı için değiştirilemeyenler; yoksa null.</summary>
    public string? AdminNotice
    {
        get;
        private set => Set(ref field, value);
    }

    public ICommand Read { get; }

    public ICommand RestartElevated { get; }

    public ICommand OpenTaskManager { get; }

    /// <summary>Okuma bir iki saniye sürdüğü için yalnızca ilk açılışta yapılır; sonrası "Yenile" düğmesinde.</summary>
    public override async Task ShowAsync()
    {
        if (!_wasRead)
        {
            _wasRead = true;
            await ReadAsync();
        }
    }

    private async Task ReadAsync()
    {
        Stage = StartupStage.Reading;
        try
        {
            Task<IReadOnlyList<StartupInfo>> startup = _computer.ReadStartupAsync();
            IReadOnlyList<ProgramUsage> programs = await _computer.MeasureProgramsAsync();
            ShowStartup(await startup, programs);
            ShowPrograms(programs);
            Stage = StartupStage.Ready;
        }
        catch
        {
            Stage = StartupStage.Failed;
            throw;
        }
    }

    private void ShowStartup(IReadOnlyList<StartupInfo> startup, IReadOnlyList<ProgramUsage> programs)
    {
        StartupRow[] rows =
        [
            .. startup
                .Select(info => (Info: info, Memory: _computer.MemoryOf(info.Entry, programs)))
                .OrderByDescending(item => item.Memory)
                .ThenBy(item => item.Info.Name, StringComparer.Create(Format.Turkish, ignoreCase: true))
                .Select(item => new StartupRow(item.Info, item.Memory, _computer, _prompts, UpdateSummary)),
        ];
        Sections = [.. new[]
        {
            Section("Kapatabileceklerin", "Açılışta beklemeleri gerekmez. İstediğinde elle açarsın.", Glyphs.Power, true,
                row => row.IsOn && row.Advice == StartupAdvice.CanDisable),
            Section("Sana kalmış", "Kullanıyorsan açık kalsın, kullanmıyorsan kapat.", Glyphs.Info, true,
                row => row.IsOn && row.Advice == StartupAdvice.YourCall),
            Section("Açık kalması gerekenler", "Bilgisayarın korunması ve düzgün çalışması için gerekli olanlar.", Glyphs.Shield, false,
                row => row.IsOn && row.Advice == StartupAdvice.Keep),
            Section("Kapalı olanlar", "Windows açılınca başlamıyorlar.", Glyphs.Sleep, false, row => !row.IsOn),
        }.Where(section => section.Rows.Count > 0)];

        int locked = rows.Count(row => !row.CanChange);
        AdminNotice = locked == 0
            ? null
            : $"{Format.Number(locked)} program bütün kullanıcılar için kurulmuş. Değiştirmek için Tertemiz'i yönetici olarak aç.";
        UpdateSummary();

        StartupSection Section(string title, string description, string icon, bool isExpanded, Func<StartupRow, bool> belongs) =>
            new(title, description, icon, isExpanded, [.. rows.Where(belongs)]);
    }

    private void ShowPrograms(IReadOnlyList<ProgramUsage> programs)
    {
        long most = programs.Select(program => program.Memory).DefaultIfEmpty().Max();
        Programs =
        [
            .. programs
                .Where((program, index) => index < ProgramCount || program.Cpu >= HeavyCpu)
                .Select(program => new ProgramLoad(program, most)),
        ];
    }

    private void UpdateSummary()
    {
        StartupRow[] on = [.. Sections.SelectMany(section => section.Rows).Where(row => row.IsOn)];
        int unneeded = on.Count(row => row.Advice == StartupAdvice.CanDisable);
        Summary = Sections.Count == 0 ? null
            : on.Length == 0 ? "Şu an hiçbiri açılışta başlamıyor."
            : unneeded == 0 ? $"{Format.Number(on.Length)} program açılışta başlıyor."
            : $"{Format.Number(on.Length)} program açılışta başlıyor, {Format.Number(unneeded)} tanesini kapatabilirsin.";
    }
}
