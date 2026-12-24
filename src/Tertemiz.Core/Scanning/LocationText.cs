using Tertemiz.Core.Safety;
using Tertemiz.Core.Text;

namespace Tertemiz.Core.Scanning;

/// <summary>Bir bulgunun konumunu tek satırda anlatır.</summary>
internal static class LocationText
{
    /// <summary>Tek klasörse kendisi, çoksa ortak üst klasör ve klasör sayısı.</summary>
    public static string Describe(IReadOnlyList<string> folders)
    {
        if (folders.Count == 1)
        {
            return folders[0];
        }

        string common = folders[0];
        foreach (string folder in folders.Skip(1))
        {
            while (!PathGuard.IsSameOrInside(folder, common))
            {
                common = Path.GetDirectoryName(common) ?? "";
                if (common.Length == 0)
                {
                    return Others(folders);
                }
            }
        }

        // "C:\ (3 klasör)" bir şey anlatmaz; ilk klasörü göstermek daha açık.
        return Path.GetDirectoryName(common) is null
            ? Others(folders)
            : $"{common} ({Format.Number(folders.Count)} klasör)";
    }

    private static string Others(IReadOnlyList<string> folders) =>
        $"{folders[0]} ve {Format.Number(folders.Count - 1)} klasör daha";
}
