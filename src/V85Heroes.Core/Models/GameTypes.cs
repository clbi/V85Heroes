namespace V85Heroes.Core.Models;

/// <summary>
/// Spelformer som appen följer. V85 pausades av ATG 2026-11-28 och V75 kom tillbaka
/// på lördagar, därför hanteras båda.
/// </summary>
public static class GameTypes
{
    public const string V85 = "V85";
    public const string V75 = "V75";

    public static readonly IReadOnlyList<string> Supported = new[] { V75, V85 };

    /// <summary>ATG:s radpris i kronor.</summary>
    public static decimal DefaultRowPrice(string gameType) => gameType switch
    {
        V75 => 0.60m, // höjt från 0,50 när V75 kom tillbaka i november 2026
        V85 => 0.50m,
        _ => 0.50m,
    };

    /// <summary>Lägsta antal rätt med utdelning: V85 8/7/6/5, V75 7/6/5.</summary>
    public static int MinPayingCorrect(string gameType, int legCount) => gameType switch
    {
        V85 or V75 => 5,
        _ => Math.Max(1, legCount - 2),
    };

    /// <summary>Spelformen ur ett omgångs-id, "V75_2026-12-12_33_5" → "V75".</summary>
    public static string FromGameId(string gameId)
    {
        var i = gameId.IndexOf('_');
        return i > 0 ? gameId[..i].ToUpperInvariant() : "";
    }
}
