using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Tertemiz.App.Mvvm;

/// <summary>Bir özelliği değişince ekranı haberdar eden sınıfların temeli.</summary>
public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Değeri yazar. Değiştiyse ekrana haber verip doğru döner.</summary>
    protected bool Set<T>(ref T storage, T value, [CallerMemberName] string property = "")
    {
        if (EqualityComparer<T>.Default.Equals(storage, value))
        {
            return false;
        }

        storage = value;
        Raise(property);
        return true;
    }

    protected void Raise([CallerMemberName] string property = "") =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
