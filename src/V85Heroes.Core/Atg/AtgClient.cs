using System.Net.Http.Headers;
using V85Heroes.Core.Models;

namespace V85Heroes.Core.Atg;

/// <summary>Hämtar omgångar och resultat från ATG.</summary>
public sealed class AtgClient : IDisposable
{
    public const string BaseUrl = "https://www.atg.se/services/racinginfo/v1/api/";

    private readonly HttpClient _http;
    private readonly bool _ownsClient;

    public AtgClient(HttpClient? http = null)
    {
        _ownsClient = http is null;
        _http = http ?? new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        if (_http.BaseAddress is null) _http.BaseAddress = new Uri(BaseUrl);
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("V85Heroes/1.0");
    }

    /// <summary>Kommande och nyligen avgjorda omgångar för en spelform (t.ex. "V75").</summary>
    public async Task<List<GameSummary>> GetGamesAsync(string gameType, CancellationToken ct = default)
    {
        var json = await _http.GetStringAsync("products/" + Uri.EscapeDataString(gameType), ct).ConfigureAwait(false);
        return AtgParser.ParseProduct(json);
    }

    /// <summary>En omgång med lopp, hästar, vinnare och utdelning.</summary>
    public async Task<Game> GetGameAsync(string gameId, CancellationToken ct = default)
    {
        var json = await _http.GetStringAsync("games/" + Uri.EscapeDataString(gameId), ct).ConfigureAwait(false);
        return AtgParser.ParseGame(json);
    }

    public void Dispose()
    {
        if (_ownsClient) _http.Dispose();
    }
}
