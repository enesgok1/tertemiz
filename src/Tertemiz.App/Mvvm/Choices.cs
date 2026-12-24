namespace Tertemiz.App.Mvvm;

/// <summary>Yan yana duran seçeneklerden biri: değeri ve ekranda yazan adı.</summary>
public sealed record Choice<T>(T Value, string Text)
{
    /// <summary>Ekran okuyucu seçeneği bu adla okur.</summary>
    public override string ToString() => Text;
}

/// <summary>Yan yana duran seçenekler (tema, boyut sınırı); her zaman biri seçilidir.</summary>
public sealed class Choices<T> : Observable
{
    private readonly Action<T>? _changed;
    private Choice<T> _selected;

    /// <param name="items">En az bir seçenek.</param>
    /// <param name="selected">Baştaki değer. Seçeneklerde yoksa ilki seçilir.</param>
    /// <param name="changed">Kullanıcı başka birini seçince çağrılır.</param>
    public Choices(IReadOnlyList<Choice<T>> items, T selected, Action<T>? changed = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        Items = items;
        _selected = items.FirstOrDefault(item => EqualityComparer<T>.Default.Equals(item.Value, selected)) ?? items[0];
        _changed = changed;
    }

    public IReadOnlyList<Choice<T>> Items { get; }

    public T Value => _selected.Value;

    public Choice<T> Selected
    {
        get => _selected;
        set
        {
            // Liste, seçimi kaldırmak isterse (Ctrl ile tıklama) null gönderir; bkz. ChoiceList.
            if (value is not null && Set(ref _selected, value))
            {
                _changed?.Invoke(value.Value);
            }
        }
    }
}
