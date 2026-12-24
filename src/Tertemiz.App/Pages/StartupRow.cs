using System.Windows.Input;
using Tertemiz.App.Services;
using Tertemiz.App.Shell;
using Tertemiz.Core.Startup;
using Tertemiz.Core.Text;

namespace Tertemiz.App.Pages;

/// <summary>Açılışta başlayan bir program ve yanındaki aç/kapat düğmesi.</summary>
public sealed class StartupRow : SwitchRow
{
    /// <summary>Bundan az bellek kullanan program bilgisayarı yormaz; yazılırsa boşuna telaşlandırır.</summary>
    private const long NotableMemory = 20L << 20;

    private readonly StartupInfo _info;
    private readonly IComputer _computer;
    private readonly Action _onChanged;

    public StartupRow(StartupInfo info, long memory, IComputer computer, Prompts prompts, Action onChanged)
        : base(info?.Entry.Enabled ?? throw new ArgumentNullException(nameof(info)), prompts)
    {
        ArgumentNullException.ThrowIfNull(computer);
        _info = info;
        _computer = computer;
        _onChanged = onChanged;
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

    /// <summary>Programın yeri bilinmiyorsa null; o zaman satırın menüsü de yoktur.</summary>
    public ICommand? ShowInFolder { get; }

    public ICommand? CopyLocation { get; }

    protected override Task<bool> ApplyAsync(bool isOn) => _computer.SetStartupAsync(_info.Entry, isOn);

    protected override string FailureText(bool isOn) => $"Değiştirilemedi: {Name}. Yenileyip tekrar dene.";

    protected override void OnChanged() => _onChanged();
}
