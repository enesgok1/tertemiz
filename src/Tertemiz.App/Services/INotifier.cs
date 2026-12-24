namespace Tertemiz.App.Services;

/// <summary>Kullanıcının bildirime uygun olup olmadığı.</summary>
internal enum Attention
{
    /// <summary>Tam ekran oyun, film ya da sunum açık.</summary>
    Busy,

    /// <summary>Bilgisayar başında değil.</summary>
    Away,

    Available,
}

/// <summary>Pencere açık değilken kullanıcıya haber verir.</summary>
internal interface INotifier
{
    Attention Attention { get; }

    /// <summary>Bildirimi gösterir ve cevabı bekler. Kullanıcı tıkladıysa doğru, kapattıysa ya da bakmadıysa yanlış döner.</summary>
    Task<bool> ShowAsync(string title, string text, CancellationToken cancellation);
}
