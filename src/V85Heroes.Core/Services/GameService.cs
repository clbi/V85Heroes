using V85Heroes.Core.Atg;
using V85Heroes.Core.Models;
using V85Heroes.Core.Storage;

namespace V85Heroes.Core.Services;

/// <summary>
/// Håller omgångarna uppdaterade: hämtar listan från ATG vid start, laddar ner detaljer
/// för kommande omgångar och för alla omgångar med rader som saknar slutresultat,
/// och avgör när det är dags att uppdatera varje minut.
/// </summary>
public sealed class GameService
{
    /// <summary>Uppdatera så här långt innan första loppet.</summary>
    public static readonly TimeSpan PollLead = TimeSpan.FromMinutes(15);
    /// <summary>Sluta uppdatera så här långt efter sista loppets starttid om resultat ändå saknas.</summary>
    public static readonly TimeSpan PollTail = TimeSpan.FromHours(3);

    private readonly DataStore _store;
    private readonly Func<string, CancellationToken, Task<List<GameSummary>>> _fetchList;
    private readonly Func<string, CancellationToken, Task<Game>> _fetchGame;
    private readonly Func<DateTimeOffset> _now;

    public GameService(DataStore store, AtgClient atg, Func<DateTimeOffset>? now = null)
        : this(store, atg.GetGamesAsync, atg.GetGameAsync, now) { }

    public GameService(
        DataStore store,
        Func<string, CancellationToken, Task<List<GameSummary>>> fetchList,
        Func<string, CancellationToken, Task<Game>> fetchGame,
        Func<DateTimeOffset>? now = null)
    {
        _store = store;
        _fetchList = fetchList;
        _fetchGame = fetchGame;
        _now = now ?? (() => DateTimeOffset.Now);
    }

    /// <summary>Senaste listan med omgångar från ATG (tom tills första hämtningen lyckats).</summary>
    public IReadOnlyList<GameSummary> Summaries { get; private set; } = Array.Empty<GameSummary>();

    /// <summary>Senaste felet vid hämtning, eller null.</summary>
    public string? LastError { get; private set; }

    public DateTimeOffset? LastSync { get; private set; }

    /// <summary>
    /// Full uppdatering vid start: listan per spelform, kommande omgångar, och omgångar med
    /// rader som saknar resultat. Fel loggas i <see cref="LastError"/>; cachade data finns kvar.
    /// </summary>
    public async Task<SyncResult> SyncAsync(IEnumerable<string> gameTypes, CancellationToken ct = default)
    {
        var errors = new List<string>();
        var summaries = new List<GameSummary>();
        foreach (var type in gameTypes)
        {
            try { summaries.AddRange(await _fetchList(type, ct).ConfigureAwait(false)); }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                errors.Add($"{type}: {ex.Message}");
            }
        }
        if (summaries.Count > 0) Summaries = summaries.OrderBy(s => s.Date).ToList();

        var toFetch = new HashSet<string>(Summaries.Where(s => s.Upcoming).Select(s => s.Id));
        foreach (var id in _store.GameIdsWithCoupons())
        {
            var cached = _store.LoadGame(id);
            if (cached is null || !cached.IsComplete) toFetch.Add(id);
        }
        // Senast avgjorda omgången per spelform, så att översikten har något att visa.
        foreach (var latest in Summaries.Where(s => !s.Upcoming).GroupBy(s => s.GameType).Select(g => g.MaxBy(s => s.Date)!))
        {
            var cached = _store.LoadGame(latest.Id);
            if (cached is null || !cached.IsComplete) toFetch.Add(latest.Id);
        }

        var updated = new List<Game>();
        foreach (var id in toFetch)
        {
            var game = await RefreshGameAsync(id, errors, ct).ConfigureAwait(false);
            if (game is not null) updated.Add(game);
        }

        LastError = errors.Count == 0 ? null : string.Join("\n", errors);
        LastSync = _now();
        return new SyncResult(updated, errors);
    }

    /// <summary>Hämtar en omgång på nytt och sparar den.</summary>
    public async Task<Game?> RefreshGameAsync(string gameId, List<string>? errors = null, CancellationToken ct = default)
    {
        try
        {
            var game = await _fetchGame(gameId, ct).ConfigureAwait(false);
            game.FetchedAt = _now();
            _store.SaveGame(game);
            return game;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            var msg = $"{gameId}: {ex.Message}";
            errors?.Add(msg);
            LastError = msg;
            return null;
        }
    }

    /// <summary>Uppdaterar alla omgångar som pågår just nu. Anropas varje minut.</summary>
    public async Task<List<Game>> PollLiveAsync(CancellationToken ct = default)
    {
        var updated = new List<Game>();
        foreach (var game in LiveGames())
        {
            var fresh = await RefreshGameAsync(game.Id, null, ct).ConfigureAwait(false);
            if (fresh is not null) updated.Add(fresh);
        }
        if (updated.Count > 0) LastSync = _now();
        return updated;
    }

    /// <summary>Cachade omgångar som pågår och bör uppdateras.</summary>
    public List<Game> LiveGames() =>
        KnownGames().Where(g => ShouldPoll(g, _now())).ToList();

    /// <summary>Alla omgångar vi känner till: cache plus ATG:s lista.</summary>
    public List<Game> KnownGames() => _store.LoadAllGames();

    /// <summary>
    /// Den omgång som är mest intressant just nu: pågående, annars nästa kommande,
    /// annars den senast avgjorda.
    /// </summary>
    public Game? CurrentGame()
    {
        var now = _now();
        var games = KnownGames();
        return games.Where(g => ShouldPoll(g, now)).MinBy(g => g.FirstStart)
            ?? games.Where(g => !g.IsComplete && g.FirstStart > now).MinBy(g => g.FirstStart)
            ?? games.Where(g => g.IsComplete || g.FirstStart <= now).MaxBy(g => g.FirstStart ?? DateTimeOffset.MinValue);
    }

    /// <summary>True från 15 minuter före första loppet tills resultatet är klart.</summary>
    public static bool ShouldPoll(Game game, DateTimeOffset now)
    {
        if (game.IsComplete) return false;
        var first = game.FirstStart;
        var last = game.LastStart;
        if (first is null || last is null) return false;
        return now >= first.Value - PollLead && now <= last.Value + PollTail;
    }
}

public sealed record SyncResult(IReadOnlyList<Game> Updated, IReadOnlyList<string> Errors);
