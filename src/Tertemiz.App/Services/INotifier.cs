namespace Tertemiz.App.Services;

/// <summary>Kullanıcının habere uygun olup olmadığı.</summary>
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

    /// <summary>
    /// Haberi gösterir ve cevabı bekler. Kullanıcı bulunanları görmek isterse doğru, kapatırsa ya da bakmazsa yanlış döner.
    /// O sırada oyuna ya da filme başlarsa haber çekilir ve null döner.
    /// </summary>
    Task<bool?> ShowAsync(string title, string text, CancellationToken cancellation);
}
