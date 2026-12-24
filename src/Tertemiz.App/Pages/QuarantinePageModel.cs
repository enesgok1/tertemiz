using System.Collections.ObjectModel;
using System.Windows.Input;
using Tertemiz.App.Controls;
using Tertemiz.App.Mvvm;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Cleaning;
using Tertemiz.Core.Safety;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

public enum QuarantineStage
{
    Reading,
    Ready,
    Failed,
}

/// <summary>Silinip karantinada saklananlar ve yapılmış temizlikler.</summary>
public sealed class QuarantinePageModel : PageModel
{
    private readonly IComputer _computer;
    private readonly Prompts _prompts;
    private CleanupHistory _history = CleanupHistory.Empty;

    public QuarantinePageModel(IComputer computer, Prompts prompts)
        : base(PageKind.Quarantine, "Karantina ve geçmiş", Glyphs.History)
    {
        _computer = computer;
        _prompts = prompts;
        Read = new AsyncCommand(ReadAsync);
        DeleteAll = new AsyncCommand(DeleteAllAsync);
        ClearHistory = new AsyncCommand(ClearHistoryAsync);
        RestartElevated = new Command(() => _computer.RestartElevated(Kind));
    }

    public QuarantineStage Stage
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>Ne kadar saklandığı ayarlardan değişebilir.</summary>
    public string? Description
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>En son alınan üstte.</summary>
    public ObservableCollection<QuarantineRow> Rows { get; } = [];

    /// <summary>"3 öğe saklanıyor · 285 MB" gibi; karantina boşsa null.</summary>
    public string? Summary
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>Yönetici izni olmadığı için geri yüklenemeyenler; yoksa null.</summary>
    public string? AdminNotice
    {
        get;
        private set => Set(ref field, value);
    }

    public bool CanDeleteAll
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>"Bugüne kadar 4 temizlikte 31 GB yer boşaldı." gibi; hiç temizlik yapılmadıysa null.</summary>
    public string? HistorySummary
    {
        get;
        private set => Set(ref field, value);
    }

    /// <summary>En yenisi üstte.</summary>
    public IReadOnlyList<PastCleanupRow> History
    {
        get;
        private set => Set(ref field, value);
    } = [];

    public ICommand Read { get; }

    public ICommand DeleteAll { get; }

    public ICommand ClearHistory { get; }

    public ICommand RestartElevated { get; }

    /// <summary>Temizlik yapılıp dönülmüş olabilir; her gelişte okunur.</summary>
    public override Task ShowAsync() => ReadAsync();

    private async Task ReadAsync()
    {
        try
        {
            ShowQuarantine(await _computer.ReadQuarantineAsync());
            ShowHistory(await _computer.ReadHistoryAsync());
            Stage = QuarantineStage.Ready;
        }
        catch
        {
            Stage = QuarantineStage.Failed;
            throw;
        }
    }

    /// <summary>Kalan satırlar yeniden kurulmaz: klavye odağı, kaydırma yeri ve satırdaki uyarı yerinde kalır.</summary>
    private void ShowQuarantine(IReadOnlyList<QuarantineEntry> entries)
    {
        // Üzerinde iş süren satıra dokunulmaz, iş bitince zaten yeniden okunur.
        HashSet<string> folders = [.. entries.Select(entry => entry.Folder)];
        foreach (QuarantineRow gone in Rows.Where(row => row.BusyText is null && !folders.Contains(row.Folder)).ToArray())
        {
            Rows.Remove(gone);
        }

        Dictionary<string, QuarantineRow> rows = Rows.ToDictionary(row => row.Folder);
        for (int index = 0; index < entries.Count; index++)
        {
            if (!rows.TryGetValue(entries[index].Folder, out QuarantineRow? row))
            {
                Rows.Insert(Math.Min(index, Rows.Count), new QuarantineRow(entries[index], _computer, _prompts, ReadAsync));
            }
            else if (row.BusyText is null)
            {
                row.Show(entries[index]);
            }
        }

        int days = _computer.Settings.QuarantineDays;
        string duration = days == 0 ? "sen kalıcı silene kadar" : $"{Format.Number(days)} gün";
        Description = $"Hile ve program kalıntıları silinince {duration} burada saklanır, yanlışlıkla sildiğini geri yükleyebilirsin. "
            + "Geçici dosyalar ve önbellekler saklanmaz.";

        long size = Rows.Sum(row => row.Size);
        int locked = Rows.Count(row => row.IsLocked);
        Summary = Rows.Count == 0 ? null
            : size == 0 ? $"{Format.Number(Rows.Count)} öğe saklanıyor"
            : $"{Format.Number(Rows.Count)} öğe saklanıyor · {Format.Size(size)}";
        AdminNotice = locked == 0
            ? null
            : $"{Format.Number(locked)} öğe yönetici olarak alınmış. Geri yüklemek ya da silmek için Tertemiz'i yönetici olarak aç.";
        CanDeleteAll = Rows.Count > locked;
    }

