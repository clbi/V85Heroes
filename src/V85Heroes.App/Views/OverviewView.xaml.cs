using System.Windows;
using System.Windows.Controls;
using V85Heroes.Core.Models;

namespace V85Heroes.App.Views;

public partial class OverviewView : UserControl
{
    public OverviewView()
    {
        InitializeComponent();
        Loaded += (_, _) => { AppServices.DataChanged += OnDataChanged; Render(); };
        Unloaded += (_, _) => AppServices.DataChanged -= OnDataChanged;
    }

    private void OnDataChanged(object? sender, EventArgs e) => Dispatcher.Invoke(Render);

    private void Render()
    {
        var game = AppServices.Games.CurrentGame();
        NoGameText.Visibility = game is null ? Visibility.Visible : Visibility.Collapsed;
        GameCard.Visibility = game is null ? Visibility.Collapsed : Visibility.Visible;
        if (game is not null)
        {
            GameTitle.Text = Formatting.GameTitle(game);
            GameStatus.Text = Formatting.GameStatus(game, DateTimeOffset.Now);
            LegsList.ItemsSource = game.Legs.Select(l => new
            {
                Leg = $"Avd {l.Number}",
                Race = $"Lopp {l.RaceNumber}",
                Time = Formatting.Time(l.StartTime),
                Winner = l.IsDecided ? "Vinnare: " + string.Join(", ", l.Winners.Select(w => WinnerName(l, w))) : "–",
            }).ToList();
        }

        var summaries = AppServices.Games.Summaries
            .OrderByDescending(s => s.Upcoming).ThenByDescending(s => s.Date)
            .Select(s => $"{(s.Upcoming ? "Kommande" : "Avgjord")}: {s.GameType} {s.Date.ToString("dddd d MMMM", Formatting.Sv)} · {s.TrackName}")
            .ToList();
        NoUpcomingText.Visibility = summaries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        UpcomingList.ItemsSource = summaries;
    }

    private static string WinnerName(Leg leg, int number)
    {
        var horse = leg.Starters.FirstOrDefault(s => s.Number == number)?.HorseName;
        return string.IsNullOrEmpty(horse) ? number.ToString() : $"{number} {horse}";
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is MainWindow main) await main.SyncAsync();
    }
}
