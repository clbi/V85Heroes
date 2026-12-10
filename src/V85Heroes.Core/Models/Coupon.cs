namespace V85Heroes.Core.Models;

/// <summary>En deltagares rad (system) på en omgång.</summary>
public sealed class Coupon
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ParticipantId { get; set; }
    public string GameId { get; set; } = "";
    /// <summary>Valda startnummer per avdelning, en lista per avdelning.</summary>
    public List<List<int>> Legs { get; set; } = new();
    /// <summary>Pris per rad i kronor när raden lämnades.</summary>
    public decimal RowPrice { get; set; }
    /// <summary>Om satt ersätter den den beräknade vinsten (t.ex. för reducerade system eller V7).</summary>
    public decimal? ManualWinnings { get; set; }
    public string Comment { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;

    public static Coupon CreateFor(Game game, Guid participantId, decimal rowPrice) => new()
    {
        ParticipantId = participantId,
        GameId = game.Id,
        RowPrice = rowPrice,
        Legs = Enumerable.Range(0, game.LegCount).Select(_ => new List<int>()).ToList(),
    };
}
