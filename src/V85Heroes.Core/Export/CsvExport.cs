using System.Globalization;
using System.Text;
using V85Heroes.Core.Models;
using V85Heroes.Core.Stats;

namespace V85Heroes.Core.Export;

/// <summary>CSV för Excel (semikolon och decimalkomma, som svensk Excel förväntar sig).</summary>
public static class CsvExport
{
    private static readonly CultureInfo Sv = CultureInfo.GetCultureInfo("sv-SE");

    public static string Results(IEnumerable<Game> games, IEnumerable<Coupon> coupons, IEnumerable<Participant> participants)
    {
        var names = participants.ToDictionary(p => p.Id, p => p.Name);
        var sb = new StringBuilder();
        sb.AppendLine("Datum;Spelform;Bana;Deltagare;Rader;Insats;Vinst;Netto;Bästa antal rätt;Antal avdelningar");
        foreach (var r in StatsService.Results(games, coupons))
        {
            sb.AppendJoin(';',
                r.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                r.GameType,
                Field(r.Track),
                Field(names.GetValueOrDefault(r.ParticipantId, "(borttagen)")),
                r.Rows.ToString(CultureInfo.InvariantCulture),
                r.Cost.ToString("0.00", Sv),
                r.Winnings.ToString("0.00", Sv),
                r.Net.ToString("0.00", Sv),
                r.BestCorrect.ToString(CultureInfo.InvariantCulture),
                r.LegCount.ToString(CultureInfo.InvariantCulture));
            sb.AppendLine();
        }
        return sb.ToString();
    }

    private static string Field(string s) =>
        s.IndexOfAny(new[] { ';', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
}
