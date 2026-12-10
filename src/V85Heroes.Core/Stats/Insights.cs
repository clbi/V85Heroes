using V85Heroes.Core.Calculation;
using V85Heroes.Core.Models;

namespace V85Heroes.Core.Stats;

/// <summary>En avdelning i en deltagares spel: valda hästar mot vinnaren.</summary>
/// <param name="Leg">Avdelningsnummer, från 1.</param>
/// <param name="Picks">Valda startnummer (alla deltagarens rader sammanslagna).</param>
/// <param name="Winners">Vinnande startnummer, tomt om avdelningen saknar resultat.</param>
/// <param name="WinnerName">Vinnarhästens namn.</param>
/// <param name="WinnerShare">Hur stor andel av insatsen (procent) som låg på vinnaren.</param>
/// <param name="Hit">True om någon vald häst vann, null om resultat saknas.</param>
/// <param name="PickShares">Andel av insatsen (procent) för de valda hästarna som ATG har siffror för.</param>
public sealed record LegPick(int Leg, IReadOnlyList<int> Picks, IReadOnlyList<int> Winners, string WinnerName, double? WinnerShare, bool? Hit, IReadOnlyList<double> PickShares)
{
    // En enda häst vald i avdelningen.
    public bool Spik => Picks.Count == 1;
    // Vinnaren hade under 10 % av insatsen.
    public bool Upset => WinnerShare is < 10;
}

/// <summary>En deltagares avgjorda spel med detaljer per avdelning.</summary>
public sealed record GameDetail(GameResult Result, IReadOnlyList<LegPick> Legs, int MinPayingCorrect)
{
    public int LegsHit => Legs.Count(l => l.Hit == true);
    // Ett rätt från lägsta vinstgrupp, utan vinst.
    public bool OneFromPayout => Result.Winnings == 0 && Result.BestCorrect == MinPayingCorrect - 1;
    // Ett rätt från alla rätt.
    public bool OneFromAll => Result.LegCount > 0 && Result.BestCorrect == Result.LegCount - 1;
}

/// <summary>Fördjupad statistik för en deltagare under en period.</summary>
public sealed record ParticipantInsights(
    Participant Participant,
    IReadOnlyList<GameDetail> Games,
    int LegsPlayed,
    int LegsHit,
    // Träffprocent per avdelningsnummer (index 0 = avdelning 1), null om ospelad.
    IReadOnlyList<double?> HitRateByLeg,
    // Antal omgångar per antal rätt (index = antal rätt).
    IReadOnlyList<int> CorrectHistogram,
    int Spikes,
    int SpikesHit,
    // Genomsnittlig andel av insatsen (procent) på de hästar man valt. Högt = favoritspelare.
    double? AveragePickShare,
    // Den minst spelade vinnaren man hade med.
    (GameDetail Game, LegPick Leg)? BiggestUpset,
    int UpsetsHit,
    int LongestWinStreak,
    int LongestDrySpell,
    int CurrentDrySpell,
    GameDetail? BestGame,
    GameDetail? WorstGame,
    int OneFromPayout,
    int OneFromAll,
    MonthTotal? BestMonth,
    MonthTotal? WorstMonth)
{
    public double? HitRate => LegsPlayed == 0 ? null : 100.0 * LegsHit / LegsPlayed;
    public double? SpikeHitRate => Spikes == 0 ? null : 100.0 * SpikesHit / Spikes;
    public double AverageRows => Games.Count == 0 ? 0 : Games.Average(g => (double)g.Result.Rows);
    public decimal AverageCost => Games.Count == 0 ? 0 : Games.Average(g => g.Result.Cost);

    // "Favoritspelare", "Skrällspelare" eller "Blandat", efter hur spelade de valda hästarna är.
    public string Style => AveragePickShare switch
    {
        null => "–",
        >= 25 => "Favoritspelare",
        < 14 => "Skrällspelare",
        _ => "Blandat",
    };
}

