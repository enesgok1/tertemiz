using System.Windows.Input;
using Tertemiz.App.Mvvm;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Startup;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

/// <summary>Açılışta başlayan bir program ve yanındaki aç/kapat düğmesi.</summary>
public sealed class StartupRow : Observable
{
    /// <summary>Bundan az bellek kullanan program bilgisayarı yormaz; yazılırsa boşuna telaşlandırır.</summary>
    private const long NotableMemory = 20L << 20;

    private readonly StartupInfo _info;
    private readonly IComputer _computer;
    private readonly Prompts _prompts;
    private readonly Action _onChanged;
    private bool _isOn;
    private bool _isChanging;

    public StartupRow(StartupInfo info, long memory, IComputer computer, Prompts prompts, Action onChanged)
    {
        ArgumentNullException.ThrowIfNull(info);
        ArgumentNullException.ThrowIfNull(computer);
        _info = info;
        _computer = computer;
        _prompts = prompts;
        _onChanged = onChanged;
        _isOn = info.Entry.Enabled;
        CanChange = computer.IsElevated || !info.Entry.RequiresAdmin;
        MemoryText = memory < NotableMemory ? null : $"Şu an {Format.Size(memory)} bellek kullanıyor.";
        if (info.Entry.ExecutablePath is { } program)
        {
            ShowInFolder = PathCommands.Show(program, computer, prompts);
            CopyLocation = PathCommands.Copy(program, computer, prompts);
        }
    }

    public StartupAdvice Advice => _info.Advice;

    public string Name => _info.Name;

    public string? Publisher => _info.Publisher;

    /// <summary>Ne işe yaradığı ve kapatılırsa ne olacağı.</summary>
    public string Explanation => _info.Explanation;

    public string? MemoryText { get; }

    /// <summary>Bütün kullanıcılar için kurulmuş olanlar yalnızca yöneticiyle değiştirilebilir.</summary>
    public bool CanChange { get; }

    /// <summary>
    /// Aç/kapat düğmesi buna bağlıdır; değişince bilgisayarda da değiştirilir, olmazsa eski haline döner. Düğmeye komut
    /// bağlanmaz: ekran okuyucu bu tür düğmeyi komutunu çalıştırmadan çevirir.
    /// </summary>
    public bool IsOn
    {
        get => _isOn;
        set
        {
            // Önceki değişiklik bitmeden yenisi alınmaz.
            if (!_isChanging && Set(ref _isOn, value))
            {
                Change(value);
            }
        }
    }

    /// <summary>Programın yeri bilinmiyorsa null; o zaman satırın menüsü de yoktur.</summary>
    public ICommand? ShowInFolder { get; }

    public ICommand? CopyLocation { get; }

    /// <summary>Beklenmeyen hata yutulmaz, uygulamanın genel yakalayıcısına gider.</summary>
    private async void Change(bool enabled)
    {
        bool done = false;
        _isChanging = true;
        try
        {
            done = await _computer.SetStartupAsync(_info.Entry, enabled);
        }
        finally
        {
            _isChanging = false;
            Set(ref _isOn, done ? enabled : !enabled, nameof(IsOn));
            _onChanged();
        }

        if (!done)
        {
            _prompts.Notify($"Değiştirilemedi: {Name}. Yenileyip tekrar dene.");
        }
    }
}