    private void ShowHistory(CleanupHistory history)
    {
        // Değişen bir şey yoksa açık dökümler kapanmasın.
        if (history.TotalCleanups == _history.TotalCleanups && history.Recent.Count == _history.Recent.Count)
        {
            return;
        }

        _history = history;
        History = [.. history.Recent.Select(cleanup => new PastCleanupRow(cleanup))];
        HistorySummary = history.TotalCleanups == 0 ? null
            : history.TotalFreedBytes == 0 ? $"Bugüne kadar {Format.Number(history.TotalCleanups)} temizlik yapıldı."
            : $"Bugüne kadar {Format.Number(history.TotalCleanups)} temizlikte {Format.Size(history.TotalFreedBytes)} yer boşaldı.";
    }

    private async Task DeleteAllAsync()
    {
        QuarantineRow[] rows = [.. Rows.Where(row => !row.IsLocked && row.BusyText is null)];
        if (rows.Length == 0)
        {
            return;
        }

        long size = rows.Sum(row => row.Size);
        int locked = Rows.Count(row => row.IsLocked);
        string detail = "Bu işlem geri alınamaz."
            + (size == 0 ? "" : $" {Format.Size(size)} yer boşalacak.")
            + (locked == 0 ? "" : $" Yönetici olarak alınan {Format.Number(locked)} öğe kalacak.");
        if (!await _prompts.AskAsync(new Question($"{Format.Number(rows.Length)} öğe kalıcı silinsin mi?", detail, "Kalıcı sil")))
        {
            return;
        }

        int deleted = 0;
        int failed = 0;
        long freed = 0;
        foreach (QuarantineRow row in rows)
        {
            // Soru açıkken ya da sıra ona gelene kadar geri yüklenmiş olabilir.
            if (row.BusyText is not null || !Rows.Contains(row))
            {
                continue;
            }

            DeletionSummary result = await row.DeleteAsync();
            freed += result.FreedBytes;
            if (result.Problem is null)
            {
                deleted++;
                Rows.Remove(row);
            }
            else
            {
                failed++;
            }
        }

        string?[] parts =
        [
            failed == 0 ? null : $"{Format.Number(failed)} öğe silinemedi, nedeni satırında yazıyor.",
            deleted == 0 ? null : $"{Format.Number(deleted)} öğe kalıcı silindi.",
            freed == 0 ? null : $"{Format.Size(freed)} yer boşaldı.",
        ];
        _prompts.Notify(string.Join(' ', parts.OfType<string>()));
        await ReadAsync();
    }

    private async Task ClearHistoryAsync()
    {
        var question = new Question(
            "Geçmiş silinsin mi?",
            "Yapılan temizliklerin dökümü silinir. Karantinadakiler ve toplamda boşalan yer bilgisi kalır.",
            "Geçmişi sil");
        if (!await _prompts.AskAsync(question))
        {
            return;
        }

        _prompts.Notify(await _computer.ClearHistoryAsync() ? "Geçmiş silindi." : "Geçmiş silinemedi. Tekrar dene.");
        await ReadAsync();
    }
}
