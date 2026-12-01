// Fixed coordinates and fractions describe the chart layout.
#pragma warning disable S109
using SkiaSharp;

namespace ManagedCode.FileContext;

internal sealed class CartesianChart(ChartCanvas canvas, ChartInput chart)
{
    private SKRect Plot => canvas.Plot;
    private ChartRange primary;
    private ChartRange secondary;
    private ChartRange xRange;
    private bool Combo => string.Equals(chart.Type, "combo", StringComparison.Ordinal);
    private bool Bars => chart.Type.EndsWith("bar", StringComparison.Ordinal) || Combo;
    private float CategoryWidth => (chart.Horizontal ? Plot.Height : Plot.Width) / chart.Count;

    public void Draw(CancellationToken token)
    {
        primary = ChartRange.Cover(PrimaryValues(), Bars || string.Equals(chart.Type, "area", StringComparison.Ordinal));
        if (Combo)
        {
            secondary = ChartRange.Cover(chart.Series.Where(static series => string.Equals(series.Mark, "line", StringComparison.Ordinal)).SelectMany(static series => series.Values!));
        }
        if (chart.Scatter)
        {
            xRange = ChartRange.Cover(chart.Series.SelectMany(static series => series.Points!).Select(static point => point.X));
        }
        if (!string.Equals(chart.Type, "sparkline", StringComparison.Ordinal))
        {
            DrawAxes();
        }
        if (Bars)
        {
            DrawBars(token);
        }
        DrawMarks(token);
    }

    private IEnumerable<double> PrimaryValues()
    {
        if (chart.Scatter)
        {
            return chart.Series.SelectMany(static series => series.Points!).Select(static point => point.Y);
        }

        if (chart.Stacked)
        {
            return Enumerable.Range(0, chart.Count).SelectMany(index =>
            {
                var values = chart.Series.Select(series => series.Values![index]).ToArray();
                return new[] { values.Where(static value => value > 0).Sum(), values.Where(static value => value < 0).Sum() };
            });
        }

        return chart.Series.Where(series => !Combo || string.Equals(series.Mark, "bar", StringComparison.Ordinal)).SelectMany(static series => series.Values!);
    }

    private void DrawAxes()
    {
        var spec = chart.Spec;
        for (var tick = 0; tick <= 4; tick++)
        {
            var fraction = tick / 4d;
            DrawValueTick(fraction);
            if (chart.Scatter)
            {
                var x = Plot.Left + (float)fraction * Plot.Width;
                canvas.Label(ChartInput.Format(xRange.At(fraction), spec.XFormat), x, Plot.Bottom + 18, 11, 80, center: true);
            }
        }

        if (!chart.Scatter)
        {
            DrawCategoryTicks();
        }

        canvas.Label(spec.YLabel, Plot.Left, Plot.Top - 8, 12, Plot.Width / 2);
        canvas.Label(spec.RightYLabel, Plot.Right + 5, Plot.Top - 8, 12, 80);
        canvas.Label(spec.XLabel, Plot.MidX, Plot.Bottom + 40, 12, Plot.Width, center: true);
    }

    private void DrawValueTick(double fraction)
    {
        var spec = chart.Spec;
        var label = ChartInput.Format(primary.At(fraction), chart.Horizontal ? spec.XFormat : spec.YFormat);
        if (chart.Horizontal)
        {
            var x = Plot.Left + (float)fraction * Plot.Width;
            canvas.Line(new(x, Plot.Top), new(x, Plot.Bottom), canvas.GridColor);
            canvas.Label(label, x, Plot.Bottom + 18, 11, 76, center: true);
            return;
        }

        var y = Plot.Bottom - (float)fraction * Plot.Height;
        canvas.Line(new(Plot.Left, y), new(Plot.Right, y), canvas.GridColor);
        canvas.Label(label, 8, y + 4, 11, Plot.Left - 10);
        if (Combo)
        {
            canvas.Label(ChartInput.Format(secondary.At(fraction), spec.RightYFormat), Plot.Right + 5, y + 4, 11, 82);
        }
    }

