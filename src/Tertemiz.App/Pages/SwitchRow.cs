using Tertemiz.App.Mvvm;
using Tertemiz.App.Shell;

namespace Tertemiz.App.Pages;

/// <summary>Yanında aç/kapat düğmesi olan satır. Düğme çevrilince bilgisayarda da değiştirilir.</summary>
public abstract class SwitchRow(bool isOn, Prompts prompts) : Observable
{
    private bool _isOn = isOn;
    private bool _isChanging;

    /// <summary>
    /// Aç/kapat düğmesi buna bağlıdır; değişiklik yapılamazsa eski haline döner. Düğmeye komut bağlanmaz: ekran okuyucu bu tür
    /// düğmeyi komutunu çalıştırmadan çevirir.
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

    /// <summary>Bilgisayardaki güncel durumu gösterir, hiçbir şeyi değiştirmez.</summary>
    public void Show(bool isOn)
    {
        if (!_isChanging)
        {
            Set(ref _isOn, isOn, nameof(IsOn));
        }
    }

    /// <summary>Değişikliği yapar; olmazsa yanlış döner.</summary>
    protected abstract Task<bool> ApplyAsync(bool isOn);

    /// <summary>Değişiklik yapılamadığında kullanıcıya söylenen.</summary>
    protected abstract string FailureText(bool isOn);

    /// <summary>Değişiklik denendi, sonuç <see cref="IsOn"/>'da.</summary>
    protected virtual void OnChanged()
    {
    }

    /// <summary>Beklenmeyen hata yutulmaz, uygulamanın genel yakalayıcısına gider.</summary>
    private async void Change(bool wanted)
    {
        bool done = false;
        _isChanging = true;
        try
        {
            done = await ApplyAsync(wanted);
        }
        finally
        {
            _isChanging = false;
            Set(ref _isOn, done ? wanted : !wanted, nameof(IsOn));
            OnChanged();
        }

        if (!done)
        {
            prompts.Notify(FailureText(wanted));
        }
    }
}
