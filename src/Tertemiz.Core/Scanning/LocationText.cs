using Tertemiz.Core.Safety;
using Tertemiz.Core.Text;

namespace Tertemiz.Core.Scanning;

/// <summary>Bir bulgunun konumunu tek satırda anlatır.</summary>
internal static class LocationText
{
    /// <summary>Tek öğeyse kendisi, çoksa ortak üst klasör ve öğe sayısı.</summary>
    /// <param name="noun">Sayılan şeyin adı: "klasör", "öğe".</param>
    public static string Describe(IReadOnlyList<string> paths, string noun = "klasör")
    {
        if (paths.Count == 1)
        {
            return paths[0];
        }

        string common = paths[0];
        foreach (string path in paths.Skip(1))
        {
            while (!PathGuard.IsSameOrInside(path, common))
            {
                common = Path.GetDirectoryName(common) ?? "";
                if (common.Length == 0)
                {
                    return Others(paths, noun);
                }
            }
        }

        // "C:\ (3 klasör)" bir şey anlatmaz; ilk klasörü göstermek daha açık.
        return Path.GetDirectoryName(common) is null
            ? Others(paths, noun)
            : $"{common} ({Format.Number(paths.Count)} {noun})";
    }

    private static string Others(IReadOnlyList<string> paths, string noun) =>
        $"{paths[0]} ve {Format.Number(paths.Count - 1)} {noun} daha";
}
