using System.Globalization;
using System.Text.Json.Nodes;
using V85Heroes.Core.Models;

namespace V85Heroes.Core.Atg;

/// <summary>
/// Tolkar svaren från ATG:s (inofficiella) racinginfo-API. API:t är odokumenterat,
/// så tolkningen är medvetet tolerant och provar flera fältnamn där de kan variera.
/// All kunskap om ATG:s format finns i den här klassen.
/// </summary>
public static class AtgParser
{
    /// <summary>Tolkar /products/{spelform} till en lista med omgångar (kommande och avgjorda).</summary>
    public static List<GameSummary> ParseProduct(string json)
    {
        var root = JsonNode.Parse(json);
        var result = new List<GameSummary>();
        if (root is null) return result;

        void AddFrom(string property, bool upcoming)
        {
            if (root[property] is not JsonArray arr) return;
            foreach (var g in arr)
            {
                var id = Str(g?["id"]);
                if (id is null) continue;
                var type = GameTypes.FromGameId(id);
                if (type.Length == 0) continue;
                var start = Time(g?["startTime"]);
                var track = Str(g?["tracks"]?[0]?["name"]) ?? "";
                result.Add(new GameSummary(id, type, DateFromId(id) ?? DateOnly.FromDateTime((start ?? DateTimeOffset.Now).Date), start, track, upcoming));
            }
        }

        AddFrom("upcoming", true);
        AddFrom("results", false);
        return result
            .GroupBy(g => g.Id).Select(g => g.First())
            .OrderBy(g => g.Date)
            .ToList();
    }

    /// <summary>Tolkar /games/{id} till en omgång.</summary>
    public static Game ParseGame(string json, DateTimeOffset? fetchedAt = null)
    {
        var root = JsonNode.Parse(json) ?? throw new FormatException("Tomt svar från ATG.");
        var id = Str(root["id"]) ?? throw new FormatException("Svaret saknar omgångs-id.");
        var type = Str(root["type"]) ?? GameTypes.FromGameId(id);
        var game = new Game
        {
            Id = id,
            GameType = type,
            Status = Str(root["status"]) ?? "",
            FetchedAt = fetchedAt ?? DateTimeOffset.Now,
        };

        if (root["races"] is JsonArray races)
        {
            var legNo = 0;
            foreach (var race in races)
            {
                if (race is null) continue;
                legNo++;
                game.Legs.Add(ParseLeg(race, legNo, type));
                if (string.IsNullOrEmpty(game.TrackName))
                    game.TrackName = Str(race["track"]?["name"]) ?? "";
            }
        }

        game.StartTime = Time(root["startTime"]) ?? game.Legs.FirstOrDefault()?.StartTime;
        game.Date = DateFromId(id) ?? DateOnly.FromDateTime((game.StartTime ?? DateTimeOffset.Now).Date);
        ParsePayouts(root, game);
        return game;
    }

    private static Leg ParseLeg(JsonNode race, int legNo, string type)
    {
        var leg = new Leg
        {
            Number = legNo,
            RaceNumber = Int(race["number"]) ?? legNo,
            Name = Str(race["name"]) ?? "",
            StartTime = Time(race["scheduledStartTime"]) ?? Time(race["startTime"]),
            Status = Str(race["status"]) ?? "",
        };

        if (race["starts"] is JsonArray starts)
        {
            foreach (var s in starts)
            {
                if (s is null) continue;
                var number = Int(s["number"]);
                if (number is null) continue;
                var starter = new Starter
                {
                    Number = number.Value,
                    HorseName = Str(s["horse"]?["name"]) ?? "",
                    Driver = DriverName(s["driver"]),
                    Scratched = Bool(s["scratched"]) ?? false,
                    BetDistribution = BetDistribution(s, type),
                };
                leg.Starters.Add(starter);

                var place = Int(s["result"]?["place"]) ?? Int(s["result"]?["finishOrder"]);
                if (place == 1 && !starter.Scratched) leg.Winners.Add(starter.Number);
            }
        }

        // Reserv: vissa svar har vinnarna direkt på loppet.
        if (leg.Winners.Count == 0 && race["result"]?["winners"] is JsonArray winners)
        {
            foreach (var w in winners)
            {
                var n = Int(w) ?? Int(w?["number"]);
                if (n is not null) leg.Winners.Add(n.Value);
            }
        }

        leg.Winners = leg.Winners.Distinct().OrderBy(n => n).ToList();
        return leg;
    }

