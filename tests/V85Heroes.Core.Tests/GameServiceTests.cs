using V85Heroes.Core.Atg;
using V85Heroes.Core.Models;
using V85Heroes.Core.Services;
using V85Heroes.Core.Storage;

namespace V85Heroes.Core.Tests;

public sealed class GameServiceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "v85heroes-gs-" + Guid.NewGuid());

    public void Dispose()
    {
        if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Polls_only_around_an_unfinished_game()
    {
        var game = TestData.V75Upcoming();
        var first = game.FirstStart!.Value;

        Assert.False(GameService.ShouldPoll(game, first.AddMinutes(-30)));
        Assert.True(GameService.ShouldPoll(game, first.AddMinutes(-10)));
        Assert.True(GameService.ShouldPoll(game, game.LastStart!.Value.AddMinutes(20)));
        Assert.False(GameService.ShouldPoll(game, game.LastStart!.Value.AddHours(4)));
        Assert.False(GameService.ShouldPoll(TestData.V85Jagersro(), TestData.V85Jagersro().FirstStart!.Value));
    }

    [Fact]
    public async Task Sync_fetches_upcoming_latest_and_games_with_coupons_and_survives_errors()
    {
        var store = new DataStore(_dir);
        var withCoupon = "V85_2026-11-21_7_5";
        store.SaveCoupons(withCoupon, new[] { new Coupon { GameId = withCoupon } });

        var fetched = new List<string>();
        var service = new GameService(
            store,
            (type, _) => type == "V75"
                ? Task.FromResult(AtgParser.ParseProduct(TestData.Read("products_V75.json")))
                : throw new HttpRequestException("ATG svarar inte"),
            (id, _) =>
            {
                fetched.Add(id);
                return Task.FromResult(AtgParser.ParseGame(TestData.Read(id + ".json")));
            },
            () => new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.FromHours(1)));

        var result = await service.SyncAsync(new[] { "V75", "V85" });

        Assert.Contains("V75_2026-12-12_33_5", fetched);
        Assert.Contains("V75_2026-12-05_6_5", fetched);
        Assert.Contains(withCoupon, fetched);
        Assert.Single(result.Errors);
        Assert.Contains("ATG svarar inte", service.LastError);
        Assert.NotNull(store.LoadGame("V75_2026-12-12_33_5"));
        Assert.Equal("V75_2026-12-12_33_5", service.CurrentGame()!.Id);
    }
}
