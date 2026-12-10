using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using V85Heroes.App.Charts;
using V85Heroes.Core.Export;
using V85Heroes.Core.Stats;

namespace V85Heroes.App.Views;

public partial class StatsView : UserControl
{
    private bool _loading;
    private Guid? _selected;
    private List<ParticipantInsights> _insights = new();

    public StatsView()
    {
        InitializeComponent();
        Loaded += (_, _) => { AppServices.DataChanged += OnDataChanged; LoadPeriods(); };
        Unloaded += (_, _) => AppServices.DataChanged -= OnDataChanged;
    }

    private void OnDataChanged(object? sender, EventArgs e) => Dispatcher.Invoke(LoadPeriods);

    private StatsPeriod SelectedPeriod => (PeriodPicker.SelectedItem as PeriodItem)?.Period ?? StatsPeriod.AllTime;

    private void LoadPeriods()
    {
        _loading = true;
        var previous = SelectedPeriod;
        var results = StatsService.Results(AppServices.Store.LoadAllGames(), AppServices.Store.LoadAllCoupons());
        var months = StatsService.AvailableMonths(results);
        var items = new List<PeriodItem> { new(StatsPeriod.AllTime) };
        foreach (var year in months.Select(m => m.Year).Distinct())
        {
            items.Add(new PeriodItem(new StatsPeriod(year, null)));
            items.AddRange(months.Where(m => m.Year == year).Select(m => new PeriodItem(new StatsPeriod(m.Year, m.Month))));
        }
        PeriodPicker.ItemsSource = items;
        // Förval: innevarande månad om den har spel, annars all tid.
        var now = DateTime.Now;
        PeriodPicker.SelectedItem =
            items.FirstOrDefault(i => i.Period == previous && PeriodPicker.Tag is not null)
            ?? items.FirstOrDefault(i => i.Period == new StatsPeriod(now.Year, now.Month))
            ?? items[0];
        PeriodPicker.Tag = "loaded";
        _loading = false;
        Render();
    }

