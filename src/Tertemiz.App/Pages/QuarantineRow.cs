using System.Windows.Input;
using Tertemiz.App.Mvvm;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Cleaning;
using Tertemiz.Core.Model;
using Tertemiz.Core.Safety;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

/// <summary>Karantinada duran bir bulgu.</summary>
public sealed class QuarantineRow : Observable
{
    /// <summary>Bir bulgunun onlarca parçası olabilir; hepsinin nedeni yazılırsa satır ekranı doldurur.</summary>
    private const int ProblemLimit = 3;

    private readonly IComputer _computer;
    private readonly Prompts _prompts;
    private readonly Func<Task> _reload;
    private QuarantineEntry _entry;

    /// <param name="reload">Bir iş bitince karantinayı yeniden okur.</param>
    public QuarantineRow(QuarantineEntry entry, IComputer computer, Prompts prompts, Func<Task> reload)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(computer);
        _entry = entry;
        _computer = computer;
        _prompts = prompts;
        _reload = reload;
        Restore = new AsyncCommand(RestoreAsync);
        Delete = new AsyncCommand(AskAndDeleteAsync);
        CopyPlace = new Command(() => PathCommands.Copy(_entry.Record.Items[0].Origin, computer, prompts).Execute(null));
        Show(entry);
    }

    public string Folder => _entry.Folder;

    public string Title => _entry.Record.Title;

    public long Size => _entry.Size;

    /// <summary>Yönetici yetkisiyle alınmış, Tertemiz ise şu an yönetici değil.</summary>
    public bool IsLocked => _entry.RequiresAdmin;

    /// <summary>"Hile kalıntıları · 95 MB · 3 gün önce alındı · 27 gün daha saklanır" gibi.</summary>
    public string Details
    {
        get;
        private set => Set(ref field, value);
    } = "";

    /// <summary>Alındığı yer.</summary>
    public string Place
    {
        get;
        private set => Set(ref field, value);
    } = "";

    /// <summary>Son denemede geri yüklenemeyen ya da silinemeyen parçalar ve nedenleri.</summary>
    public string? Problem
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>Doluysa o anda bu satır için bir iş sürüyor.</summary>
    public string? BusyText
    {
        get;
        private set => Set(ref field, value);
    }

    public ICommand Restore { get; }

    public ICommand Delete { get; }

    public ICommand CopyPlace { get; }

    /// <summary>Ekran okuyucu her satırda yalnızca "Geri yükle" duymasın diye düğmenin tam adı.</summary>
    public string RestoreAnnouncement => $"Geri yükle: {Title}";

    /// <summary>Karantina yeniden okununca satır yerinde kalır, yazıları tazelenir.</summary>
    public void Show(QuarantineEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        _entry = entry;
        IReadOnlyList<QuarantineItem> items = entry.Record.Items;
        Place = items.Count == 1 ? items[0].Origin : $"{items[0].Origin} ve {Format.Number(items.Count - 1)} yer daha";

        DateTime taken = entry.Record.TakenUtc.ToLocalTime();
        string?[] details =
        [
            CategoryInfo.For(entry.Record.Category).Title,
            Size == 0 ? null : Format.Size(Size),
            $"{Format.Ago(taken, DateTime.Now)} alındı",
            DescribeRemaining(DateTime.Now - taken, _computer.Settings.QuarantineDays, IsLocked),
        ];
        Details = string.Join(" · ", details.OfType<string>());
    }

    /// <summary>Sormadan siler; onay önceden alınmış olmalı.</summary>
    public async Task<DeletionSummary> DeleteAsync()
    {
        DeletionSummary result = await RunAsync("Siliniyor…", () => _computer.DeleteAsync(_entry));
        Problem = result.Problem;
        return result;
    }

    /// <summary>Süresi dolanlar program açılırken silinir; o yüzden "silinecek" değil "daha saklanır" denir.</summary>
    private static string DescribeRemaining(TimeSpan age, int keepDays, bool isLocked)
    {
        int remaining = keepDays - Math.Max(0, (int)age.TotalDays);
        return keepDays == 0 ? "sen silene kadar saklanır"
            : remaining > 0 ? $"{Format.Number(remaining)} gün daha saklanır"
            : isLocked ? "süresi doldu, Tertemiz yönetici olarak açılınca silinir"
            : "süresi doldu, Tertemiz bir daha açılınca silinir";
    }

    private async Task RestoreAsync()
    {
        if (BusyText is not null)
        {
            return;
        }

        int parts = _entry.Record.Items.Count;
        RestoreResult result = await RunAsync("Geri yükleniyor…", () => _computer.RestoreAsync(_entry));
        Problem = result.IsComplete ? null : string.Join('\n', Shorten(result.Problems));
        _prompts.Notify(string.Join(' ', (string[])
        [
            result.IsComplete ? $"Geri yüklendi: {Title}."
                : result.Problems.Count < parts ? $"Bir kısmı geri yüklenemedi: {Title}. Nedeni satırında yazıyor."
                : $"Geri yüklenemedi: {Title}. Nedeni satırında yazıyor.",
            .. result.Notes,
        ]));
        await _reload();
    }

    private async Task AskAndDeleteAsync()
    {
        if (BusyText is not null)
        {
            return;
        }

        string freed = Size == 0 ? "" : $" {Format.Size(Size)} yer boşalacak.";
        var question = new Question("Kalıcı silinsin mi?", $"{Title} karantinadan silinecek ve geri getirilemeyecek.{freed}", "Kalıcı sil");
        if (!await _prompts.AskAsync(question))
        {
            return;
        }

        DeletionSummary result = await DeleteAsync();
        _prompts.Notify(result.Problem is { } problem ? $"Silinemedi: {Title}. {problem}"
            : result.FreedBytes == 0 ? $"Kalıcı silindi: {Title}."
            : $"Kalıcı silindi: {Title}. {Format.Size(result.FreedBytes)} yer boşaldı.");
        await _reload();
    }

    private async Task<T> RunAsync<T>(string busyText, Func<Task<T>> work)
    {
        Problem = null;
        BusyText = busyText;
        try
        {
            return await work();
        }
        finally
        {
            BusyText = null;
        }
    }

    private static IEnumerable<string> Shorten(IReadOnlyList<string> problems) => problems.Count <= ProblemLimit
        ? problems
        : [.. problems.Take(ProblemLimit), $"{Format.Number(problems.Count - ProblemLimit)} yer için de geri yükleme yapılamadı."];
}
