using V85Heroes.Core.Calculation;
using V85Heroes.Core.Models;

namespace V85Heroes.Core.Stats;

/// <summary>Period för statistiken. Month null = hela året, Year null = all tid.</summary>
public sealed record StatsPeriod(int? Year, int? Month)
{
    public static readonly StatsPeriod AllTime = new(null, null);

    public bool Contains(DateOnly date) =>
        (Year is null || date.Year == Year) && (Month is null || date.Month == Month);

    public string Label => (Year, Month) switch
    {
        (null, _) => "All tid",
        (int y, null) => $"Hela {y}",
        (int y, int m) => new DateOnly(y, m, 1).ToString("MMMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("sv-SE")),
    };
}

/// <summary>Ett avgjort spel för en deltagare på en omgång (alla deltagarens rader sammanslagna).</summary>
public sealed record GameResult(
    Guid ParticipantId,
    string GameId,
    string GameType,
    DateOnly Date,
    string Track,
    long Rows,
    decimal Cost,
    decimal Winnings,
    int BestCorrect,
    int LegCount)
{
    public decimal Net => Winnings - Cost;
    public bool AllCorrect => BestCorrect == LegCount && LegCount > 0;
}

public sealed record ParticipantStats(
    Participant Participant,
    int Games,
    long Rows,
    decimal Cost,
    decimal Winnings,
    double AverageCorrect,
    int BestCorrect,
    decimal BiggestWin,
    int AllCorrectCount,
    int WinningGames)
{
    public decimal Net => Winnings - Cost;
    /// <summary>Återbetalning i procent av insatsen (100 = plus minus noll).</summary>
    public double? ReturnPercent => Cost == 0 ? null : (double)(Winnings / Cost * 100);
}

public sealed record MonthTotal(int Year, int Month, Guid ParticipantId, decimal Cost, decimal Winnings)
{
    public decimal Net => Winnings - Cost;
}

public sealed record StatsReport(
    StatsPeriod Period,
    IReadOnlyList<ParticipantStats> Participants,
    IReadOnlyList<GameResult> Results,
    IReadOnlyList<MonthTotal> Months)
{
    public decimal TotalCost => Participants.Sum(p => p.Cost);
    public decimal TotalWinnings => Participants.Sum(p => p.Winnings);
    public decimal TotalNet => TotalWinnings - TotalCost;
    public int GameCount => Results.Select(r => r.GameId).Distinct().Count();
    public GameResult? BestGame => Results.Where(r => r.Winnings > 0).MaxBy(r => r.Winnings);
}

public static class StatsService
{
    /// <summary>
    /// Alla avgjorda spel per deltagare och omgång. En omgång räknas när ATG:s resultat
    /// är klart, eller när alla deltagarens rader har vinst ifylld för hand.
    /// </summary>
    public static List<GameResult> Results(IEnumerable<Game> games, IEnumerable<Coupon> coupons)
    {
        var byId = games.ToDictionary(g => g.Id);
        var list = new List<GameResult>();
        foreach (var group in coupons.GroupBy(c => (c.GameId, c.ParticipantId)))
        {
            byId.TryGetValue(group.Key.GameId, out var game);
            var evaluated = group.Select(c => CouponCalculator.Evaluate(c, game)).ToList();
            var final = game?.IsComplete == true || evaluated.All(r => r.IsManual);
            if (!final) continue;

            var type = game?.GameType ?? GameTypes.FromGameId(group.Key.GameId);
            var date = game?.Date ?? Atg.AtgParser.DateFromId(group.Key.GameId) ?? DateOnly.MinValue;
            list.Add(new GameResult(
                group.Key.ParticipantId,
                group.Key.GameId,
                type,
                date,
                game?.TrackName ?? "",
                evaluated.Sum(r => r.Rows),
                evaluated.Sum(r => r.Cost),
                evaluated.Sum(r => r.Winnings),
                evaluated.Max(r => r.Correct),
                game?.LegCount ?? group.First().Legs.Count));
        }
        return list.OrderBy(r => r.Date).ThenBy(r => r.GameId).ToList();
    }

    public static StatsReport Build(
        IEnumerable<Game> games,
        IEnumerable<Coupon> coupons,
        IEnumerable<Participant> participants,
        StatsPeriod period)
    {
        var people = participants.ToList();
        var results = Results(games, coupons).Where(r => period.Contains(r.Date)).ToList();

        var stats = people
            .Select(p =>
            {
                var mine = results.Where(r => r.ParticipantId == p.Id).ToList();
                return new ParticipantStats(
                    p,
                    mine.Count,
                    mine.Sum(r => r.Rows),
                    mine.Sum(r => r.Cost),
                    mine.Sum(r => r.Winnings),
                    mine.Count == 0 ? 0 : mine.Average(r => r.BestCorrect),
                    mine.Count == 0 ? 0 : mine.Max(r => r.BestCorrect),
                    mine.Count == 0 ? 0 : mine.Max(r => r.Winnings),
                    mine.Count(r => r.AllCorrect),
                    mine.Count(r => r.Winnings > 0));
            })
            .Where(s => s.Games > 0 || s.Participant.Active)
            .OrderByDescending(s => s.Net)
            .ThenByDescending(s => s.Winnings)
            .ThenBy(s => s.Participant.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var months = results
            .GroupBy(r => (r.Date.Year, r.Date.Month, r.ParticipantId))
            .Select(g => new MonthTotal(g.Key.Year, g.Key.Month, g.Key.ParticipantId, g.Sum(r => r.Cost), g.Sum(r => r.Winnings)))
            .OrderBy(m => m.Year).ThenBy(m => m.Month)
            .ToList();

        return new StatsReport(period, stats, results, months);
    }

    /// <summary>
    /// Kumulativt netto per deltagare efter varje omgång (alla deltagare får en punkt per
    /// omgång, så att linjerna går att jämföra).
    /// </summary>
    public static List<(DateOnly Date, string GameId, Dictionary<Guid, decimal> Net)> CumulativeNet(StatsReport report)
    {
        var running = report.Participants.ToDictionary(p => p.Participant.Id, _ => 0m);
        var points = new List<(DateOnly, string, Dictionary<Guid, decimal>)>();
        foreach (var game in report.Results.GroupBy(r => (r.Date, r.GameId)).OrderBy(g => g.Key.Date))
        {
            foreach (var r in game)
                if (running.ContainsKey(r.ParticipantId)) running[r.ParticipantId] += r.Net;
            points.Add((game.Key.Date, game.Key.GameId, new Dictionary<Guid, decimal>(running)));
        }
        return points;
    }

    /// <summary>Månader (år, månad) som har avgjorda spel, nyast först.</summary>
    public static List<(int Year, int Month)> AvailableMonths(IEnumerable<GameResult> results) =>
        results.Select(r => (r.Date.Year, r.Date.Month)).Distinct()
            .OrderByDescending(m => m.Year).ThenByDescending(m => m.Month).ToList();
}
