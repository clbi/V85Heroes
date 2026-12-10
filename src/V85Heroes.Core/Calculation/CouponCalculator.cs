using V85Heroes.Core.Models;

namespace V85Heroes.Core.Calculation;

/// <summary>
/// Räknar antal rader, kostnad, rätt och vinst för en rad (ett matematiskt system).
/// </summary>
public static class CouponCalculator
{
    /// <summary>Antal rader = produkten av antal valda hästar per avdelning.</summary>
    public static long Rows(Coupon coupon)
    {
        if (coupon.Legs.Count == 0) return 0;
        long rows = 1;
        foreach (var leg in coupon.Legs)
        {
            if (leg.Count == 0) return 0;
            rows *= leg.Distinct().Count();
        }
        return rows;
    }

    public static decimal Cost(Coupon coupon) => Rows(coupon) * coupon.RowPrice;

    /// <summary>
    /// Ersätter strukna hästar enligt ATG:s regel: en struken häst byts mot den mest
    /// spelade hästen i loppet. Antalet "platser" (och därmed rader) är oförändrat.
    /// </summary>
    public static List<int> EffectiveSelection(IReadOnlyCollection<int> selected, Leg leg)
    {
        var picks = selected.Distinct().ToList();
        var scratched = leg.Starters.Where(s => s.Scratched).Select(s => s.Number).ToHashSet();
        if (scratched.Count == 0 || !picks.Any(scratched.Contains)) return picks;

        var replacement = leg.Starters
            .Where(s => !s.Scratched)
            .OrderByDescending(s => s.BetDistribution ?? 0)
            .ThenBy(s => s.Number)
            .Select(s => (int?)s.Number)
            .FirstOrDefault();

        return picks.Select(p => scratched.Contains(p) && replacement is not null ? replacement.Value : p).ToList();
    }

    public static CouponResult Evaluate(Coupon coupon, Game? game)
    {
        var rows = Rows(coupon);
        var cost = rows * coupon.RowPrice;
        if (game is null || game.Legs.Count == 0 || coupon.Legs.Count != game.Legs.Count || rows == 0)
            return new CouponResult(rows, cost, 0, 0, game?.Legs.Count ?? coupon.Legs.Count, true, new long[(game?.Legs.Count ?? coupon.Legs.Count) + 1], coupon.ManualWinnings ?? 0, false, coupon.ManualWinnings is not null);

        var legCount = game.Legs.Count;
        // hits[i] = antal valda platser i avdelning i vars häst vann, slots[i] = antal platser.
        var hits = new int?[legCount];
        var slots = new int[legCount];
        for (var i = 0; i < legCount; i++)
        {
            var effective = EffectiveSelection(coupon.Legs[i], game.Legs[i]);
            slots[i] = effective.Count;
            if (game.Legs[i].IsDecided)
                hits[i] = effective.Count(n => game.Legs[i].Winners.Contains(n));
        }

        var decided = hits.Count(h => h is not null);
        var correctSoFar = hits.Count(h => h > 0);
        var alive = correctSoFar == decided;

        // Fördelning av rader per antal rätt, räknat på avgjorda avdelningar.
        // Koefficienten för x^k i ∏ (hits·x + (slots − hits)).
        var dist = new long[legCount + 1];
        dist[0] = 1;
        for (var i = 0; i < legCount; i++)
        {
            if (hits[i] is not int h) continue;
            var miss = slots[i] - h;
            var next = new long[legCount + 1];
            for (var k = 0; k <= legCount; k++)
            {
                if (dist[k] == 0) continue;
                next[k] += dist[k] * miss;
                if (k + 1 <= legCount) next[k + 1] += dist[k] * h;
            }
            dist = next;
        }
        // Oavgjorda avdelningar multiplicerar bara antalet rader.
        var undecidedFactor = 1L;
        for (var i = 0; i < legCount; i++) if (hits[i] is null) undecidedFactor *= slots[i];
        for (var k = 0; k <= legCount; k++) dist[k] *= undecidedFactor;

        var complete = game.IsComplete;
        decimal winnings = 0;
        if (complete)
        {
            for (var k = game.MinPayingCorrect; k <= legCount; k++)
                if (dist[k] > 0 && game.Payouts.TryGetValue(k, out var payout))
                    winnings += dist[k] * payout;
            // ATG:s utdelning gäller ordinarie radpris. Om radpriset skiljer sig (t.ex. reducerad insats) skalas vinsten.
            var standard = GameTypes.DefaultRowPrice(game.GameType);
            if (coupon.RowPrice > 0 && coupon.RowPrice != standard)
                winnings = Math.Round(winnings * coupon.RowPrice / standard, 2);
        }

        var manual = coupon.ManualWinnings is not null;
        return new CouponResult(rows, cost, correctSoFar, decided, legCount, alive, dist,
            manual ? coupon.ManualWinnings!.Value : winnings, complete, manual);
    }
}

/// <param name="Rows">Antal rader i systemet.</param>
/// <param name="Cost">Insats i kronor.</param>
/// <param name="Correct">Antal rätt på bästa raden bland avgjorda avdelningar.</param>
/// <param name="DecidedLegs">Antal avgjorda avdelningar.</param>
/// <param name="LegCount">Antal avdelningar i omgången.</param>
/// <param name="StillPerfect">True om bästa raden har alla avgjorda avdelningar rätt.</param>
/// <param name="RowsByCorrect">Antal rader per antal rätt (index = antal rätt).</param>
/// <param name="Winnings">Vinst i kronor (0 tills omgången är avgjord, eller manuellt angiven).</param>
/// <param name="IsFinal">True när omgången är avgjord och utdelningen känd.</param>
/// <param name="IsManual">True om vinsten är inskriven för hand.</param>
public sealed record CouponResult(
    long Rows,
    decimal Cost,
    int Correct,
    int DecidedLegs,
    int LegCount,
    bool StillPerfect,
    long[] RowsByCorrect,
    decimal Winnings,
    bool IsFinal,
    bool IsManual)
{
    public decimal Net => Winnings - Cost;
}
