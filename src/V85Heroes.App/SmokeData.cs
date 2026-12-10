using V85Heroes.Core.Models;

namespace V85Heroes.App;

/// <summary>Exempeldata för --smoke-test, så att alla vyer visas med innehåll.</summary>
internal static class SmokeData
{
    public static Task SeedAsync()
    {
        var store = AppServices.Store;
        var people = new[]
        {
            new Participant { Name = "Anna", Color = "#F59E0B", Email = "anna@example.com" },
            new Participant { Name = "Bosse", Color = "#38BDF8" },
            new Participant { Name = "Cissi", Color = "#A78BFA", Active = false },
        };
        store.SaveParticipants(people);

        var now = DateTimeOffset.Now;
        var done = CreateGame("V85_2026-11-21_7_5", GameTypes.V85, 8, now.AddDays(-19), decided: 8);
        done.Payouts = new() { [8] = 142_962m, [7] = 1_063m, [6] = 32m, [5] = 7m };
        var live = CreateGame($"V75_{now:yyyy-MM-dd}_33_5", GameTypes.V75, 7, now.AddMinutes(-50), decided: 3);
        foreach (var g in new[] { done, live })
        {
            store.SaveGame(g);
            var coupons = people.Select((p, i) =>
            {
                var c = Coupon.CreateFor(g, p.Id, GameTypes.DefaultRowPrice(g.GameType));
                for (var leg = 0; leg < g.LegCount; leg++)
                    c.Legs[leg].AddRange(Enumerable.Range(1 + i, 1 + (leg + i) % 3));
                return c;
            });
            store.SaveCoupons(g.Id, coupons);
        }
        return Task.CompletedTask;
    }

    private static Game CreateGame(string id, string type, int legs, DateTimeOffset firstStart, int decided)
    {
        var game = new Game
        {
            Id = id,
            GameType = type,
            Date = DateOnly.FromDateTime(firstStart.Date),
            TrackName = "Solvalla",
            StartTime = firstStart,
            Status = decided == legs ? "results" : "ongoing",
            FetchedAt = DateTimeOffset.Now,
        };
        for (var i = 0; i < legs; i++)
        {
            var leg = new Leg
            {
                Number = i + 1,
                RaceNumber = i + 5,
                Name = $"Lopp {i + 5}",
                StartTime = firstStart.AddMinutes(22 * i),
                Status = i < decided ? "results" : "upcoming",
            };
            for (var n = 1; n <= 12; n++)
                leg.Starters.Add(new Starter
                {
                    Number = n,
                    HorseName = $"Häst {n}",
                    Driver = $"Kusk {n}",
                    Scratched = n == 11,
                    BetDistribution = 100.0 / 12,
                });
            if (i < decided) leg.Winners.Add(1 + i % 4);
            game.Legs.Add(leg);
        }
        return game;
    }
}
