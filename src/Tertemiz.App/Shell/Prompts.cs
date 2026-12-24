using System.Windows.Input;
using System.Windows.Threading;
using Tertemiz.App.Mvvm;

namespace Tertemiz.App.Shell;

/// <summary>Kullanıcıya sorulan evet/hayır sorusu.</summary>
/// <param name="Confirm">Onay düğmesi; yapılacak işi söyler, ör. "Kalıcı sil".</param>
/// <param name="IsDestructive">Onaylanınca bir şey siliniyor ya da değişiyor mu? Öyleyse onay düğmesi kırmızıdır.</param>
public sealed record Question(string Title, string Detail, string Confirm, bool IsDestructive = true);

/// <summary>Altta kısa süre görünen bildirim.</summary>
/// <param name="ActionText">Yanındaki düğme, ör. "Geri al". Yoksa null.</param>
public sealed record Notice(string Text, string? ActionText, ICommand? Action);

/// <summary>Sayfaların sorduğu sorular ve verdiği kısa haberler. İkisi de pencerede tek yerde gösterilir.</summary>
public sealed class Prompts : Observable
{
    private readonly DispatcherTimer _noticeTimer = new() { Interval = TimeSpan.FromSeconds(10) };
    private TaskCompletionSource<bool>? _answer;

    public Prompts()
    {
        Accept = new Command(() => Answer(true));
        Decline = new Command(() => Answer(false));
        CloseNotice = new Command(HideNotice);
        _noticeTimer.Tick += (_, _) => HideNotice();
    }

    public Question? Question
    {
        get;
        private set
        {
            if (Set(ref field, value))
            {
                Raise(nameof(IsAsking));
            }
        }
    }

    public bool IsAsking => Question is not null;

    public Notice? Notice
    {
        get;
        private set => Set(ref field, value);
    }

    public ICommand Accept { get; }

    public ICommand Decline { get; }

    public ICommand CloseNotice { get; }

    /// <summary>Soruyu gösterir, cevabı bekler. Vazgeçilirse yanlış döner.</summary>
    public Task<bool> AskAsync(Question question)
    {
        Answer(false);
        _answer = new TaskCompletionSource<bool>();
        Question = question;
        return _answer.Task;
    }

    /// <summary>Kısa bir haber gösterir; öncekinin yerini alır.</summary>
    public void Notify(string text, string? actionText = null, Action? action = null)
    {
        Notice = new Notice(text, actionText, action is null ? null : new Command(() =>
        {
            HideNotice();
            action();
        }));
        _noticeTimer.Stop();
        _noticeTimer.Start();
    }

    private void HideNotice()
    {
        _noticeTimer.Stop();
        Notice = null;
    }

    private void Answer(bool accepted)
    {
        TaskCompletionSource<bool>? answer = _answer;
        _answer = null;
        Question = null;
        answer?.SetResult(accepted);
    }
}
