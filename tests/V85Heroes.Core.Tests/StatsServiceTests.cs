using V85Heroes.Core.Models;
using V85Heroes.Core.Stats;

namespace V85Heroes.Core.Tests;

public class StatsServiceTests
{
    internal static readonly Participant Anna = new() { Name = "Anna" };
    internal static readonly Participant Bosse = new() { Name = "Bosse" };

    private static Coupon C(Participant p, Game g, decimal price, params int[][] legs) => new()
    {
        ParticipantId = p.Id, GameId = g.Id, RowPrice = price, Legs = legs.Select(l => l.ToList()).ToList(),
    };

    internal static (Game[] games, Coupon[] coupons) Data()
    {
        var v85 = TestData.V85Jagersro();   // november
        var v75 = TestData.V75Results();    // december
        var upcoming = TestData.V75Upcoming();
        var v75Winners = v75.Legs.Select(l => new[] { l.Winners[0] }).ToArray();
        var v75Miss = v75.Legs.Select(l => new[] { l.Starters.First(s => !s.Scratched && !l.Winners.Contains(s.Number)).Number }).ToArray();
        var coupons = new[]
        {
            C(Anna, v85, 0.5m, [7], [5], [12], [3], [5], [8], [2], [4]),            // 7 rätt: 1 063 kr
            C(Bosse, v85, 0.5m, [7, 2], [5, 1], [12], [3], [5], [8], [2], [4]),    // 4 rader
            C(Anna, v75, 0.6m, v75Miss),                                         // 0 rätt
            C(Bosse, v75, 0.6m, v75Winners),                                     // 7 rätt V75
            C(Anna, upcoming, 0.6m, upcoming.Legs.Select(l => new[] { l.Starters[0].Number }).ToArray()),
        };
        return (new[] { v85, v75, upcoming }, coupons);
    }

    [Fact]
    public void Only_finished_games_count()
    {
        var (games, coupons) = Data();
        var results = StatsService.Results(games, coupons);
        Assert.Equal(4, results.Count);
        Assert.DoesNotContain(results, r => r.GameId == "V75_2026-12-12_33_5");
    }

    [Fact]
    public void All_time_totals_and_ranking()
    {
        var (games, coupons) = Data();
        var report = StatsService.Build(games, coupons, new[] { Anna, Bosse }, StatsPeriod.AllTime);

        var bosse = report.Participants[0];
        Assert.Equal("Bosse", bosse.Participant.Name);
        Assert.Equal(2, bosse.Games);
        Assert.Equal(2.00m + 0.60m, bosse.Cost);
        Assert.Equal(1, bosse.AllCorrectCount);

        var anna = report.Participants[1];
        Assert.Equal(0.50m + 0.60m, anna.Cost);
        Assert.Equal(1_063m, anna.Winnings);
        Assert.Equal(7, anna.BestCorrect);
        Assert.Equal(1, anna.WinningGames);
        Assert.Equal(2, report.GameCount);
    }

    [Fact]
    public void Month_filter()
    {
        var (games, coupons) = Data();
        var nov = StatsService.Build(games, coupons, new[] { Anna, Bosse }, new StatsPeriod(2026, 11));
        Assert.All(nov.Results, r => Assert.Equal(11, r.Date.Month));
        Assert.Equal(0.50m, nov.Participants.Single(p => p.Participant.Name == "Anna").Cost);
        Assert.Equal("november 2026", nov.Period.Label);

        var months = StatsService.AvailableMonths(StatsService.Results(games, coupons));
        Assert.Equal(new[] { (2026, 12), (2026, 11) }, months);
    }

    [Fact]
    public void Cumulative_net_has_a_point_per_game()
    {
        var (games, coupons) = Data();
        var report = StatsService.Build(games, coupons, new[] { Anna, Bosse }, StatsPeriod.AllTime);
        var points = StatsService.CumulativeNet(report);
        Assert.Equal(2, points.Count);
        Assert.Equal(1_063m - 0.5m, points[0].Net[Anna.Id]);
        Assert.Equal(1_063m - 0.5m - 0.6m, points[1].Net[Anna.Id]);
    }

    [Fact]
    public void Manual_winnings_count_without_results()
    {
        var game = TestData.V75Upcoming();
        var c = C(Anna, game, 0.6m, game.Legs.Select(l => new[] { l.Starters[0].Number }).ToArray());
        c.ManualWinnings = 250m;
        var results = StatsService.Results(new[] { game }, new[] { c });
        Assert.Equal(250m, Assert.Single(results).Winnings);
    }
}