public static class InsightsService
{
    // Alla avgjorda spel med detaljer per avdelning, äldst först.
    public static List<GameDetail> Details(IEnumerable<Game> games, IEnumerable<Coupon> coupons, StatsPeriod period)
    {
        var gameList = games.ToList();
        var byId = gameList.ToDictionary(g => g.Id);
        var couponList = coupons.ToList();
        var byKey = couponList.GroupBy(c => (c.GameId, c.ParticipantId)).ToDictionary(g => g.Key, g => g.ToList());

        var list = new List<GameDetail>();
        foreach (var result in StatsService.Results(gameList, couponList).Where(r => period.Contains(r.Date)))
        {
            byId.TryGetValue(result.GameId, out var game);
            var mine = byKey[(result.GameId, result.ParticipantId)];
            var legs = new List<LegPick>();
            if (game is not null)
            {
                for (var i = 0; i < game.Legs.Count; i++)
                {
                    var leg = game.Legs[i];
                    var picks = mine.Where(c => c.Legs.Count == game.Legs.Count)
                        .SelectMany(c => c.Legs[i]).Distinct().OrderBy(n => n).ToList();
                    if (picks.Count == 0) continue;
                    var effective = mine.Where(c => c.Legs.Count == game.Legs.Count)
                        .SelectMany(c => CouponCalculator.EffectiveSelection(c.Legs[i], leg)).ToHashSet();
                    var winner = leg.Starters.FirstOrDefault(s => leg.Winners.Contains(s.Number));
                    legs.Add(new LegPick(
                        leg.Number > 0 ? leg.Number : i + 1,
                        picks,
                        leg.Winners.ToList(),
                        winner?.HorseName ?? "",
                        winner?.BetDistribution,
                        leg.IsDecided ? effective.Overlaps(leg.Winners) : null,
                        picks.Select(n => leg.Starters.FirstOrDefault(st => st.Number == n)?.BetDistribution)
                            .OfType<double>().ToList()));
                }
            }
            list.Add(new GameDetail(result, legs, GameTypes.MinPayingCorrect(result.GameType, result.LegCount)));
        }
        return list;
    }

    public static List<ParticipantInsights> Build(
        IEnumerable<Game> games,
        IEnumerable<Coupon> coupons,
        IEnumerable<Participant> participants,
        StatsPeriod period)
    {
        var details = Details(games, coupons, period);
        return participants.Select(p => For(p, details.Where(d => d.Result.ParticipantId == p.Id).ToList())).ToList();
    }

    private static ParticipantInsights For(Participant p, List<GameDetail> mine)
    {
        var decidedLegs = mine.SelectMany(g => g.Legs).Where(l => l.Hit is not null).ToList();
        var maxLeg = mine.SelectMany(g => g.Legs).Select(l => l.Leg).DefaultIfEmpty(0).Max();
        var byLeg = Enumerable.Range(1, maxLeg).Select(n =>
        {
            var legs = decidedLegs.Where(l => l.Leg == n).ToList();
            return legs.Count == 0 ? (double?)null : 100.0 * legs.Count(l => l.Hit == true) / legs.Count;
        }).ToList();

        var maxCorrect = mine.Select(g => g.Result.LegCount).DefaultIfEmpty(0).Max();
        var histogram = new int[maxCorrect + 1];
        foreach (var g in mine) histogram[Math.Clamp(g.Result.BestCorrect, 0, maxCorrect)]++;

        var spikes = decidedLegs.Where(l => l.Spik).ToList();

        var pickShares = mine.SelectMany(g => g.Legs).SelectMany(l => l.PickShares).ToList();

        var upsets = mine.SelectMany(g => g.Legs.Where(l => l.Hit == true && l.WinnerShare is not null).Select(l => (Game: g, Leg: l))).ToList();
        (GameDetail, LegPick)? biggest = upsets.Count == 0 ? null : upsets.MinBy(u => u.Leg.WinnerShare);

        int longestWin = 0, longestDry = 0, run = 0, dry = 0;
        foreach (var g in mine.OrderBy(g => g.Result.Date).ThenBy(g => g.Result.GameId))
        {
            if (g.Result.Winnings > 0) { run++; dry = 0; }
            else { dry++; run = 0; }
            longestWin = Math.Max(longestWin, run);
            longestDry = Math.Max(longestDry, dry);
        }

        var months = mine.GroupBy(g => (g.Result.Date.Year, g.Result.Date.Month))
            .Select(m => new MonthTotal(m.Key.Year, m.Key.Month, p.Id, m.Sum(g => g.Result.Cost), m.Sum(g => g.Result.Winnings)))
            .ToList();

        return new ParticipantInsights(
            p,
            mine,
            decidedLegs.Count,
            decidedLegs.Count(l => l.Hit == true),
            byLeg,
            histogram,
            spikes.Count,
            spikes.Count(l => l.Hit == true),
            pickShares.Count == 0 ? null : pickShares.Average(),
            biggest,
            upsets.Count(u => u.Leg.Upset),
            longestWin,
            longestDry,
            dry,
            mine.Count == 0 ? null : mine.MaxBy(g => g.Result.Net),
            mine.Count == 0 ? null : mine.MinBy(g => g.Result.Net),
            mine.Count(g => g.OneFromPayout),
            mine.Count(g => g.OneFromAll),
            months.Count == 0 ? null : months.MaxBy(m => m.Net),
            months.Count == 0 ? null : months.MinBy(m => m.Net));
    }
}
