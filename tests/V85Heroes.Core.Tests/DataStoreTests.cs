using V85Heroes.Core.Models;
using V85Heroes.Core.Storage;

namespace V85Heroes.Core.Tests;

public sealed class DataStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "v85heroes-tests-" + Guid.NewGuid());

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Round_trips_participants_settings_games_and_coupons()
    {
        var store = new DataStore(_dir);
        var anna = new Participant { Name = "Anna", Color = "#FF0000", Email = "anna@example.com" };
        store.SaveParticipants(new[] { anna });

        var settings = new Settings { GroupName = "Gänget" };
        settings.RowPrices["V75"] = 0.6m;
        store.SaveSettings(settings);

        var game = TestData.V85Jagersro();
        store.SaveGame(game);

        var coupon = Coupon.CreateFor(game, anna.Id, 0.5m);
        coupon.Legs[0].AddRange(new[] { 7, 2 });
        store.SaveCoupons(game.Id, new[] { coupon });

        var reopened = new DataStore(_dir);
        Assert.Equal("Anna", Assert.Single(reopened.LoadParticipants()).Name);
        Assert.Equal("Gänget", reopened.LoadSettings().GroupName);
        Assert.Equal(0.6m, reopened.LoadSettings().RowPriceFor("V75"));

        var loadedGame = reopened.LoadGame(game.Id)!;
        Assert.Equal(game.Payouts[8], loadedGame.Payouts[8]);
        Assert.Equal(game.Date, loadedGame.Date);
        Assert.True(loadedGame.IsComplete);

        var loadedCoupon = Assert.Single(reopened.LoadCoupons(game.Id));
        Assert.Equal(new[] { 7, 2 }, loadedCoupon.Legs[0]);
        Assert.Equal(new[] { game.Id }, reopened.GameIdsWithCoupons());
        Assert.Empty(Directory.GetFiles(_dir, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public void Missing_files_give_defaults()
    {
        var store = new DataStore(_dir);
        Assert.Empty(store.LoadParticipants());
        Assert.Equal(0.60m, store.LoadSettings().RowPriceFor("V75"));
        Assert.Equal(0.50m, store.LoadSettings().RowPriceFor("V85"));
        Assert.Null(store.LoadGame("V75_2026-01-01_1_1"));
    }

    [Fact]
    public void Corrupt_file_is_kept_aside_and_defaults_used()
    {
        var store = new DataStore(_dir);
        File.WriteAllText(Path.Combine(_dir, "participants.json"), "{ trasig");
        Assert.Empty(store.LoadParticipants());
        Assert.Single(Directory.GetFiles(_dir, "participants.json.corrupt-*"));
    }

    [Fact]
    public void Saving_no_coupons_removes_the_file()
    {
        var store = new DataStore(_dir);
        var c = new Coupon { GameId = "V75_2026-12-12_33_5" };
        store.SaveCoupons(c.GameId, new[] { c });
        store.SaveCoupons(c.GameId, Array.Empty<Coupon>());
        Assert.Empty(store.LoadAllCoupons());
    }
}
