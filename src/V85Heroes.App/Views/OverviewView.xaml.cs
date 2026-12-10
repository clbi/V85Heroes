using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using V85Heroes.Core.Calculation;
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
            var board = Leaderboard.Build(game, AppServices.Store.LoadCoupons(game.Id), AppServices.Store.LoadParticipants());
            RenderBoard(game, board);
            LegsList.ItemsSource = game.Legs.Select((l, i) => new
            {
                Hitters = l.IsDecided && board.Count > 0
                    ? $"{board.Count(b => b.LegHits[i] == true)} av {board.Count} hade vinnaren"
                    : "",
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

    private void RenderBoard(Game game, List<LeaderboardEntry> board)
    {
        NoCouponsText.Visibility = board.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        var good = (Brush)FindResource("GoodBrush");
        var bad = (Brush)FindResource("BadBrush");
        var muted = (Brush)FindResource("MutedBrush");
        var text = (Brush)FindResource("TextBrush");
        var accent = (Brush)FindResource("AccentBrush");
        var pending = new SolidColorBrush(Color.FromRgb(0x47, 0x55, 0x69));

        BoardList.ItemsSource = board.Select((b, i) => new
        {
            Rank = (i + 1).ToString(),
            Name = b.Participant.Name,
            Brush = ParticipantsView.BrushFrom(b.Participant.Color),
            Stake = $"{b.Rows:N0} rader · {Formatting.Kr(b.Cost)}",
            CorrectText = b.DecidedLegs == 0 ? "–" : $"{b.Correct} rätt",
            CorrectBrush = b.DecidedLegs > 0 && b.StillPerfect ? good : text,
            Legs = b.LegHits.Select((hit, leg) => new
            {
                Text = (leg + 1).ToString(),
                Brush = hit switch { true => good, false => bad, null => pending },
                Tip = hit switch { true => "Rätt", false => "Fel", null => "Ej avgjord" },
            }).ToList(),
            WinText = b.IsFinal ? Formatting.Kr(b.Winnings) : b.DecidedLegs == b.LegCount ? "väntar på utdelning" : b.StillPerfect && b.DecidedLegs > 0 ? "alla rätt hittills!" : "",
            WinBrush = b.IsFinal && b.Winnings > 0 ? accent : b.StillPerfect ? good : muted,
            NetText = b.IsFinal ? "Netto " + (b.Net >= 0 ? "+" : "") + Formatting.Kr(b.Net) : "",
        }).ToList();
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
