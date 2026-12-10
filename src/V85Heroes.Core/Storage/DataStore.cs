using System.Text.Json;
using System.Text.Json.Serialization;
using V85Heroes.Core.Models;

namespace V85Heroes.Core.Storage;

/// <summary>
/// Lagrar all data som JSON-filer i en mapp (normalt "data" bredvid exe-filen).
/// Varje skrivning går till en temporär fil som sedan byter namn, så att en krasch
/// aldrig lämnar en halvskriven fil.
/// </summary>
public sealed class DataStore
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly object _lock = new();

    public DataStore(string root)
    {
        Root = Path.GetFullPath(root);
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(GamesDir);
        Directory.CreateDirectory(CouponsDir);
    }

    /// <summary>Standardmappen: "data" bredvid programmet.</summary>
    public static DataStore CreateDefault() => new(Path.Combine(AppContext.BaseDirectory, "data"));

    public string Root { get; }
    public string GamesDir => Path.Combine(Root, "games");
    public string CouponsDir => Path.Combine(Root, "coupons");
    public string ExportsDir => Path.Combine(Root, "exports");
    private string ParticipantsFile => Path.Combine(Root, "participants.json");
    private string SettingsFile => Path.Combine(Root, "settings.json");

    // ---- Deltagare ----
    public List<Participant> LoadParticipants() => Read<List<Participant>>(ParticipantsFile) ?? new();
    public void SaveParticipants(IEnumerable<Participant> participants) => Write(ParticipantsFile, participants.ToList());

    // ---- Inställningar ----
    public Settings LoadSettings() => Read<Settings>(SettingsFile) ?? new Settings();
    public void SaveSettings(Settings settings) => Write(SettingsFile, settings);

    // ---- Omgångar (cache från ATG) ----
    public Game? LoadGame(string gameId) => Read<Game>(Path.Combine(GamesDir, SafeName(gameId) + ".json"));
    public void SaveGame(Game game) => Write(Path.Combine(GamesDir, SafeName(game.Id) + ".json"), game);

    public List<Game> LoadAllGames() =>
        Directory.EnumerateFiles(GamesDir, "*.json")
            .Select(f => Read<Game>(f))
            .Where(g => g is not null)
            .Select(g => g!)
            .OrderBy(g => g.Date)
            .ToList();

    // ---- Rader, en fil per omgång ----
    public List<Coupon> LoadCoupons(string gameId) =>
        Read<List<Coupon>>(Path.Combine(CouponsDir, SafeName(gameId) + ".json")) ?? new();

    public void SaveCoupons(string gameId, IEnumerable<Coupon> coupons)
    {
        var list = coupons.ToList();
        var path = Path.Combine(CouponsDir, SafeName(gameId) + ".json");
        if (list.Count == 0)
        {
            lock (_lock) { if (File.Exists(path)) File.Delete(path); }
            return;
        }
        Write(path, list);
    }

    public List<Coupon> LoadAllCoupons() =>
        Directory.EnumerateFiles(CouponsDir, "*.json")
            .SelectMany(f => Read<List<Coupon>>(f) ?? new())
            .ToList();

    /// <summary>Id för alla omgångar som har minst en rad.</summary>
    public List<string> GameIdsWithCoupons() =>
        LoadAllCoupons().Select(c => c.GameId).Distinct().ToList();

    // ---- Hjälpare ----
    internal static string SafeName(string id)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return new string(id.Select(c => invalid.Contains(c) || c is ':' or '/' or '\\' ? '_' : c).ToArray());
    }

    private T? Read<T>(string path) where T : class
    {
        lock (_lock)
        {
            if (!File.Exists(path)) return null;
            try
            {
                using var stream = File.OpenRead(path);
                return JsonSerializer.Deserialize<T>(stream, JsonOptions);
            }
            catch (JsonException)
            {
                // Spara undan en trasig fil så att den inte skrivs över och kan räddas manuellt.
                var backup = path + ".corrupt-" + DateTime.Now.ToString("yyyyMMddHHmmss");
                try { File.Copy(path, backup, overwrite: true); } catch (IOException) { }
                return null;
            }
        }
    }

    private void Write<T>(string path, T value)
    {
        lock (_lock)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temp = path + ".tmp";
            using (var stream = File.Create(temp))
            {
                JsonSerializer.Serialize(stream, value, JsonOptions);
            }
            File.Move(temp, path, overwrite: true);
        }
    }
}
