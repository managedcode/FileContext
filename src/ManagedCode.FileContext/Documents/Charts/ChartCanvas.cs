// Coordinates are in chart pixels and points in the specified picture.
#pragma warning disable S109
using SkiaSharp;

namespace ManagedCode.FileContext;

internal sealed class ChartCanvas(SKCanvas canvas, ChartInput chart)
{
    public SKColor Background { get; } = chart.Dark ? new(22, 29, 42) : SKColors.White;
    public SKColor TextColor { get; } = chart.Dark ? new(226, 234, 246) : new(35, 48, 69);
    public SKColor GridColor { get; } = chart.Dark ? new(58, 71, 91) : new(218, 225, 235);
    public SKRect Plot { get; private set; }

    public void Start()
    {
        var spec = chart.Spec;
        Rectangle(new(0, 0, spec.Width, spec.Height), Background);
        var sparkline = string.Equals(chart.Type, "sparkline", StringComparison.Ordinal);
        var top = string.IsNullOrWhiteSpace(spec.Title) ? 22 : 52;
        var left = chart.Horizontal ? 104 : 82;
        var right = string.Equals(chart.Type, "combo", StringComparison.Ordinal) ? 90 : 30;
        var legendHeight = LegendHeight();
        var bottom = Math.Max(top + 10, spec.Height - (sparkline ? 12 : 54) - legendHeight);
        Plot = new(sparkline ? 12 : left, top, spec.Width - (sparkline ? 12 : right), bottom);
        if (Plot.Width < 30 || bottom >= spec.Height)
        {
            throw new ArgumentException("Increase spec.width or spec.height to fit the chart and its legend.", nameof(chart));
        }

        Label(spec.Title, spec.Width / 2f, 33, 22, spec.Width - 24, center: true);
        DrawLegend();
    }

    private int LegendHeight()
    {
        if (!chart.Spec.Legend || chart.Type is "sparkline" or "heatmap" or "surface-3d")
        {
            return 0;
        }

        var count = chart.Pie ? chart.Count : chart.Series.Count;
        var displayed = Math.Min(count, LegendColumns * 3);
        return ((displayed + LegendColumns - 1) / LegendColumns) * 21;
    }

    private int LegendColumns => Math.Max(1, (chart.Spec.Width - 28) / 126);

    private void DrawLegend()
    {
        var height = LegendHeight();
        if (height == 0)
        {
            return;
        }

        var spec = chart.Spec;
        var count = chart.Pie ? chart.Count : chart.Series.Count;
        var slots = Math.Min(count, LegendColumns * 3);
        for (var index = 0; index < slots; index++)
        {
            var x = 14 + (index % LegendColumns) * 126;
            var y = spec.Height - height + (index / LegendColumns) * 21 + 10;
            var color = chart.Pie ? ChartInput.CategoryColor(index) : chart.Colors[index];
            var name = chart.Pie ? chart.Category(index) : chart.Series[index].Name;
            if (index == slots - 1 && count > slots)
            {
                Label($"+{count - index} more", x, y, 11, 120);
                break;
            }
            Rectangle(new(x, y - 9, x + 10, y + 1), color);
            Label(name, x + 15, y, 11, 106);
        }
    }

    public void Label(string? text, float x, float y, float size, float width, bool center = false)
    {
        if (string.IsNullOrWhiteSpace(text) || width <= 0)
        {
            return;
        }

        using var paint = ReportCanvas.Paint(TextColor, size);
        var newline = text.AsSpan().IndexOfAny('\r', '\n');
        var firstLine = text.AsSpan(0, newline < 0 ? text.Length : newline);
        var length = paint.Font.BreakText(firstLine, width - 8, paint.ColorPaint);
        var value = length < firstLine.Length ? firstLine[..length].ToString() + "…" : firstLine.ToString();
        if (center)
        {
            x -= ReportCanvas.MeasureText(value, paint) / 2;
        }
        using var path = paint.Font.GetTextPath(value, new SKPoint(x, y));
        canvas.DrawPath(path, paint.ColorPaint);
    }

    public void Line(SKPoint start, SKPoint end, SKColor color, float width = 1)
    {
        using var paint = ReportCanvas.Paint(color, stroke: width);
        canvas.DrawLine(start, end, paint.ColorPaint);
    }

    public void Rectangle(SKRect bounds, SKColor color)
    {
        using var paint = ReportCanvas.Paint(color);
        canvas.DrawRect(bounds, paint.ColorPaint);
    }

    public void Dot(SKPoint point, SKColor color, float radius = 4)
    {
        using var paint = ReportCanvas.Paint(color);
        canvas.DrawCircle(point, radius, paint.ColorPaint);
    }

    public void Polygon(SKPoint[] points, SKColor color, bool close = true, float stroke = 0)
    {
        if (points.Length < 2)
        {
            return;
        }
        using var builder = new SKPathBuilder();
        builder.AddPoly(points, close);
        using var path = builder.Detach();
        using var paint = ReportCanvas.Paint(color, stroke: stroke);
        canvas.DrawPath(path, paint.ColorPaint);
    }

    public void Wedge(SKRect bounds, float start, float sweep, SKColor color)
    {
        using var paint = ReportCanvas.Paint(color);
        canvas.DrawArc(bounds, start, sweep, useCenter: true, paint.ColorPaint);
    }
}
