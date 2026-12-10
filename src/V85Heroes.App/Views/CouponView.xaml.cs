using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using V85Heroes.Core.Calculation;
using V85Heroes.Core.Models;

namespace V85Heroes.App.Views;

public partial class CouponView : UserControl
{
    private List<LegChoice> _legs = new();
    private Coupon? _editing;
    private bool _loading;

    public CouponView()
    {
        InitializeComponent();
        Loaded += (_, _) => Load();
    }

    private Game? SelectedGame => (GamePicker.SelectedItem as GameView.GameItem)?.Game;

    private void Load()
    {
        _loading = true;
        var people = AppServices.Store.LoadParticipants().Where(p => p.Active).OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        ParticipantPicker.ItemsSource = people;
        if (ParticipantPicker.SelectedIndex < 0 && people.Count > 0) ParticipantPicker.SelectedIndex = 0;

        // Kommande och pågående omgångar först, sedan avgjorda (för att kunna efterregistrera).
        var now = DateTimeOffset.Now;
        var games = AppServices.Games.KnownGames()
            .OrderBy(g => g.IsComplete)
            .ThenBy(g => g.IsComplete ? -g.Date.DayNumber : g.Date.DayNumber)
            .Select(g => new GameView.GameItem(g))
            .ToList();
        GamePicker.ItemsSource = games;
        var current = AppServices.Games.CurrentGame();
        GamePicker.SelectedItem = games.FirstOrDefault(g => g.Game.Id == current?.Id) ?? games.FirstOrDefault();
        _loading = false;

        var missing = new List<string>();
        if (people.Count == 0) missing.Add("Lägg till minst en deltagare under Deltagare.");
        if (games.Count == 0) missing.Add("Inga omgångar hämtade ännu. Gå till Översikt och tryck Uppdatera nu.");
        EmptyText.Text = string.Join("\n", missing);
        EmptyText.Visibility = missing.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        Editor.Visibility = games.Count > 0 && people.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        StartNew();
    }

