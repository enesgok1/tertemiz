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

    /// <summary>Sayfa açılmadan da bilinmesi gereken durum, ör. "1 önemli sorun"; menüde simgenin üstünde nokta çıkarır. Yoksa null.</summary>
    public string? Alert
    {
        get;
        protected set
        {
            if (Set(ref field, value))
            {
                Raise(nameof(Announcement));
            }
        }
    }

    /// <summary>Ekran okuyucunun ve dar menüdeki ipucunun kullandığı ad.</summary>
    public string Announcement => Alert is null ? Title : $"{Title}, {Alert}";

    /// <summary>Sayfa her öne geldiğinde çalışır: menüden seçilince ve kullanıcı başka bir pencereden dönünce.</summary>
    public virtual Task ShowAsync() => Task.CompletedTask;
}
