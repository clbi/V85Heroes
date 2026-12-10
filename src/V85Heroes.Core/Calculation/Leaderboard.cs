using V85Heroes.Core.Models;

namespace V85Heroes.Core.Calculation;

/// <summary>Topplista för en omgång: hur det går för varje deltagare.</summary>
public static class Leaderboard
{
    public static List<LeaderboardEntry> Build(Game game, IEnumerable<Coupon> coupons, IEnumerable<Participant> participants)
    {
        var people = participants.ToDictionary(p => p.Id);
        return coupons
            .Where(c => c.GameId == game.Id)
            .GroupBy(c => c.ParticipantId)
            .Select(g =>
            {
                var results = g.Select(c => CouponCalculator.Evaluate(c, game)).ToList();
                var best = results.MaxBy(r => r.Correct)!;
                return new LeaderboardEntry(
                    people.GetValueOrDefault(g.Key) ?? new Participant { Id = g.Key, Name = "(borttagen)", Color = "#94A3B8" },
                    g.Count(),
                    results.Sum(r => r.Rows),
                    results.Sum(r => r.Cost),
                    best.Correct,
                    best.DecidedLegs,
                    best.LegCount,
                    results.Any(r => r.StillPerfect),
                    results.Sum(r => r.Winnings),
                    game.IsComplete || results.All(r => r.IsManual),
                    LegHits(g, game));
            })
            .OrderByDescending(e => e.Correct)
            .ThenByDescending(e => e.Winnings)
            .ThenBy(e => e.Cost)
            .ThenBy(e => e.Participant.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>Per avdelning: true om någon av deltagarens rader har vinnaren, null om oavgjord.</summary>
    private static bool?[] LegHits(IEnumerable<Coupon> coupons, Game game) =>
        game.Legs.Select((leg, i) => leg.IsDecided
            ? coupons.Any(c => i < c.Legs.Count && CouponCalculator.EffectiveSelection(c.Legs[i], leg).Any(leg.Winners.Contains))
            : (bool?)null).ToArray();
}

public sealed record LeaderboardEntry(
    Participant Participant,
    int Coupons,
    long Rows,
    decimal Cost,
    int Correct,
    int DecidedLegs,
    int LegCount,
    bool StillPerfect,
    decimal Winnings,
    bool IsFinal,
    bool?[] LegHits)
{
    public decimal Net => Winnings - Cost;
}
