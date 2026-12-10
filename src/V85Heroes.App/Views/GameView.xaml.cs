using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using V85Heroes.Core.Models;

namespace V85Heroes.App.Views;

public partial class GameView : UserControl
{
    private bool _loading;

    public GameView()
    {
        InitializeComponent();
        Loaded += (_, _) => { AppServices.DataChanged += OnDataChanged; LoadGames(); };
        Unloaded += (_, _) => AppServices.DataChanged -= OnDataChanged;
    }

    private void OnDataChanged(object? sender, EventArgs e) => Dispatcher.Invoke(LoadGames);

    private void LoadGames()
    {
        _loading = true;
        var selectedId = (GamePicker.SelectedItem as GameItem)?.Game.Id ?? AppServices.Games.CurrentGame()?.Id;
        var items = AppServices.Games.KnownGames()
            .OrderByDescending(g => g.Date)
            .Select(g => new GameItem(g))
            .ToList();
        GamePicker.ItemsSource = items;
        GamePicker.SelectedItem = items.FirstOrDefault(i => i.Game.Id == selectedId) ?? items.FirstOrDefault();
        _loading = false;
        Render();
    }

    private void GamePicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading) Render();
    }

    private void Render()
    {
        var game = (GamePicker.SelectedItem as GameItem)?.Game;
        EmptyText.Visibility = game is null ? Visibility.Visible : Visibility.Collapsed;
        if (game is null)
        {
            LegsList.ItemsSource = null;
            StatusText.Text = PayoutText.Text = "";
            return;
        }

        StatusText.Text = Formatting.GameStatus(game, DateTimeOffset.Now);
        PayoutText.Text = game.Payouts.Count == 0
            ? $"Radpris {Formatting.Kr(AppServices.Settings.RowPriceFor(game.GameType))} · senast hämtad {game.FetchedAt.ToLocalTime():d MMM HH:mm}"
            : "Utdelning: " + string.Join(" · ", game.Payouts.OrderByDescending(p => p.Key).Select(p => $"{p.Key} rätt {Formatting.Kr(p.Value)}"));

        var good = (Brush)FindResource("GoodBrush");
        var bad = (Brush)FindResource("BadBrush");
        LegsList.ItemsSource = game.Legs.Select(l => new
        {
            Title = $"Avdelning {l.Number}",
            Subtitle = string.Join(" · ", new[] { $"Lopp {l.RaceNumber}", Formatting.Time(l.StartTime), l.Name }.Where(s => !string.IsNullOrWhiteSpace(s))),
            Winner = l.IsDecided ? "Vinnare: " + string.Join(", ", l.Winners) : "",
            Starters = l.Starters.Select(s => new
            {
                s.Number,
                Horse = s.HorseName,
                s.Driver,
                Percent = s.BetDistribution is { } d ? $"{d:0.#} %" : "",
                Note = s.Scratched ? "Struken" : l.Winners.Contains(s.Number) ? "🏆 Vinnare" : "",
                NoteBrush = s.Scratched ? bad : good,
                Opacity = s.Scratched ? 0.5 : 1.0,
            }).ToList(),
        }).ToList();
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        if (GamePicker.SelectedItem is not GameItem item) return;
        StatusText.Text = "Hämtar …";
        await AppServices.Games.RefreshGameAsync(item.Game.Id);
        AppServices.NotifyDataChanged();
    }

    public sealed class GameItem
    {
        public GameItem(Game game) => Game = game;
        public Game Game { get; }
        public override string ToString() =>
            $"{Game.GameType} · {Game.Date.ToString("ddd d MMM yyyy", Formatting.Sv)} · {Game.TrackName}" + (Game.IsComplete ? "" : "  (ej avgjord)");
    }
}
