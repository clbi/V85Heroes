using V85Heroes.Core.Atg;
using V85Heroes.Core.Models;

namespace V85Heroes.Core.Tests;

public class AtgParserTests
{
    [Fact]
    public void Parses_finished_V85_game()
    {
        var game = TestData.V85Jagersro();

        Assert.Equal("V85_2026-11-21_7_5", game.Id);
        Assert.Equal(GameTypes.V85, game.GameType);
        Assert.Equal(new DateOnly(2026, 11, 21), game.Date);
        Assert.Equal("Jägersro", game.TrackName);
        Assert.Equal(8, game.LegCount);
        Assert.Equal(new[] { 7, 5, 12, 3, 5, 8, 2, 5 }, game.Legs.Select(l => l.Winners.Single()));
        Assert.True(game.IsComplete);
        Assert.Equal(142_962m, game.Payouts[8]);
        Assert.Equal(1_063m, game.Payouts[7]);
        Assert.Equal(32m, game.Payouts[6]);
        Assert.Equal(7m, game.Payouts[5]);
    }

    [Fact]
    public void Parses_starters_with_scratchings_and_distribution()
    {
        var leg1 = TestData.V85Jagersro().Legs[0];

        Assert.Equal(1, leg1.Number);
        Assert.Equal(5, leg1.RaceNumber);
        var scratched = leg1.Starters.Where(s => s.Scratched).Select(s => s.Number);
        Assert.Equal(new[] { 1, 3, 11, 12 }, scratched);
        var two = leg1.Starters.Single(s => s.Number == 2);
        Assert.Equal("Johan Untersteiner", two.Driver);
        Assert.Equal(20.5, two.BetDistribution!.Value, 3);
        Assert.False(string.IsNullOrWhiteSpace(two.HorseName));
        Assert.Equal(15, leg1.StartTime!.Value.Hour);
    }

    [Fact]
    public void Parses_finished_V75_game()
    {
        var game = TestData.V75Results();

        Assert.Equal(GameTypes.V75, game.GameType);
        Assert.Equal(7, game.LegCount);
        Assert.True(game.IsComplete);
        Assert.Equal(new[] { 5, 6, 7 }, game.Payouts.Keys.OrderBy(k => k));
        Assert.Equal(10_467_34m, game.Payouts[7]);
    }

    [Fact]
    public void Upcoming_game_has_no_winners_or_payouts()
    {
        var game = TestData.V75Upcoming();

        Assert.Equal("Östersund", game.TrackName);
        Assert.Equal(7, game.LegCount);
        Assert.All(game.Legs, l => Assert.False(l.IsDecided));
        Assert.Empty(game.Payouts);
        Assert.False(game.IsComplete);
        Assert.All(game.Legs, l => Assert.NotEmpty(l.Starters));
    }

    [Fact]
    public void Parses_product_lists()
    {
        var v85 = AtgParser.ParseProduct(TestData.Read("products_V85.json"));
        Assert.Equal(2, v85.Count);
        Assert.All(v85, g => Assert.False(g.Upcoming));
        Assert.Equal("Eskilstuna", v85[0].TrackName);

        var v75 = AtgParser.ParseProduct(TestData.Read("products_V75.json"));
        var next = Assert.Single(v75, g => g.Upcoming);
        Assert.Equal("V75_2026-12-12_33_5", next.Id);
        Assert.Equal(GameTypes.V75, next.GameType);
    }

    [Theory]
    [InlineData("V75_2026-12-12_33_5", "V75")]
    [InlineData("V85_2026-11-21_7_5", "V85")]
    [InlineData("nonsense", "")]
    public void Game_type_from_id(string id, string expected) =>
        Assert.Equal(expected, GameTypes.FromGameId(id));
}
