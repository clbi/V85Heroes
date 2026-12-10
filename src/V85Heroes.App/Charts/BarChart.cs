using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace V85Heroes.App.Charts;

/// <summary>Liggande staplar med nollinje, t.ex. netto per deltagare.</summary>
public sealed class BarChart : FrameworkElement
{
    private const double LabelWidth = 120, ValueWidth = 110, RowHeight = 34;
    private static readonly Typeface Font = new("Segoe UI");

    public IReadOnlyList<BarItem> Items { get; private set; } = Array.Empty<BarItem>();

    public void SetData(IReadOnlyList<BarItem> items)
    {
        Items = items;
        Height = Math.Max(60, items.Count * RowHeight + 8);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth;
        var text = new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0));
        var muted = new SolidColorBrush(Color.FromRgb(0x94, 0xA3, 0xB8));
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        if (Items.Count == 0)
        {
            dc.DrawText(new FormattedText("Ingen data för perioden", CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Font, 14, muted, dpi), new Point(0, 8));
            return;
        }

        double plotLeft = LabelWidth, plotRight = w - ValueWidth;
        if (plotRight - plotLeft < 20) return;
        double min = Math.Min(0, Items.Min(i => i.Value)), max = Math.Max(0, Items.Max(i => i.Value));
        if (Math.Abs(max - min) < 1e-9) max = min + 1;
        double Px(double v) => plotLeft + (v - min) / (max - min) * (plotRight - plotLeft);
        var zeroX = Px(0);

        for (var i = 0; i < Items.Count; i++)
        {
            var item = Items[i];
            var y = 4 + i * RowHeight;
            var label = new FormattedText(item.Label, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Font, 13, text, dpi)
            { MaxTextWidth = LabelWidth - 10, Trimming = TextTrimming.CharacterEllipsis, MaxLineCount = 1 };
            dc.DrawText(label, new Point(0, y + (RowHeight - 8 - label.Height) / 2));
            var x1 = Math.Min(zeroX, Px(item.Value));
            var x2 = Math.Max(zeroX, Px(item.Value));
            dc.DrawRoundedRectangle(new SolidColorBrush(item.Color), null, new Rect(x1, y + 3, Math.Max(2, x2 - x1), RowHeight - 14), 3, 3);
            var value = new FormattedText(item.ValueText, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Font, 13, text, dpi);
            dc.DrawText(value, new Point(plotRight + 8, y + (RowHeight - 8 - value.Height) / 2));
        }
        dc.DrawLine(new Pen(muted, 1), new Point(zeroX, 0), new Point(zeroX, Items.Count * RowHeight + 4));
    }
}
