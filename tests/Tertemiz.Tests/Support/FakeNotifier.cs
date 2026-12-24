using Tertemiz.App.Services;

namespace Tertemiz.Tests.Support;

/// <summary>Ekrana hiçbir şey çıkarmadan haber verir: gösterilecek olanı yazar, hazır cevabı döner.</summary>
internal sealed class FakeNotifier : INotifier
{
    /// <summary>Gösterilen haberler, "başlık: metin" olarak.</summary>
    public List<string> Shown { get; } = [];

    /// <summary>Kullanıcının durumu; her bakışta yeniden sorulur.</summary>
    public Func<Attention> State { get; set; } = () => Attention.Available;

    /// <summary>Kullanıcının cevabı. Bitmeyen görev verilirse haber ekranda durur.</summary>
    public Task<bool?> Answer { get; set; } = Task.FromResult<bool?>(false);

    Attention INotifier.Attention => State();

    public Task<bool?> ShowAsync(string title, string text, CancellationToken cancellation)
    {
        Shown.Add($"{title}: {text}");
        return Answer.WaitAsync(cancellation);
    }
}