    private void GamePicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading) StartNew();
    }

    private void StartNew()
    {
        _editing = null;
        EditTitle.Text = "Ny rad";
        SaveButton.Content = "Spara rad";
        CommentBox.Text = "";
        ManualBox.Text = "";
        UnlockCheck.IsChecked = false;
        BuildLegs(null);
        RenderCoupons();
    }

    private void BuildLegs(Coupon? coupon)
    {
        var game = SelectedGame;
        if (game is null) { LegsList.ItemsSource = null; return; }
        _legs = game.Legs.Select((leg, i) =>
        {
            var choice = new LegChoice($"Avd {leg.Number}");
            foreach (var s in leg.Starters)
            {
                var horse = new HorseChoice(s.Number, !s.Scratched,
                    $"{s.Number} {s.HorseName}" + (string.IsNullOrEmpty(s.Driver) ? "" : $" – {s.Driver}") +
                    (s.BetDistribution is { } d ? $" – {d:0.#} % spelad" : "") + (s.Scratched ? " – STRUKEN" : ""));
                horse.IsSelected = coupon is not null && i < coupon.Legs.Count && coupon.Legs[i].Contains(s.Number);
                horse.PropertyChanged += (_, _) => UpdateSummary();
                choice.Horses.Add(horse);
            }
            return choice;
        }).ToList();
        LegsList.ItemsSource = _legs;
        UpdateLock();
        UpdateSummary();
    }

    private void UpdateLock()
    {
        var game = SelectedGame;
        var started = game?.FirstStart is { } first && first <= DateTimeOffset.Now;
        LockedBanner.Visibility = started ? Visibility.Visible : Visibility.Collapsed;
        var locked = started && UnlockCheck.IsChecked != true;
        LegsList.IsEnabled = !locked;
        SaveButton.IsEnabled = !locked;
    }

    private void Unlock_Changed(object sender, RoutedEventArgs e) => UpdateLock();

    private void UpdateSummary()
    {
        var game = SelectedGame;
        if (game is null) return;
        var coupon = BuildCoupon(game, Guid.Empty);
        var rows = CouponCalculator.Rows(coupon);
        foreach (var leg in _legs) leg.Refresh();
        SummaryText.Text = rows == 0
            ? "Välj minst en häst i varje avdelning"
            : $"{rows:N0} rader × {Formatting.Kr(coupon.RowPrice)} = {Formatting.Kr(CouponCalculator.Cost(coupon))}";
    }

    private Coupon BuildCoupon(Game game, Guid participantId)
    {
        var rowPrice = _editing?.RowPrice ?? AppServices.Settings.RowPriceFor(game.GameType);
        var coupon = Coupon.CreateFor(game, participantId, rowPrice);
        for (var i = 0; i < _legs.Count && i < coupon.Legs.Count; i++)
            coupon.Legs[i].AddRange(_legs[i].Horses.Where(h => h.IsSelected).Select(h => h.Number).OrderBy(n => n));
        return coupon;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var game = SelectedGame;
        if (game is null) return;
        if (ParticipantPicker.SelectedItem is not Participant person) { MessageText.Text = "Välj deltagare."; return; }

        var coupon = BuildCoupon(game, person.Id);
        if (CouponCalculator.Rows(coupon) == 0) { MessageText.Text = "Välj minst en häst i varje avdelning."; return; }

        decimal? manual = null;
        if (!string.IsNullOrWhiteSpace(ManualBox.Text))
        {
            if (!decimal.TryParse(ManualBox.Text.Replace('.', ',').Replace(" ", ""), NumberStyles.Number, Formatting.Sv, out var m) || m < 0)
            {
                MessageText.Text = "Vinsten måste vara ett belopp.";
                return;
            }
            manual = m;
        }

        var coupons = AppServices.Store.LoadCoupons(game.Id);
        if (_editing is not null)
        {
            coupon.Id = _editing.Id;
            coupon.CreatedAt = _editing.CreatedAt;
            coupons.RemoveAll(c => c.Id == _editing.Id);
        }
        coupon.Comment = CommentBox.Text.Trim();
        coupon.ManualWinnings = manual;
        coupons.Add(coupon);
        AppServices.Store.SaveCoupons(game.Id, coupons);

        MessageText.Text = $"Sparad: {person.Name}, {CouponCalculator.Rows(coupon):N0} rader, {Formatting.Kr(CouponCalculator.Cost(coupon))}.";
        StartNew();
        AppServices.NotifyDataChanged();
    }

    private void New_Click(object sender, RoutedEventArgs e)
    {
        MessageText.Text = "";
        StartNew();
    }

    private void RenderCoupons()
    {
        var game = SelectedGame;
        if (game is null) { CouponsList.ItemsSource = null; return; }
        var people = AppServices.Store.LoadParticipants().ToDictionary(p => p.Id);
        var coupons = AppServices.Store.LoadCoupons(game.Id);
        var total = coupons.Sum(CouponCalculator.Cost);
        CouponsTitle.Text = coupons.Count == 0 ? "Rader på omgången" : $"Rader på omgången · totalt {Formatting.Kr(total)}";
        NoCouponsText.Visibility = coupons.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        CouponsList.ItemsSource = coupons
            .OrderBy(c => people.GetValueOrDefault(c.ParticipantId)?.Name ?? "?", StringComparer.CurrentCultureIgnoreCase)
            .Select(c =>
            {
                var p = people.GetValueOrDefault(c.ParticipantId);
                return new
                {
                    c.Id,
                    Name = p?.Name ?? "(borttagen deltagare)",
                    Brush = ParticipantsView.BrushFrom(p?.Color ?? "#94A3B8"),
                    Info = $"  {CouponCalculator.Rows(c):N0} rader · {Formatting.Kr(CouponCalculator.Cost(c))}" +
                           (string.IsNullOrWhiteSpace(c.Comment) ? "" : " · " + c.Comment),
                    Selection = FormatSelection(c),
                };
            })
            .ToList();
    }

    public static string FormatSelection(Coupon c) =>
        string.Join("  |  ", c.Legs.Select((l, i) => $"{i + 1}: {string.Join(",", l)}"));

    private void EditCoupon_Click(object sender, RoutedEventArgs e)
    {
        var game = SelectedGame;
        if (game is null || (sender as FrameworkElement)?.Tag is not Guid id) return;
        var coupon = AppServices.Store.LoadCoupons(game.Id).FirstOrDefault(c => c.Id == id);
        if (coupon is null) return;
        _editing = coupon;
        var people = ParticipantPicker.ItemsSource as List<Participant>;
        var person = people?.FirstOrDefault(p => p.Id == coupon.ParticipantId);
        if (person is null)
        {
            // Inaktiva deltagare finns inte i listan; lägg till tillfälligt.
            var p = AppServices.Store.LoadParticipants().FirstOrDefault(x => x.Id == coupon.ParticipantId);
            if (p is not null && people is not null) { people.Add(p); ParticipantPicker.Items.Refresh(); person = p; }
        }
        ParticipantPicker.SelectedItem = person;
        CommentBox.Text = coupon.Comment;
        ManualBox.Text = coupon.ManualWinnings?.ToString("0.##", Formatting.Sv) ?? "";
        EditTitle.Text = "Ändra rad";
        SaveButton.Content = "Spara ändringar";
        MessageText.Text = "";
        BuildLegs(coupon);
    }

    private void DeleteCoupon_Click(object sender, RoutedEventArgs e)
    {
        var game = SelectedGame;
        if (game is null || (sender as FrameworkElement)?.Tag is not Guid id) return;
        if (MessageBox.Show("Ta bort raden?", "V85 Heroes", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        var coupons = AppServices.Store.LoadCoupons(game.Id);
        coupons.RemoveAll(c => c.Id == id);
        AppServices.Store.SaveCoupons(game.Id, coupons);
        if (_editing?.Id == id) StartNew(); else RenderCoupons();
        AppServices.NotifyDataChanged();
    }

    private void AllHorses_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is LegChoice leg)
            foreach (var h in leg.Horses.Where(h => h.Enabled)) h.IsSelected = true;
    }

    private void ClearLeg_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is LegChoice leg)
            foreach (var h in leg.Horses) h.IsSelected = false;
    }

    public sealed class LegChoice : INotifyPropertyChanged
    {
        public LegChoice(string title) => Title = title;
        public string Title { get; }
        public List<HorseChoice> Horses { get; } = new();
        public string Count
        {
            get
            {
                var n = Horses.Count(h => h.IsSelected);
                return n == 0 ? "" : n == 1 ? "spik" : $"{n} hästar";
            }
        }
        public void Refresh() => PropertyChanged?.Invoke(this, new(nameof(Count)));
        public event PropertyChangedEventHandler? PropertyChanged;
    }

    public sealed class HorseChoice : INotifyPropertyChanged
    {
        private bool _isSelected;
        public HorseChoice(int number, bool enabled, string tooltip) { Number = number; Enabled = enabled; Tooltip = tooltip; }
        public int Number { get; }
        public bool Enabled { get; }
        public string Tooltip { get; }
        public bool IsSelected
        {
            get => _isSelected;
            set { if (_isSelected != value) { _isSelected = value; PropertyChanged?.Invoke(this, new(nameof(IsSelected))); } }
        }
        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