    private void PeriodPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading) Render();
    }

    private StatsReport BuildReport() =>
        StatsService.Build(AppServices.Store.LoadAllGames(), AppServices.Store.LoadAllCoupons(), AppServices.Store.LoadParticipants(), SelectedPeriod);

    private void Render()
    {
        var report = BuildReport();
        var good = (Brush)FindResource("GoodBrush");
        var bad = (Brush)FindResource("BadBrush");
        var text = (Brush)FindResource("TextBrush");
        EmptyText.Visibility = report.Results.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        var best = report.BestGame;
        var bestName = best is null ? "" : report.Participants.FirstOrDefault(p => p.Participant.Id == best.ParticipantId)?.Participant.Name;
        Tiles.ItemsSource = new[]
        {
            new { Label = "Insats", Value = Formatting.Kr(report.TotalCost), Sub = $"{report.GameCount} omgångar", Brush = text },
            new { Label = "Vinst", Value = Formatting.Kr(report.TotalWinnings), Sub = report.Period.Label, Brush = text },
            new { Label = "Netto", Value = Signed(report.TotalNet), Sub = "hela gänget", Brush = report.TotalNet >= 0 ? good : bad },
            new { Label = "Största vinst", Value = best is null ? "–" : Formatting.Kr(best.Winnings), Sub = best is null ? "" : $"{bestName}, {best.Date:d MMM}", Brush = text },
        };

        var played = report.Participants.Where(p => p.Games > 0).ToList();
        NetBars.SetData(played.Select(p => new BarItem(
            p.Participant.Name, ColorFrom(p.Participant.Color), (double)p.Net, Signed(p.Net))).ToList());

        var points = StatsService.CumulativeNet(report);
        NetLine.Format = v => v.ToString("N0", Formatting.Sv) + " kr";
        NetLine.SetData(
            points.Select(p => p.Date.ToString("d MMM", Formatting.Sv)).ToList(),
            played.Select(p => new ChartSeries(p.Participant.Name, ColorFrom(p.Participant.Color),
                points.Select(pt => (double)pt.Net.GetValueOrDefault(p.Participant.Id)).ToList())).ToList());

        _insights = InsightsService.Build(AppServices.Store.LoadAllGames(), AppServices.Store.LoadAllCoupons(),
            report.Participants.Select(p => p.Participant), report.Period);
        var withGames = _insights.Where(i => i.Games.Count > 0).ToList();
        if (_selected is null || !withGames.Any(i => i.Participant.Id == _selected))
            _selected = withGames.FirstOrDefault()?.Participant.Id;
        var selectedBrush = (Brush)FindResource("CardAltBrush");

        Table.ItemsSource = report.Participants.Select((p, i) => new
        {
            Id = p.Participant.Id,
            RowBrush = p.Participant.Id == _selected ? selectedBrush : Brushes.Transparent,
            Rank = (i + 1).ToString(),
            Name = p.Participant.Name,
            Brush = ParticipantsView.BrushFrom(p.Participant.Color),
            Games = p.Games.ToString(),
            Cost = Formatting.Kr(p.Cost),
            Winnings = Formatting.Kr(p.Winnings),
            Net = Signed(p.Net),
            NetBrush = p.Net >= 0 ? good : bad,
            Return = p.ReturnPercent is { } r ? $"{r:0} %" : "–",
            Avg = p.Games == 0 ? "–" : p.AverageCorrect.ToString("0.0", Formatting.Sv),
            AllCorrect = p.AllCorrectCount.ToString(),
        }).ToList();

        MoreTable.ItemsSource = _insights.Where(i => i.Games.Count > 0).Select(i => new
        {
            Id = i.Participant.Id,
            RowBrush = i.Participant.Id == _selected ? selectedBrush : Brushes.Transparent,
            Name = i.Participant.Name,
            Brush = ParticipantsView.BrushFrom(i.Participant.Color),
            HitRate = Pct(i.HitRate),
            Spikes = i.Spikes == 0 ? "–" : $"{i.SpikesHit}/{i.Spikes}",
            Style = i.AveragePickShare is { } a ? $"{i.Style} ({a:0} %)" : "–",
            Upsets = i.UpsetsHit.ToString(),
            Streak = i.LongestWinStreak.ToString(),
            Dry = i.CurrentDrySpell.ToString(),
            Near = (i.OneFromPayout + i.OneFromAll).ToString(),
        }).ToList();

        RenderDetail();

        var names = AppServices.Store.LoadParticipants().ToDictionary(p => p.Id, p => p.Name);
        GamesList.ItemsSource = report.Results
            .GroupBy(r => r.GameId)
            .OrderByDescending(g => g.First().Date)
            .Select(g => new
            {
                Title = $"{g.First().GameType} {g.First().Date.ToString("d MMMM yyyy", Formatting.Sv)} · {g.First().Track}",
                Detail = string.Join("   ", g.OrderByDescending(r => r.BestCorrect).ThenByDescending(r => r.Winnings).Select(r =>
                    $"{names.GetValueOrDefault(r.ParticipantId, "?")}: {r.BestCorrect} rätt, {Formatting.Kr(r.Cost)} → {Formatting.Kr(r.Winnings)}")),
            }).ToList();
    }

    private void RenderDetail()
    {
        var withGames = _insights.Where(i => i.Games.Count > 0).ToList();
        var ins = withGames.FirstOrDefault(i => i.Participant.Id == _selected);
        DetailCard.Visibility = ins is null ? Visibility.Collapsed : Visibility.Visible;
        _loading = true;
        DetailPicker.ItemsSource = withGames.Select(i => i.Participant).ToList();
        DetailPicker.SelectedItem = ins?.Participant;
        _loading = false;
        if (ins is null) return;

        var good = (Brush)FindResource("GoodBrush");
        var bad = (Brush)FindResource("BadBrush");
        var text = (Brush)FindResource("TextBrush");
        var color = ColorFrom(ins.Participant.Color);
        DetailDot.Fill = new SolidColorBrush(color);
        DetailTitle.Text = $"Detaljer: {ins.Participant.Name}";

        string GameName(GameDetail g) => $"{g.Result.GameType} {g.Result.Date.ToString("d MMM", Formatting.Sv)}";
        var upset = ins.BiggestUpset;
        DetailTiles.ItemsSource = new[]
        {
            new { Label = "Träff per avdelning", Value = Pct(ins.HitRate), Sub = $"{ins.LegsHit} av {ins.LegsPlayed} avdelningar", Brush = text,
                  Tip = "Andel avdelningar där någon av dina hästar vann" },
            new { Label = "Spikar", Value = ins.Spikes == 0 ? "–" : $"{ins.SpikesHit} av {ins.Spikes}", Sub = ins.SpikeHitRate is { } sr ? $"{sr:0} % satt" : "inga spikar", Brush = text,
                  Tip = "Avdelningar där du bara valde en häst" },
            new { Label = "Spelstil", Value = ins.Style, Sub = ins.AveragePickShare is { } a ? $"dina hästar har i snitt {a:0} % av insatsen" : "", Brush = text,
                  Tip = "Hur spelade de hästar du väljer är. Över 25 % = favoritspelare, under 14 % = skrällspelare." },
            new { Label = "Största skräll", Value = upset is { } u ? $"{u.Leg.WinnerShare:0.#} %" : "–",
                  Sub = upset is { } u2 ? $"{u2.Leg.WinnerName}, {GameName(u2.Game)} avd {u2.Leg.Leg}" : "ingen ännu", Brush = text,
                  Tip = $"Den minst spelade vinnaren du hade med. Skrällar under 10 %: {ins.UpsetsHit}" },
            new { Label = "Bästa omgång", Value = ins.BestGame is { } b ? Signed(b.Result.Net) : "–", Sub = ins.BestGame is { } b2 ? $"{GameName(b2)}, {b2.Result.BestCorrect} rätt" : "",
                  Brush = ins.BestGame?.Result.Net >= 0 ? good : bad, Tip = "Högst netto på en omgång" },
            new { Label = "Sämsta omgång", Value = ins.WorstGame is { } w ? Signed(w.Result.Net) : "–", Sub = ins.WorstGame is { } w2 ? $"{GameName(w2)}, {w2.Result.BestCorrect} rätt" : "",
                  Brush = ins.WorstGame?.Result.Net >= 0 ? good : bad, Tip = "Lägst netto på en omgång" },
            new { Label = "Bästa månad", Value = ins.BestMonth is { } bm ? Signed(bm.Net) : "–", Sub = ins.BestMonth is { } bm2 ? MonthName(bm2) : "",
                  Brush = ins.BestMonth?.Net >= 0 ? good : bad, Tip = "Högst netto under en månad" },
            new { Label = "Sämsta månad", Value = ins.WorstMonth is { } wm ? Signed(wm.Net) : "–", Sub = ins.WorstMonth is { } wm2 ? MonthName(wm2) : "",
                  Brush = ins.WorstMonth?.Net >= 0 ? good : bad, Tip = "Lägst netto under en månad" },
            new { Label = "Vinstsvit", Value = $"{ins.LongestWinStreak} i rad", Sub = $"längsta torka {ins.LongestDrySpell}, nu {ins.CurrentDrySpell}", Brush = text,
                  Tip = "Flest omgångar i rad med vinst, och flest i rad utan" },
            new { Label = "Nära ögat", Value = (ins.OneFromPayout + ins.OneFromAll).ToString(), Sub = $"{ins.OneFromPayout} från vinst · {ins.OneFromAll} från alla rätt", Brush = text,
                  Tip = "Omgångar där ett rätt till hade gett vinst, eller alla rätt" },
            new { Label = "Snitt per omgång", Value = Formatting.Kr(Math.Round(ins.AverageCost, 2)), Sub = $"{ins.AverageRows:0} rader", Brush = text,
                  Tip = "Genomsnittlig insats och antal rader" },
        };

        LegHitBars.SetData(ins.HitRateByLeg.Select((r, i) => new BarItem(
            $"Avdelning {i + 1}", color, r ?? 0, r is null ? "–" : $"{r:0} %")).ToList());
        var histogram = ins.CorrectHistogram;
        var minShown = Math.Max(0, Array.FindIndex(histogram.ToArray(), c => c > 0));
        CorrectBars.SetData(Enumerable.Range(minShown, histogram.Count - minShown).Reverse().Select(k => new BarItem(
            $"{k} rätt", color, histogram[k], histogram[k] == 1 ? "1 gång" : $"{histogram[k]} ggr")).ToList());

        var hitBg = new SolidColorBrush(Color.FromRgb(0x14, 0x3D, 0x2B));
        var missBg = new SolidColorBrush(Color.FromRgb(0x45, 0x1A, 0x1F));
        var openBg = (Brush)FindResource("CardAltBrush");
        DetailGames.ItemsSource = ins.Games.OrderByDescending(g => g.Result.Date).ThenByDescending(g => g.Result.GameId).Select(g => new
        {
            Title = $"{g.Result.GameType} {g.Result.Date.ToString("d MMMM yyyy", Formatting.Sv)} · {g.Result.Track}",
            Sub = $"{g.Result.BestCorrect} av {g.Result.LegCount} rätt · {g.Result.Rows} rader för {Formatting.Kr(g.Result.Cost)} · vinst {Formatting.Kr(g.Result.Winnings)}"
                  + (g.OneFromPayout ? " · ett rätt från vinst!" : g.OneFromAll && !g.Result.AllCorrect ? " · ett rätt från alla rätt!" : g.Result.AllCorrect ? " · ALLA RÄTT!" : ""),
            Money = Signed(g.Result.Net),
            MoneyBrush = g.Result.Net >= 0 ? good : bad,
            Legs = g.Legs.Select(l => new
            {
                Header = $"Avd {l.Leg}" + (l.Spik ? " · spik" : $" · {l.Picks.Count} hästar"),
                Picks = string.Join(", ", l.Picks),
                Winner = l.Winners.Count == 0 ? "inget resultat" :
                    $"{(l.Hit == true ? "✓" : "✗")} {string.Join("/", l.Winners)}" + (l.WinnerShare is { } ws ? $" · {ws:0.#} %" : ""),
                Background = l.Hit switch { true => hitBg, false => missBg, null => openBg },
                Edge = l.Hit switch { true => good, false => bad, null => openBg },
                Tip = l.Winners.Count == 0 ? "Avdelningen saknar resultat"
                    : $"Vinnare: {string.Join("/", l.Winners)} {l.WinnerName}" + (l.WinnerShare is { } t ? $" ({t:0.#} % av insatsen)" : "")
                      + (l.Upset && l.Hit == true ? "\nSkräll som du hittade!" : ""),
            }).ToList(),
        }).ToList();
    }

    private void Participant_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { Tag: Guid id } && _insights.Any(i => i.Participant.Id == id && i.Games.Count > 0))
        {
            _selected = id;
            Render();
            DetailCard.BringIntoView();
        }
    }

    private void DetailPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || DetailPicker.SelectedItem is not V85Heroes.Core.Models.Participant p || p.Id == _selected) return;
        _selected = p.Id;
        Render();
    }

    private static string Pct(double? v) => v is { } x ? $"{x:0} %" : "–";

    private static string MonthName(MonthTotal m) => new DateOnly(m.Year, m.Month, 1).ToString("MMMM yyyy", Formatting.Sv);

    private static string Signed(decimal v) => (v > 0 ? "+" : "") + Formatting.Kr(v);

    private static Color ColorFrom(string hex) =>
        ParticipantsView.BrushFrom(hex) is SolidColorBrush b ? b.Color : Colors.Gray;

    /// <summary>Skapar HTML-rapporten för all tid och returnerar sökvägen.</summary>
    private string ExportReport()
    {
        var html = HtmlReport.Generate(
            AppServices.Settings.GroupName,
            AppServices.Store.LoadAllGames(),
            AppServices.Store.LoadAllCoupons(),
            AppServices.Store.LoadParticipants(),
            DateTimeOffset.Now);
        Directory.CreateDirectory(AppServices.Store.ExportsDir);
        var path = Path.Combine(AppServices.Store.ExportsDir, HtmlReport.FileName(AppServices.Settings.GroupName, DateTime.Now));
        File.WriteAllText(path, html);
        return path;
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        var path = ExportReport();
        MessageText.Text = "Sparad: " + path;
        if (!App.SmokeTest) Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    private void Mail_Click(object sender, RoutedEventArgs e)
    {
        var path = ExportReport();
        var result = MailSender.Share(path, AppServices.Settings.GroupName, AppServices.Store.LoadParticipants());
        MessageText.Text = result;
    }

    private sealed record PeriodItem(StatsPeriod Period)
    {
        public override string ToString() => Period.Month is null && Period.Year is not null ? Period.Label : Period.Year is null ? Period.Label : "    " + Period.Label;
    }
}
