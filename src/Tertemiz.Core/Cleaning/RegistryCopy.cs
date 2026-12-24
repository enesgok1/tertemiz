using Microsoft.Win32;

namespace Tertemiz.Core.Cleaning;

/// <summary>Kayıt defterindeki bir değerin geri yazılabilir kopyası. Türüne göre alanlardan yalnızca biri doludur.</summary>
public sealed record RegistryValueCopy(string Name, RegistryValueKind Kind)
{
    public string? Text { get; init; }

    public IReadOnlyList<string>? Lines { get; init; }

    public long? Number { get; init; }

    public byte[]? Bytes { get; init; }

    /// <summary>Değer yoksa null.</summary>
    internal static RegistryValueCopy? Read(RegistryKey key, string name)
    {
        // %ProgramFiles% gibi değişkenler açılmadan saklanır, geri yazılınca aynısı olsun.
        object? value = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (value is null)
        {
            return null;
        }

        var copy = new RegistryValueCopy(name, key.GetValueKind(name));
        return value switch
        {
            string text => copy with { Text = text },
            string[] lines => copy with { Lines = lines },
            int number => copy with { Number = number },
            long number => copy with { Number = number },
            byte[] bytes => copy with { Bytes = bytes },
            _ => null,
        };
    }

    internal void Write(RegistryKey key)
    {
        if (Text is not null)
        {
            key.SetValue(Name, Text, Kind == RegistryValueKind.ExpandString ? Kind : RegistryValueKind.String);
        }
        else if (Lines is not null)
        {
            key.SetValue(Name, Lines.ToArray(), RegistryValueKind.MultiString);
        }
        else if (Number is { } number && Kind == RegistryValueKind.QWord)
        {
            key.SetValue(Name, number, RegistryValueKind.QWord);
        }
        else if (Number is { } small)
        {
            key.SetValue(Name, unchecked((int)small), RegistryValueKind.DWord);
        }
        else if (Bytes is not null)
        {
            key.SetValue(Name, Bytes, Kind == RegistryValueKind.None ? Kind : RegistryValueKind.Binary);
        }
    }
}

/// <summary>Kayıt defterindeki bir anahtarın, altındaki her şeyle birlikte kopyası.</summary>
public sealed record RegistryKeyCopy(string Name, IReadOnlyList<RegistryValueCopy> Values, IReadOnlyList<RegistryKeyCopy> Children)
{
    /// <summary>
    /// Anahtarı okur. Bir parçası bile okunamazsa null döner: yarım kopyayla silinen kayıt geri getirilemezdi.
    /// </summary>
    internal static RegistryKeyCopy? Read(RegistryKey key, string name)
    {
        var values = new List<RegistryValueCopy>();
        foreach (string valueName in key.GetValueNames())
        {
            if (RegistryValueCopy.Read(key, valueName) is not { } value)
            {
                return null;
            }

            values.Add(value);
        }

        var children = new List<RegistryKeyCopy>();
        foreach (string childName in key.GetSubKeyNames())
        {
            using RegistryKey? child = key.OpenSubKey(childName);
            if (child is null || Read(child, childName) is not { } copy)
            {
                return null;
            }

            children.Add(copy);
        }

        return new RegistryKeyCopy(name, values, children);
    }

    internal void Write(RegistryKey key)
    {
        foreach (RegistryValueCopy value in Values)
        {
            value.Write(key);
        }

        foreach (RegistryKeyCopy child in Children)
        {
            using RegistryKey target = key.CreateSubKey(child.Name);
            child.Write(target);
        }
    }
}
