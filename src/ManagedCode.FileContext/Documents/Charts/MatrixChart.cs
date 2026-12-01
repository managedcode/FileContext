// Fixed coordinates and fractions describe the chart layout.
#pragma warning disable S109
using SkiaSharp;

namespace ManagedCode.FileContext;

internal static class MatrixChart
{
    public static void Draw(ChartCanvas canvas, ChartInput chart, CancellationToken token)
    {
        var plot = canvas.Plot;
        var width = plot.Width / chart.Count;
        var height = plot.Height / chart.Series.Count;
        var range = ChartRange.Cover(chart.Series.SelectMany(static series => series.Values!));
        for (var row = 0; row < chart.Series.Count; row++)
        {
            token.ThrowIfCancellationRequested();
            var top = plot.Top + row * height;
            canvas.Label(chart.Series[row].Name, 8, top + height / 2 + 4, 11, plot.Left - 12);
            for (var column = 0; column < chart.Count; column++)
            {
                var left = plot.Left + column * width;
                var shade = Interpolate(canvas.Background, chart.Colors[row], range.Scale(chart.Series[row].Values![column]));
                canvas.Rectangle(new(left, top, left + width, top + height), shade);
            }
        }

        var step = Math.Max(1, (int)Math.Ceiling(58 / width));
        for (var column = 0; column < chart.Count; column += step)
        {
            canvas.Label(chart.Category(column), plot.Left + (column + .5f) * width, plot.Bottom + 17, 11, width * step, center: true);
        }
        canvas.Label(chart.Spec.XLabel, plot.MidX, plot.Bottom + 39, 12, plot.Width, center: true);
        canvas.Label(chart.Spec.YLabel, plot.Left, plot.Top - 8, 12, plot.Width / 2);
        if (chart.Spec.Legend)
        {
            var low = ChartInput.Format(range.Minimum, chart.Spec.ZFormat);
            var high = ChartInput.Format(range.Maximum, chart.Spec.ZFormat);
            canvas.Label($"{chart.Spec.ZLabel ?? "Value"} · {low}–{high}", plot.Right - 130, plot.Top - 8, 11, 150);
        }
    }

    internal static SKColor Interpolate(SKColor background, SKColor foreground, double value)
    {
        var weight = .17 + .83 * Math.Clamp(value, 0, 1);
        return new(
            Blend(background.Red, foreground.Red, weight),
            Blend(background.Green, foreground.Green, weight),
            Blend(background.Blue, foreground.Blue, weight));
    }

    private static byte Blend(byte low, byte high, double weight) => (byte)(low + weight * (high - low));
}
