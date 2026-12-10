using V85Heroes.Core.Calculation;
using V85Heroes.Core.Models;

namespace V85Heroes.Core.Tests;

public class LeaderboardTests
{
    [Fact]
    public void Ranks_by_correct_then_winnings_and_sums_coupons()
    {
        var game = TestData.V85Jagersro();
        var anna = new Participant { Name = "Anna" };
        var bosse = new Participant { Name = "Bosse" };
        Coupon C(Participant p, params int[][] legs) => new()
        {
            ParticipantId = p.Id, GameId = game.Id, RowPrice = 0.5m, Legs = legs.Select(l => l.ToList()).ToList(),
        };

        var coupons = new[]
        {
            C(anna, [7], [5], [12], [3], [5], [8], [2], [4]),      // 7 rätt
            C(anna, [2], [2], [2], [2], [2], [2], [2], [2]),       // 1 rätt
            C(bosse, [7, 4], [5], [12], [3], [5], [8], [2], [5]),  // 8 rätt
        };

        var board = Leaderboard.Build(game, coupons, new[] { anna, bosse });

        Assert.Equal("Bosse", board[0].Participant.Name);
        Assert.Equal(8, board[0].Correct);
        Assert.Equal(142_962m + 1_063m, board[0].Winnings);
        Assert.Equal(1.00m, board[0].Cost);

        Assert.Equal("Anna", board[1].Participant.Name);
        Assert.Equal(2, board[1].Coupons);
        Assert.Equal(7, board[1].Correct);
        Assert.Equal(1_063m, board[1].Winnings);
        Assert.Equal(1.00m, board[1].Cost);
        Assert.True(board[1].IsFinal);
        Assert.Equal(new bool?[] { true, true, true, true, true, true, true, false }, board[1].LegHits);
    }
}
