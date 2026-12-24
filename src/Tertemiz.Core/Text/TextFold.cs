using System.Globalization;
using System.Text;

namespace Tertemiz.Core.Text;

/// <summary>Karşılaştırma için metni sadeleştirir. Gösterimde her zaman özgün metin kullanılır.</summary>
public static class TextFold
{
    /// <summary>Küçük harfe çevirir, Türkçe harfleri ve işaretleri düzleştirir: "Çok Yumuşak" → "cok yumusak".</summary>
    public static string Fold(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var builder = new StringBuilder(text.Length);
        foreach (char letter in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(letter) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            builder.Append(letter == 'ı' ? 'i' : char.ToLowerInvariant(letter));
        }

        return builder.ToString();
    }

    /// <summary>Yalnızca harf ve rakamları bırakır: "Process Lasso" → "processlasso".</summary>
    public static string Compact(string text)
    {
        string folded = Fold(text);
        var builder = new StringBuilder(folded.Length);
        foreach (char letter in folded)
        {
            if (char.IsAsciiLetterOrDigit(letter))
            {
                builder.Append(letter);
            }
        }

        return builder.ToString();
    }

    /// <summary>
    /// Adı sözcüklere böler: ayraçlarda, harf-rakam ve küçük-BÜYÜK harf geçişlerinde.
    /// "AimbotLoader_v2.exe" → aimbot, loader, v, 2, exe.
    /// </summary>
    public static List<string> Words(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var words = new List<string>();
        int start = -1;
        for (int i = 0; i <= text.Length; i++)
        {
            bool inWord = i < text.Length && char.IsLetterOrDigit(text[i]);
            if (start >= 0 && (!inWord || IsBoundary(text, i)))
            {
                words.Add(Fold(text[start..i]));
                start = -1;
            }

            if (inWord && start < 0)
            {
                start = i;
            }
        }

        return words;
    }

    private static bool IsBoundary(string text, int i)
    {
        char previous = text[i - 1];
        char current = text[i];
        if (char.IsDigit(previous) != char.IsDigit(current))
        {
            return true;
        }

        // "DLLInjector" → DLL + Injector: son büyük harf yeni sözcüğün başıdır.
        return char.IsUpper(current)
            && (char.IsLower(previous) || (char.IsUpper(previous) && i + 1 < text.Length && char.IsLower(text[i + 1])));
    }
}
