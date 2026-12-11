using V85Heroes.Core.Stats;

namespace V85Heroes.Core.Tests;

public class InsightsTests
{
    private static readonly V85Heroes.Core.Models.Participant Anna = StatsServiceTests.Anna;
    private static readonly V85Heroes.Core.Models.Participant Bosse = StatsServiceTests.Bosse;

    [Fact]
    public void Details_show_picks_against_winners_per_leg()
    {
        var (games, coupons) = StatsServiceTests.Data();
        var details = InsightsService.Details(games, coupons, StatsPeriod.AllTime);
        Assert.Equal(4, details.Count);

        var annaV85 = details.Single(d => d.Result.ParticipantId == Anna.Id && d.Result.GameType == "V85");
        Assert.Equal(8, annaV85.Legs.Count);
        Assert.Equal(7, annaV85.LegsHit);
        var last = annaV85.Legs[7];
        Assert.Equal(8, last.Leg);
        Assert.Equal(new[] { 4 }, last.Picks);
        Assert.Equal(new[] { 5 }, last.Winners);
        Assert.False(last.Hit);
        Assert.True(last.Spik);
        Assert.False(string.IsNullOrEmpty(last.WinnerName));
        Assert.True(annaV85.OneFromAll);

        var bosseV85 = details.Single(d => d.Result.ParticipantId == Bosse.Id && d.Result.GameType == "V85");
        Assert.Equal(new[] { 2, 7 }, bosseV85.Legs[0].Picks);
        Assert.False(bosseV85.Legs[0].Spik);
    }

    [Fact]
    public void Participant_insights()
    {
        var (games, coupons) = StatsServiceTests.Data();
        var all = InsightsService.Build(games, coupons, new[] { Anna, Bosse }, StatsPeriod.AllTime);
        var anna = all.Single(i => i.Participant.Id == Anna.Id);

        Assert.Equal(2, anna.Games.Count);
        Assert.Equal(15, anna.LegsPlayed);
        Assert.Equal(7, anna.LegsHit);
        Assert.Equal(50, anna.HitRateByLeg[0]);
        Assert.Equal(0, anna.HitRateByLeg[7]);
        Assert.Equal(1, anna.CorrectHistogram[7]);
        Assert.Equal(1, anna.CorrectHistogram[0]);
        Assert.Equal(15, anna.Spikes);
        Assert.Equal(7, anna.SpikesHit);
        Assert.Equal(1, anna.LongestWinStreak);
        Assert.Equal(1, anna.CurrentDrySpell);
        Assert.Equal(1, anna.OneFromAll);
        Assert.NotNull(anna.AveragePickShare);
        Assert.NotNull(anna.BiggestUpset);
        Assert.Equal("V85", anna.BestGame!.Result.GameType);
        Assert.Equal(11, anna.BestMonth!.Month);
        Assert.Equal(12, anna.WorstMonth!.Month);

        var bosse = all.Single(i => i.Participant.Id == Bosse.Id);
        Assert.Equal(2, bosse.CorrectHistogram[7]); // 7 av 8 på V85 och 7 av 7 på V75
        var missed = bosse.Games.SelectMany(g => g.Legs.Where(l => l.Spik && l.Hit == false).Select(l => g.Result.GameType + ":" + l.Leg + ":" + string.Join(",", l.Picks) + "/" + string.Join(",", l.Winners)));
        Assert.Equal("V85:8:4/5", string.Join(" ", missed)); // bara V85 avdelning 8 missad som spik
    }

    [Fact]
    public void Period_filter_applies()
    {
        var (games, coupons) = StatsServiceTests.Data();
        var dec = InsightsService.Build(games, coupons, new[] { Anna }, new StatsPeriod(2026, 12)).Single();
        Assert.Single(dec.Games);
        Assert.Equal(0, dec.LegsHit);
        Assert.Null(dec.BiggestUpset);
    }
}
