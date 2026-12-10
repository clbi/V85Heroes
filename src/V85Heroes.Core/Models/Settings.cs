namespace V85Heroes.Core.Models;

public sealed class Settings
{
    /// <summary>Radpris i kronor per spelform. Saknas en spelform används ATG:s pris.</summary>
    public Dictionary<string, decimal> RowPrices { get; set; } = new();
    /// <summary>Spelformer som hämtas från ATG.</summary>
    public List<string> GameTypes { get; set; } = Models.GameTypes.Supported.ToList();
    public bool PollingEnabled { get; set; } = true;
    /// <summary>"Dark" eller "Light".</summary>
    public string Theme { get; set; } = "Dark";
    /// <summary>Gängets namn, visas i appen och i exporten.</summary>
    public string GroupName { get; set; } = "V85 Heroes";

    public decimal RowPriceFor(string gameType) =>
        RowPrices.TryGetValue(gameType, out var p) && p > 0 ? p : Models.GameTypes.DefaultRowPrice(gameType);
}
