using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using V85Heroes.App.Views;

namespace V85Heroes.App;

public partial class MainWindow : Window
{
    private readonly Dictionary<string, Func<FrameworkElement>> _pages = new()
    {
        ["overview"] = () => new OverviewView(),
        ["game"] = () => new PlaceholderView("Omgång", "Här visas avdelningar, hästar och resultat. Kommer i nästa version."),
        ["coupon"] = () => new PlaceholderView("Lägg in rad", "Här lägger deltagarna in sina rader. Kommer i nästa version."),
        ["participants"] = () => new PlaceholderView("Deltagare", "Här lägger du till travkompisarna. Kommer i nästa version."),
        ["stats"] = () => new PlaceholderView("Statistik", "Månads- och årsstatistik med grafer. Kommer i en senare version."),
        ["settings"] = () => new SettingsView(),
    };

    private readonly DispatcherTimer _pollTimer = new() { Interval = TimeSpan.FromSeconds(60) };
    private bool _syncing;

    public MainWindow()
    {
        InitializeComponent();
        VersionText.Text = "Version " + typeof(MainWindow).Assembly.GetName().Version?.ToString(3);
        GroupNameText.Text = AppServices.Settings.GroupName;
        AppServices.DataChanged += (_, _) => GroupNameText.Text = AppServices.Settings.GroupName;
        _pollTimer.Tick += async (_, _) => await PollAsync();
        Loaded += OnLoaded;
        Navigate("overview");
    }

    public string CurrentPage { get; private set; } = "";

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (App.SmokeTest)
        {
            await RunSmokeTestAsync();
            return;
        }
        await SyncAsync();
        _pollTimer.Start();
    }

    /// <summary>Hämtar allt från ATG. Anropas vid start och från "Uppdatera nu".</summary>
    public async Task SyncAsync()
    {
        if (_syncing) return;
        _syncing = true;
        StatusText.Text = "Hämtar omgångar och resultat från ATG …";
        try
        {
            var result = await AppServices.Games.SyncAsync(AppServices.Settings.GameTypes);
            StatusText.Text = result.Errors.Count == 0
                ? $"Uppdaterad {DateTime.Now:HH:mm} · {result.Updated.Count} omgångar hämtade"
                : $"Kunde inte nå ATG helt ({result.Errors.Count} fel). Visar sparade data. {result.Errors[0]}";
        }
        finally
        {
            _syncing = false;
            UpdateLiveText();
            AppServices.NotifyDataChanged();
        }
    }

    private async Task PollAsync()
    {
        UpdateLiveText();
        if (_syncing || !AppServices.Settings.PollingEnabled) return;
        if (AppServices.Games.LiveGames().Count == 0) return;
        _syncing = true;
        try
        {
            var updated = await AppServices.Games.PollLiveAsync();
            if (updated.Count > 0)
            {
                StatusText.Text = $"Liveuppdaterad {DateTime.Now:HH:mm:ss}";
                AppServices.NotifyDataChanged();
            }
            else if (AppServices.Games.LastError is { } err)
            {
                StatusText.Text = "Kunde inte hämta resultat: " + err;
            }
        }
        catch (HttpRequestException ex)
        {
            StatusText.Text = "Kunde inte hämta resultat: " + ex.Message;
        }
        finally
        {
            _syncing = false;
            UpdateLiveText();
        }
    }

    private void UpdateLiveText()
    {
        var live = AppServices.Games.LiveGames();
        LiveText.Text = live.Count > 0 && AppServices.Settings.PollingEnabled
            ? "● LIVE – uppdateras varje minut"
            : "";
        LiveText.Foreground = (System.Windows.Media.Brush)FindResource("GoodBrush");
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: string page } && IsInitialized) Navigate(page);
    }

    public void Navigate(string page)
    {
        if (!_pages.TryGetValue(page, out var factory)) return;
        CurrentPage = page;
        PageHost.Content = factory();
        foreach (var rb in NavPanel.Children.OfType<RadioButton>())
            if ((string)rb.Tag == page && rb.IsChecked != true) rb.IsChecked = true;
    }

    /// <summary>
    /// Används av CI: visar varje sida med tomma och med exempeldata, så att fel
    /// i XAML eller bindningar upptäcks innan en release byggs.
    /// </summary>
    private async Task RunSmokeTestAsync()
    {
        try
        {
            await SmokeData.SeedAsync();
            AppServices.NotifyDataChanged();
            foreach (var page in _pages.Keys.ToList())
            {
                Navigate(page);
                await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
                UpdateLayout();
                Console.WriteLine($"OK: {page}");
            }
            Console.WriteLine("Smoke test OK");
            Application.Current.Shutdown(0);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            Application.Current.Shutdown(1);
        }
    }
}
