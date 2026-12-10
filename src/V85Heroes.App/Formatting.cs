using System.Globalization;
using V85Heroes.Core.Models;

namespace V85Heroes.App;

/// <summary>Gemensam svensk formatering av datum, tider och belopp.</summary>
public static class Formatting
{
    public static readonly CultureInfo Sv = new("sv-SE");

    public static string Kr(decimal amount) => amount.ToString("#,##0.## kr", Sv);

    public static string GameTitle(Game g) =>
        $"{g.GameType} · {g.TrackName} · {g.Date.ToString("dddd d MMMM yyyy", Sv)}";

    public static string GameShort(Game g) => $"{g.GameType} {g.Date.ToString("d MMM", Sv)} {g.TrackName}";

    public static string Time(DateTimeOffset? t) => t?.ToLocalTime().ToString("HH:mm", Sv) ?? "";

    public static string Countdown(TimeSpan span)
    {
        if (span.TotalMinutes < 1) return "under en minut";
        if (span.TotalHours < 1) return $"{(int)span.TotalMinutes} min";
        if (span.TotalDays < 1) return $"{(int)span.TotalHours} h {span.Minutes} min";
        return $"{(int)span.TotalDays} d {span.Hours} h";
    }

    /// <summary>Kort status för en omgång, t.ex. "Pågår – 3 av 7 avdelningar klara".</summary>
    public static string GameStatus(Game g, DateTimeOffset now)
    {
        var decided = g.Legs.Count(l => l.IsDecided);
        if (g.IsComplete) return "Avgjord";
        if (g.FirstStart is { } first && first > now) return "Startar om " + Countdown(first - now);
        if (decided == g.LegCount && g.LegCount > 0) return "Alla lopp klara – väntar på utdelning";
        return $"Pågår – {decided} av {g.LegCount} avdelningar klara";
    }
}
