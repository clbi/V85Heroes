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

        Table.ItemsSource = report.Participants.Select((p, i) => new
        {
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
