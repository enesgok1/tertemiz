using Tertemiz.App.Mvvm;
using Tertemiz.App.Services;

namespace Tertemiz.App.Shell;

/// <summary>Soldaki menüde yeri olan bir sayfa. Başka sayfaya geçilince olduğu gibi kalır.</summary>
public abstract class PageModel(PageKind kind, string title, string icon) : Observable
{
    public PageKind Kind { get; } = kind;

    public string Title { get; } = title;

    public string Icon { get; } = icon;

    public bool IsCurrent
    {
        get;
        internal set => Set(ref field, value);
    }

    /// <summary>Sayfa her öne geldiğinde çalışır: menüden seçilince ve kullanıcı başka bir pencereden dönünce.</summary>
    public virtual Task ShowAsync() => Task.CompletedTask;

    /// <summary>Ekran okuyucu menüdeki satırı bu adla okur.</summary>
    public override string ToString() => Title;
}
