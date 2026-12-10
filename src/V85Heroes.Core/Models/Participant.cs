namespace V85Heroes.Core.Models;

/// <summary>En travkompis som lämnar rader.</summary>
public sealed class Participant
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    /// <summary>Färg i formatet #RRGGBB, används i diagram.</summary>
    public string Color { get; set; } = "#3B82F6";
    /// <summary>E-postadress, används när statistiken delas via mail.</summary>
    public string Email { get; set; } = "";
    public bool Active { get; set; } = true;
}
