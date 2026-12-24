using Tertemiz.Core.Inventory;
using Tertemiz.Core.Text;

namespace Tertemiz.Core.Programs;

/// <summary>Aynı programın farklı yazılmış adlarını tanır.</summary>
internal static class AppNames
{
    /// <summary>
    /// Kısa adın bütün sözcükleri uzun adda da geçiyor mu? "OneDrive" ile "Microsoft OneDrive" aynı programdır. Ayırt edici
    /// sözcüğü olmayan ad ("AMD Software") yalnızca uzun ad onunla başlıyorsa sayılır ("AMD Software: Adrenalin Edition").
    /// </summary>
    public static bool Covers(string full, string part)
    {
        List<string> words = TextFold.Words(part);
        List<string> all = TextFold.Words(full);
        return words.Exists(IsDistinct)
            ? words.TrueForAll(all.Contains)
            : words.Count > 1 && all.Take(words.Count).SequenceEqual(words);
    }

    public static bool Overlap(string one, string other) => Covers(one, other) || Covers(other, one);

    /// <summary>"Uninstall Discord", "unins000", "Discord'u kaldır": programın kendisi değil, kaldırıcısı.</summary>
    public static bool IsRemover(string? name) => name is not null
        && TextFold.Words(name).Exists(word => word is "uninstall" or "uninstaller" or "unins" or "uninst" or "remove" or "kaldir");

    private static bool IsDistinct(string word)
    {
        const int MeaningfulLength = 4;
        return word.Length >= MeaningfulLength && !NameMatcher.IsGeneric(word) && !word.All(char.IsAsciiDigit);
    }
}
