// Fixed coordinates and fractions describe the chart layout.
#pragma warning disable S109
using SkiaSharp;

namespace ManagedCode.FileContext;

internal static class PieChart
{
    public static void Draw(ChartCanvas canvas, ChartInput chart, CancellationToken token)
    {
        var plot = canvas.Plot;
        var radius = Math.Min(plot.Width, plot.Height) * .46f;
        var bounds = new SKRect(plot.MidX - radius, plot.MidY - radius, plot.MidX + radius, plot.MidY + radius);
        var values = chart.Series[0].Values!;
        var total = values.Sum();
        var start = -90f;
        for (var index = 0; index < values.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var sweep = (float)(values[index] / total) * 360;
            canvas.Wedge(bounds, start, sweep, ChartInput.CategoryColor(index));
            start += sweep;
        }
        if (string.Equals(chart.Type, "donut", StringComparison.Ordinal))
        {
            canvas.Dot(new(plot.MidX, plot.MidY), canvas.Background, radius * .55f);
        }
    }
}
