using V85Heroes.Core.Calculation;
using V85Heroes.Core.Models;

namespace V85Heroes.Core.Tests;

public class CouponCalculatorTests
{
    // V85 Jägersro 2026-11-21: vinnare 7-5-12-3-5-8-2-5, utdelning 142 962 / 1 063 / 32 / 7 kr.
    private static Coupon CouponFor(Game game, params int[][] legs) => new()
    {
        GameId = game.Id,
        RowPrice = GameTypes.DefaultRowPrice(game.GameType),
        Legs = legs.Select(l => l.ToList()).ToList(),
    };

    [Fact]
    public void Rows_and_cost()
    {
        var game = TestData.V85Jagersro();
        var c = CouponFor(game, [7, 2], [5], [12, 1, 2], [3], [5], [8], [2], [5]);
        Assert.Equal(6, CouponCalculator.Rows(c));
        Assert.Equal(3.00m, CouponCalculator.Cost(c));
    }

    [Fact]
    public void Empty_leg_means_no_rows()
    {
        var game = TestData.V85Jagersro();
        var c = CouponFor(game, [7], [], [12], [3], [5], [8], [2], [5]);
        Assert.Equal(0, CouponCalculator.Rows(c));
    }

    [Fact]
    public void Eight_correct_single_row()
    {
        var game = TestData.V85Jagersro();
        var c = CouponFor(game, [7], [5], [12], [3], [5], [8], [2], [5]);
        var r = CouponCalculator.Evaluate(c, game);
        Assert.Equal(8, r.Correct);
        Assert.True(r.IsFinal);
        Assert.Equal(142_962m, r.Winnings);
        Assert.Equal(142_961.50m, r.Net);
    }

    [Fact]
    public void System_counts_rows_per_correct_and_sums_payouts()
    {
        var game = TestData.V85Jagersro();
        // Avd 1: 7 (rätt) + 2, avd 2: 1 + 4 (båda fel), resten rätt med en häst.
        var c = CouponFor(game, [7, 2], [1, 4], [12], [3], [5], [8], [2], [5]);
        var r = CouponCalculator.Evaluate(c, game);

        Assert.Equal(4, r.Rows);
        Assert.Equal(7, r.Correct);
        Assert.Equal(2, r.RowsByCorrect[7]); // 7:an med båda fel i avd 2
        Assert.Equal(2, r.RowsByCorrect[6]); // 2:an med båda fel i avd 2
        Assert.Equal(2 * 1_063m + 2 * 32m, r.Winnings);
        Assert.False(r.StillPerfect);
    }

    [Fact]
    public void Below_paying_level_wins_nothing()
    {
        var game = TestData.V85Jagersro();
        var c = CouponFor(game, [4], [1], [1], [3], [5], [8], [2], [1]);
        var r = CouponCalculator.Evaluate(c, game);
        Assert.Equal(4, r.Correct);
        Assert.Equal(0m, r.Winnings);
    }

    [Fact]
    public void Scratched_horse_is_replaced_by_most_played()
    {
        var game = TestData.V85Jagersro();
        var leg1 = game.Legs[0];
        var mostPlayed = leg1.Starters.Where(s => !s.Scratched).MaxBy(s => s.BetDistribution)!.Number;
        var effective = CouponCalculator.EffectiveSelection(new[] { 1 }, leg1); // 1 struken
        Assert.Equal(new[] { mostPlayed }, effective);
    }

    [Fact]
    public void Manual_winnings_override()
    {
        var game = TestData.V85Jagersro();
        var c = CouponFor(game, [7], [5], [12], [3], [5], [8], [2], [1]);
        c.ManualWinnings = 500m;
        var r = CouponCalculator.Evaluate(c, game);
        Assert.Equal(500m, r.Winnings);
        Assert.True(r.IsManual);
    }

    [Fact]
    public void Live_game_counts_correct_so_far()
    {
        var game = TestData.V85Jagersro();
        // Låtsas att bara de tre första avdelningarna är avgjorda.
        for (var i = 3; i < game.Legs.Count; i++) game.Legs[i].Winners.Clear();
        game.Payouts.Clear();

        var c = CouponFor(game, [7], [5, 1], [12], [1, 2], [5], [8], [2], [5]);
        var r = CouponCalculator.Evaluate(c, game);
        Assert.Equal(3, r.DecidedLegs);
        Assert.Equal(3, r.Correct);
        Assert.True(r.StillPerfect);
        Assert.False(r.IsFinal);
        Assert.Equal(0m, r.Winnings);
        Assert.Equal(r.Rows, r.RowsByCorrect.Sum());
    }

    [Fact]
    public void V75_seven_correct()
    {
        var game = TestData.V75Results();
        var winners = game.Legs.Select(l => new[] { l.Winners[0] }).ToArray();
        var c = CouponFor(game, winners);
        var r = CouponCalculator.Evaluate(c, game);
        Assert.Equal(7, r.Correct);
        Assert.Equal(0.60m, r.Cost);
        Assert.Equal(game.Payouts[7], r.Winnings);
    }

    [Fact]
    public void Reduced_stake_scales_winnings()
    {
        var game = TestData.V85Jagersro();
        var c = CouponFor(game, [7], [5], [12], [3], [5], [8], [2], [5]);
        c.RowPrice = 0.25m; // 50 % insats
        var r = CouponCalculator.Evaluate(c, game);
        Assert.Equal(142_962m / 2, r.Winnings);
    }
}