    private static void ParsePayouts(JsonNode root, Game game)
    {
        var result = root["pools"]?[game.GameType]?["result"];
        var payouts = result?["payouts"];
        if (payouts is not JsonObject obj) return;

        foreach (var (key, value) in obj)
        {
            if (!int.TryParse(key, out var correct)) continue;
            // Beloppen är i öre i ATG:s API.
            var ore = Dec(value?["payout"]) ?? Dec(value?["amount"]) ?? Dec(value);
            if (ore is null) continue;
            game.Payouts[correct] = ore.Value / 100m;
        }
    }

    private static double? BetDistribution(JsonNode start, string type)
    {
        // Andelen ligger som heltal i hundradels procent (2050 = 20,50 %).
        var raw = Dec(start["pools"]?[type]?["betDistribution"]);
        return raw is null ? null : (double)(raw.Value / 100m);
    }

    private static string DriverName(JsonNode? driver)
    {
        if (driver is null) return "";
        var first = Str(driver["firstName"]) ?? "";
        var last = Str(driver["lastName"]) ?? "";
        var name = $"{first} {last}".Trim();
        return name.Length > 0 ? name : Str(driver["shortName"]) ?? "";
    }

    /// <summary>"V75_2026-12-12_33_5" → 2026-12-12.</summary>
    public static DateOnly? DateFromId(string id)
    {
        var parts = id.Split('_');
        return parts.Length > 1 && DateOnly.TryParseExact(parts[1], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d : null;
    }

    private static string? Str(JsonNode? n) =>
        n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static int? Int(JsonNode? n)
    {
        if (n is not JsonValue v) return null;
        if (v.TryGetValue<int>(out var i)) return i;
        if (v.TryGetValue<long>(out var l)) return (int)l;
        if (v.TryGetValue<string>(out var s) && int.TryParse(s, out var p)) return p;
        return null;
    }

    private static decimal? Dec(JsonNode? n)
    {
        if (n is not JsonValue v) return null;
        if (v.TryGetValue<decimal>(out var d)) return d;
        if (v.TryGetValue<long>(out var l)) return l;
        if (v.TryGetValue<double>(out var x)) return (decimal)x;
        if (v.TryGetValue<string>(out var s) && decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var p)) return p;
        return null;
    }

    private static bool? Bool(JsonNode? n) =>
        n is JsonValue v && v.TryGetValue<bool>(out var b) ? b : null;

    private static DateTimeOffset? Time(JsonNode? n)
    {
        var s = Str(n);
        if (s is null) return null;
        // ATG skickar svensk lokal tid utan zon, t.ex. "2026-12-12T16:20:00".
        if (DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var t))
            return HasOffset(s) ? t : ToSwedish(DateTime.Parse(s, CultureInfo.InvariantCulture));
        return null;
    }

    private static bool HasOffset(string s) =>
        s.EndsWith('Z') || (s.Length > 6 && (s[^6] == '+' || s[^6] == '-'));

    private static DateTimeOffset ToSwedish(DateTime local)
    {
        var tz = SwedishTimeZone();
        var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        return new DateTimeOffset(unspecified, tz.GetUtcOffset(unspecified));
    }

    private static TimeZoneInfo? _sweden;
    internal static TimeZoneInfo SwedishTimeZone()
    {
        if (_sweden is not null) return _sweden;
        foreach (var id in new[] { "Europe/Stockholm", "W. Europe Standard Time" })
        {
            try { return _sweden = TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }
        return _sweden = TimeZoneInfo.Local;
    }
}
