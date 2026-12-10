using System.Windows.Media;

namespace V85Heroes.App.Charts;

public sealed record ChartSeries(string Name, Color Color, IReadOnlyList<double> Values);

public sealed record BarItem(string Label, Color Color, double Value, string ValueText);
