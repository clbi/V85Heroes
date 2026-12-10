using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using V85Heroes.Core.Models;
using V85Heroes.Core.Stats;

namespace V85Heroes.Core.Export;

/// <summary>
/// Skapar en fristående, interaktiv HTML-fil med statistik och grafer som kan skickas
/// som bilaga i ett mail. Allt (CSS, JavaScript, data) ligger i filen; inga externa
/// resurser laddas. Utan JavaScript visas en enkel topplista.
/// </summary>
public static class HtmlReport
{
    private static readonly CultureInfo Sv = CultureInfo.GetCultureInfo("sv-SE");

    public static string FileName(string groupName, DateTime now)
    {
        var safe = System.Text.RegularExpressions.Regex.Replace(
            new string(groupName.Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray()), "-{2,}", "-").Trim('-');
        if (safe.Length == 0) safe = "V85-Heroes";
        return $"{safe}-statistik-{now:yyyy-MM-dd}.html";
    }

    public static string Generate(
        string groupName,
        IEnumerable<Game> games,
        IEnumerable<Coupon> coupons,
        IEnumerable<Participant> participants,
        DateTimeOffset generated)
    {
        var gameList = games.ToList();
        var people = participants.ToList();
        var couponList = coupons.ToList();
        var results = StatsService.Results(gameList, couponList);
        var details = InsightsService.Details(gameList, couponList, StatsPeriod.AllTime)
            .ToDictionary(d => (d.Result.GameId, d.Result.ParticipantId));
        var usedGames = results.Select(r => r.GameId).ToHashSet();

        var data = new
        {
            group = groupName,
            participants = people
                .Where(p => p.Active || results.Any(r => r.ParticipantId == p.Id))
                .Select(p => new { id = p.Id.ToString("N"), name = p.Name, color = p.Color, active = p.Active }),
            results = results.Select(r => new
            {
                p = r.ParticipantId.ToString("N"),
                game = r.GameId,
                type = r.GameType,
                date = r.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                track = r.Track,
                rows = r.Rows,
                cost = r.Cost,
                win = r.Winnings,
                correct = r.BestCorrect,
                legs = r.LegCount,
                minPay = GameTypes.MinPayingCorrect(r.GameType, r.LegCount),
                // Valda hästar per avdelning och om någon av dem vann (null = inget resultat).
                picks = details.TryGetValue((r.GameId, r.ParticipantId), out var d)
                    ? d.Legs.Select(l => (object)new { n = l.Leg, h = l.Picks, hit = l.Hit, s = l.PickShares.Select(x => Math.Round(x, 1)) }).ToArray()
                    : Array.Empty<object>(),
            }),
            games = gameList.Where(g => usedGames.Contains(g.Id)).ToDictionary(
                g => g.Id,
                g => new
                {
                    payouts = g.Payouts.ToDictionary(p => p.Key.ToString(CultureInfo.InvariantCulture), p => p.Value),
                    winners = g.Legs.Select(l => string.Join("/", l.Winners)).ToArray(),
                    // Vinnarens namn och andel av insatsen (procent) per avdelning.
                    win = g.Legs.Select(l =>
                    {
                        var w = l.Starters.FirstOrDefault(s => l.Winners.Contains(s.Number));
                        return new { name = w?.HorseName ?? "", pct = w?.BetDistribution };
                    }).ToArray(),
                }),
        };

        // Standardkodningen skriver <, > och & som \u003C osv., så ingen sträng kan avsluta script-taggen.
        var json = JsonSerializer.Serialize(data);

        var report = StatsService.Build(gameList, couponList, people, StatsPeriod.AllTime);
        var title = $"{groupName} – statistik";

        return Template()
            .Replace("__TITLE__", Html(title))
            .Replace("__GROUP__", Html(groupName))
            .Replace("__GENERATED__", Html(generated.ToString("d MMMM yyyy 'kl.' HH:mm", Sv)))
            .Replace("__STATIC__", StaticTable(report))
            .Replace("__DATA__", json);
    }

    /// <summary>Topplista utan JavaScript, för förhandsvisning i mailprogram.</summary>
    private static string StaticTable(StatsReport report)
    {
        var sb = new StringBuilder();
        sb.Append("<div class=\"card\"><h2>Topplista, all tid</h2><table><tr><th>#</th><th>Deltagare</th><th>Omgångar</th><th>Insats</th><th>Vinst</th><th>Netto</th></tr>");
        var i = 0;
        foreach (var p in report.Participants)
        {
            i++;
            sb.Append("<tr><td>").Append(i).Append("</td><td><b>").Append(Html(p.Participant.Name))
              .Append("</b></td><td>").Append(p.Games)
              .Append("</td><td>").Append(Kr(p.Cost))
              .Append("</td><td>").Append(Kr(p.Winnings))
              .Append("</td><td class=\"").Append(p.Net > 0 ? "pos" : p.Net < 0 ? "neg" : "").Append("\">").Append((p.Net > 0 ? "+" : "") + Kr(p.Net))
              .Append("</td></tr>");
        }
        sb.Append("</table><p class=\"muted\">Öppna filen i en webbläsare för grafer och fler perioder.</p></div>");
        return sb.ToString();
    }

    /// <summary>Kodar bara de tecken som måste kodas, så att å, ä och ö står kvar som de är.</summary>
    private static string Html(string s) =>
        s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&#39;");

    private static string Kr(decimal v) => v.ToString("#,##0.## kr", Sv);

    private static string? _template;
    private static string Template()
    {
        if (_template is not null) return _template;
        var asm = typeof(HtmlReport).Assembly;
        var name = asm.GetManifestResourceNames().Single(n => n.EndsWith("report.html", StringComparison.Ordinal));
        using var stream = asm.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return _template = reader.ReadToEnd();
    }
}
