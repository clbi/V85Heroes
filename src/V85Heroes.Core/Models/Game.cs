namespace V85Heroes.Core.Models;

/// <summary>En omgång (V85 eller V75), hämtad från ATG och cachad lokalt.</summary>
public sealed class Game
{
    public string Id { get; set; } = "";
    /// <summary>Spelform, t.ex. "V85" eller "V75".</summary>
    public string GameType { get; set; } = "";
    public DateOnly Date { get; set; }
    public string TrackName { get; set; } = "";
    public DateTimeOffset? StartTime { get; set; }
    /// <summary>ATG:s status, t.ex. "bettable", "ongoing", "results".</summary>
    public string Status { get; set; } = "";
    public List<Leg> Legs { get; set; } = new();
    /// <summary>Utdelning i kronor per rad, nyckel = antal rätt (t.ex. 8, 7, 6, 5 för V85).</summary>
    public Dictionary<int, decimal> Payouts { get; set; } = new();
    public DateTimeOffset FetchedAt { get; set; }

    /// <summary>True när alla avdelningar har vinnare och utdelningen är satt.</summary>
    public bool IsComplete =>
        Legs.Count > 0 && Legs.All(l => l.Winners.Count > 0) && Payouts.Count > 0;

    public int LegCount => Legs.Count;

    /// <summary>Lägsta antal rätt som ger utdelning i spelformen.</summary>
    public int MinPayingCorrect => GameTypes.MinPayingCorrect(GameType, LegCount);

    public DateTimeOffset? FirstStart => Legs.Where(l => l.StartTime.HasValue).Select(l => l.StartTime).Min() ?? StartTime;
    public DateTimeOffset? LastStart => Legs.Where(l => l.StartTime.HasValue).Select(l => l.StartTime).Max() ?? StartTime;

    public override string ToString() => $"{GameType} {Date:yyyy-MM-dd} {TrackName}";
}

/// <summary>En avdelning i omgången.</summary>
public sealed class Leg
{
    /// <summary>Avdelningsnummer, från 1.</summary>
    public int Number { get; set; }
    /// <summary>Loppnummer på banan.</summary>
    public int RaceNumber { get; set; }
    public string Name { get; set; } = "";
    public DateTimeOffset? StartTime { get; set; }
    public string Status { get; set; } = "";
    public List<Starter> Starters { get; set; } = new();
    /// <summary>Vinnande startnummer (fler än ett vid dött lopp).</summary>
    public List<int> Winners { get; set; } = new();

    public bool IsDecided => Winners.Count > 0;
}

public sealed class Starter
{
    public int Number { get; set; }
    public string HorseName { get; set; } = "";
    public string Driver { get; set; } = "";
    public bool Scratched { get; set; }
    /// <summary>Andel av insatsen i spelformen i procent (0-100), om ATG lämnar den.</summary>
    public double? BetDistribution { get; set; }
}

/// <summary>Kort info om en omgång i listan från ATG.</summary>
public sealed record GameSummary(string Id, string GameType, DateOnly Date, DateTimeOffset? StartTime, string TrackName, bool Upcoming);
