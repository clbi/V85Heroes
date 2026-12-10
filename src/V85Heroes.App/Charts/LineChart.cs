using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace V85Heroes.App.Charts;

/// <summary>Enkelt linjediagram (t.ex. kumulativt netto) ritat direkt med WPF.</summary>
public sealed class LineChart : FrameworkElement
{
    private const double Left = 70, Right = 16, Top = 12, Bottom = 56;
    private static readonly Typeface Font = new("Segoe UI");
    private readonly ToolTip _tip = new() { Placement = System.Windows.Controls.Primitives.PlacementMode.Mouse };
    private int _hover = -1;

    public LineChart()
    {
        ToolTip = _tip;
        ToolTipService.SetInitialShowDelay(this, 0);
        MinHeight = 260;
    }

    public IReadOnlyList<string> Labels { get; private set; } = Array.Empty<string>();
    public IReadOnlyList<ChartSeries> Series { get; private set; } = Array.Empty<ChartSeries>();
    public Func<double, string> Format { get; set; } = v => v.ToString("N0", CultureInfo.CurrentCulture);

    public void SetData(IReadOnlyList<string> labels, IReadOnlyList<ChartSeries> series)
    {
        Labels = labels;
        Series = series;
        InvalidateVisual();
    }

    private (double min, double max) Range()
    {
        var values = Series.SelectMany(s => s.Values).DefaultIfEmpty(0).ToList();
        double min = Math.Min(0, values.Min()), max = Math.Max(0, values.Max());
        if (Math.Abs(max - min) < 1e-9) { max += 1; min -= 1; }
        var pad = (max - min) * 0.08;
        return (min - pad, max + pad);
    }

    private double X(int i, double width) =>
        Labels.Count <= 1 ? Left + (width - Left - Right) / 2 : Left + i * (width - Left - Right) / (Labels.Count - 1);

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
        if (w < Left + Right + 10 || h < Top + Bottom + 10) return;

        var text = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
        var grid = new Pen(new SolidColorBrush(Color.FromRgb(0x33, 0x41, 0x55)), 1);
        var zero = new Pen(new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)), 1.5);
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        if (Labels.Count == 0 || Series.Count == 0)
        {
            var empty = new FormattedText("Ingen data för perioden", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Font, 14, text, dpi);
            dc.DrawText(empty, new Point((w - empty.Width) / 2, (h - empty.Height) / 2));
            return;
        }

        var (min, max) = Range();
        double plotH = h - Top - Bottom;
        double Y(double v) => Top + (max - v) / (max - min) * plotH;

        // Rutnät och y-axel
        for (var i = 0; i <= 4; i++)
        {
            var v = min + (max - min) * i / 4;
            var y = Y(v);
            dc.DrawLine(grid, new Point(Left, y), new Point(w - Right, y));
            var ft = new FormattedText(Format(v), CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Font, 11, text, dpi);
            dc.DrawText(ft, new Point(Left - ft.Width - 6, y - ft.Height / 2));
        }
        dc.DrawLine(zero, new Point(Left, Y(0)), new Point(w - Right, Y(0)));

        // x-etiketter (glesa ut om många)
        var step = Math.Max(1, (int)Math.Ceiling(Labels.Count / Math.Max(1, (w - Left - Right) / 70)));
        for (var i = 0; i < Labels.Count; i += step)
        {
            var ft = new FormattedText(Labels[i], CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Font, 11, text, dpi);
            dc.DrawText(ft, new Point(X(i, w) - ft.Width / 2, h - Bottom + 6));
        }

        // Linjer
        foreach (var s in Series)
        {
            var pen = new Pen(new SolidColorBrush(s.Color), 2.5) { LineJoin = PenLineJoin.Round };
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                for (var i = 0; i < s.Values.Count; i++)
                {
                    var p = new Point(X(i, w), Y(s.Values[i]));
                    if (i == 0) ctx.BeginFigure(p, false, false); else ctx.LineTo(p, true, true);
                }
            }
            geo.Freeze();
            dc.DrawGeometry(null, pen, geo);
            var fill = new SolidColorBrush(s.Color);
            for (var i = 0; i < s.Values.Count; i++)
                dc.DrawEllipse(fill, null, new Point(X(i, w), Y(s.Values[i])), i == _hover ? 5 : 3, i == _hover ? 5 : 3);
        }

        if (_hover >= 0)
            dc.DrawLine(new Pen(text, 1) { DashStyle = DashStyles.Dash }, new Point(X(_hover, w), Top), new Point(X(_hover, w), h - Bottom));

        // Teckenförklaring
        double lx = Left, ly = h - 22;
        foreach (var s in Series)
        {
            var ft = new FormattedText(s.Name, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Font, 12, text, dpi);
            if (lx + 18 + ft.Width > w - Right) break;
            dc.DrawRoundedRectangle(new SolidColorBrush(s.Color), null, new Rect(lx, ly + 3, 12, 12), 3, 3);
            dc.DrawText(ft, new Point(lx + 16, ly + 1));
            lx += 16 + ft.Width + 18;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (Labels.Count == 0) return;
        var x = e.GetPosition(this).X;
        var idx = Enumerable.Range(0, Labels.Count).MinBy(i => Math.Abs(X(i, ActualWidth) - x));
        if (idx == _hover) return;
        _hover = idx;
        _tip.Content = Labels[idx] + "\n" + string.Join("\n",
            Series.OrderByDescending(s => s.Values[idx]).Select(s => $"{s.Name}: {Format(s.Values[idx])}"));
        _tip.IsOpen = true;
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = -1;
        _tip.IsOpen = false;
        InvalidateVisual();
    }
}
