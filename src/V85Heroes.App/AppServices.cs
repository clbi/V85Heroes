using V85Heroes.Core.Atg;
using V85Heroes.Core.Models;
using V85Heroes.Core.Services;
using V85Heroes.Core.Storage;

namespace V85Heroes.App;

/// <summary>Delade tjänster för hela appen.</summary>
public static class AppServices
{
    private static DataStore? _store;
    private static GameService? _games;

    public static bool IsInitialized => _store is not null;
    public static DataStore Store => _store ?? throw new InvalidOperationException("Appen är inte startad.");
    public static GameService Games => _games ?? throw new InvalidOperationException("Appen är inte startad.");
    public static Settings Settings { get; private set; } = new();

    /// <summary>Utlöses när omgångar har hämtats eller data ändrats, så att vyer kan uppdateras.</summary>
    public static event EventHandler? DataChanged;

    public static void Initialize(string? dataDir = null)
    {
        _store = dataDir is null ? DataStore.CreateDefault() : new DataStore(dataDir);
        Settings = _store.LoadSettings();
        _games = new GameService(_store, new AtgClient());
    }

    public static void SaveSettings()
    {
        Store.SaveSettings(Settings);
        NotifyDataChanged();
    }

    public static void NotifyDataChanged() => DataChanged?.Invoke(null, EventArgs.Empty);
}