    private void DrawCategoryTicks()
    {
        var step = Math.Max(1, (int)Math.Ceiling((chart.Horizontal ? 18 : 58) / CategoryWidth));
        for (var category = 0; category < chart.Count; category += step)
        {
            var position = (category + .5f) * CategoryWidth;
            if (chart.Horizontal)
            {
                canvas.Label(chart.Category(category), 8, Plot.Top + position + 4, 11, Plot.Left - 12);
            }
            else
            {
                canvas.Label(chart.Category(category), Plot.Left + position, Plot.Bottom + 18, 11,
                    CategoryWidth * step, center: true);
            }
        }
    }

    private void DrawBars(CancellationToken token)
    {
        var bars = Enumerable.Range(0, chart.Series.Count)
            .Where(index => !Combo || string.Equals(chart.Series[index].Mark, "bar", StringComparison.Ordinal)).ToArray();
        var groupWidth = CategoryWidth * .76f;
        var width = chart.Stacked ? groupWidth : groupWidth / bars.Length;
        for (var category = 0; category < chart.Count; category++)
        {
            token.ThrowIfCancellationRequested();
            var center = (category + .5f) * CategoryWidth;
            DrawBarGroup(bars, category, center - groupWidth / 2, width);
        }
    }

    private void DrawBarGroup(int[] bars, int category, float offset, float width)
    {
        var positive = 0d;
        var negative = 0d;
        for (var index = 0; index < bars.Length; index++)
        {
            var series = bars[index];
            var value = chart.Series[series].Values![category];
            var accumulated = value < 0 ? negative : positive;
            var from = chart.Stacked ? accumulated : 0;
            var to = from + value;
            var start = chart.Stacked ? offset : offset + index * width;
            DrawBar(start, width, from, to, chart.Colors[series]);
            if (value < 0)
            {
                negative += value;
            }
            else
            {
                positive += value;
            }
        }
    }

    private void DrawBar(float start, float width, double from, double to, SKColor color)
    {
        var low = (float)primary.Scale(Math.Min(from, to));
        var high = (float)primary.Scale(Math.Max(from, to));
        var end = start + width * .9f;
        var bounds = chart.Horizontal
            ? new SKRect(Plot.Left + low * Plot.Width, Plot.Top + start, Plot.Left + high * Plot.Width, Plot.Top + end)
            : new SKRect(Plot.Left + start, Plot.Bottom - high * Plot.Height, Plot.Left + end, Plot.Bottom - low * Plot.Height);
        canvas.Rectangle(bounds, color);
    }

    private void DrawMarks(CancellationToken token)
    {
        for (var index = 0; index < chart.Series.Count; index++)
        {
            token.ThrowIfCancellationRequested();
            var series = chart.Series[index];
            var color = chart.Colors[index];
            if (chart.Scatter)
            {
                foreach (var point in series.Points!)
                {
                    canvas.Dot(Project(xRange.Scale(point.X), primary.Scale(point.Y)), color);
                }
            }
            else if (!Bars || Combo && string.Equals(series.Mark, "line", StringComparison.Ordinal))
            {
                DrawLine(series.Values!, Combo ? secondary : primary, color);
            }
        }
    }

    private void DrawLine(IReadOnlyList<double> values, ChartRange range, SKColor color)
    {
        var points = values.Select((value, index) => Project((index + .5) / values.Count, range.Scale(value))).ToArray();
        if (string.Equals(chart.Type, "area", StringComparison.Ordinal))
        {
            var baseline = Project(0, range.Scale(0)).Y;
            canvas.Polygon([new(points[0].X, baseline), .. points, new(points[^1].X, baseline)], color.WithAlpha(95));
        }
        canvas.Polygon(points, color, close: false, stroke: 2);
        if (points.Length == 1 || !string.Equals(chart.Type, "sparkline", StringComparison.Ordinal) && points.Length <= 40)
        {
            foreach (var point in points)
            {
                canvas.Dot(point, color, 3);
            }
        }
    }

    private SKPoint Project(double x, double y) => new(Plot.Left + (float)x * Plot.Width, Plot.Bottom - (float)y * Plot.Height);
}
