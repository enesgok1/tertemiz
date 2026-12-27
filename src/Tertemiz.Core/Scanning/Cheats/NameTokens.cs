using Tertemiz.Core.Text;

namespace Tertemiz.Core.Scanning.Cheats;

/// <summary>Dosya ve klasör adlarını karşılaştırılacak parçalara ayırır.</summary>
internal static class NameTokens
{
    /// <summary>Bitişik yazılan adları ayırmak için, uzundan kısaya: "csgoaimbot" → csgo + aimbot.</summary>
    private static readonly string[] GluedGames =
        ["counterstrike", "overwatch", "valorant", "fortnite", "minecraft", "warzone", "wolfteam", "roblox", "tarkov", "fivem", "robrun", "csgo", "pubg", "valo", "zula"];

    /// <summary>
    /// Adın sözcükleri ve yan yana iki, üç sözcüğün birleşimi. Böylece "wall hack", "WallHack", "no-recoil" ve "CS2"
    /// tek sözcük gibi aranabilir.
    /// </summary>
    public static HashSet<string> Of(string name)
    {
        List<string> words = TextFold.Words(name);
        for (int i = 0; i + 1 < words.Count; i++)
        {
            // "aimbotv2" → aimbotv + 2: sondaki v sürüm işaretidir.
            if (words[i].Length > 3 && words[i][^1] == 'v' && char.IsAsciiDigit(words[i + 1][0]))
            {
                words[i] = words[i][..^1];
            }
        }

        words = [.. words.SelectMany(SplitGame)];
        var tokens = new HashSet<string>(words, StringComparer.Ordinal);
        for (int i = 0; i + 1 < words.Count; i++)
        {
            string pair = words[i] + words[i + 1];
            tokens.Add(pair);
            if (i + 2 < words.Count)
            {
                tokens.Add(pair + words[i + 2]);
            }
        }

        return tokens;
    }

    private static IEnumerable<string> SplitGame(string word) =>
        Array.Find(GluedGames, game => word.Length > game.Length + 2 && word.StartsWith(game, StringComparison.Ordinal)) is { } found
            ? [found, word[found.Length..]]
            : [word];
}
