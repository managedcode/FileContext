// Fixed coordinates and fractions describe the isometric plot.
#pragma warning disable S109
using SkiaSharp;

namespace ManagedCode.FileContext;

internal sealed class SpatialChart(ChartCanvas canvas, ChartInput chart)
{
    private SKRect Plot => canvas.Plot;
    private ChartRange xRange;
    private ChartRange yRange;
    private ChartRange zRange;
    private bool Horizontal => string.Equals(chart.Type, "bar-3d", StringComparison.Ordinal);

    public void Draw(CancellationToken token)
    {
        if (chart.Scatter)
        {
            var points = chart.Series.SelectMany(static series => series.Points!).ToArray();
            xRange = ChartRange.Cover(points.Select(static point => point.X));
            yRange = ChartRange.Cover(points.Select(static point => point.Y));
            zRange = ChartRange.Cover(points.Select(static point => point.Z));
        }
        else
        {
            zRange = ChartRange.Cover(chart.Series.SelectMany(static series => series.Values!), !string.Equals(chart.Type, "surface-3d", StringComparison.Ordinal));
        }

        DrawAxes();
        switch (chart.Type)
        {
            case "scatter-3d":
                DrawScatter(token);
                break;
            case "surface-3d":
                DrawSurface(token);
                break;
            default:
                DrawColumns(token);
                break;
        }
    }

    private SKPoint Project(double x, double y, double z)
    {
        if (Horizontal)
        {
            (x, z) = (z, x);
        }
        return new(Plot.Left + (float)(.73 * x + .24 * y) * Plot.Width,
            Plot.Bottom - (float)(.12 * x + .21 * y + .62 * z) * Plot.Height);
    }

    private void DrawAxes()
    {
        var spec = chart.Spec;
        var origin = Project(0, 0, 0);
        canvas.Line(origin, Project(1, 0, 0), canvas.GridColor, 2);
        canvas.Line(origin, Project(0, 1, 0), canvas.GridColor, 2);
        canvas.Line(origin, Project(0, 0, 1), canvas.GridColor, 2);
        for (var index = 0; index <= 4; index++)
        {
            var value = index / 4d;
            canvas.Line(Project(value, 0, 0), Project(value, 1, 0), canvas.GridColor);
            canvas.Line(Project(0, value, 0), Project(1, value, 0), canvas.GridColor);
            var position = Project(0, 0, value);
            canvas.Label(ChartInput.Format(zRange.At(value), spec.ZFormat), Horizontal ? Project(value, 0, 0).X : 8,
                Horizontal ? Plot.Bottom + 18 : position.Y + 4, 11, 72);
            if (chart.Scatter)
            {
                var x = Project(value, 0, 0);
                var y = Project(1, value, 0);
                canvas.Label(ChartInput.Format(xRange.At(value), spec.XFormat), x.X, x.Y + 18, 11, 64);
                canvas.Label(ChartInput.Format(yRange.At(value), spec.YFormat), y.X, y.Y + 12, 11, 60);
            }
        }

        if (!chart.Scatter)
        {
            DrawCategories();
        }
        canvas.Label(spec.XLabel, Plot.MidX, Plot.Bottom + 42, 12, Plot.Width, center: true);
        canvas.Label(spec.YLabel, Plot.Right - 78, Plot.Top - 8, 12, 110);
        canvas.Label(spec.ZLabel, Plot.Left, Plot.Top - 8, 12, Plot.Width / 2);
    }

    private void DrawCategories()
    {
        var step = Math.Max(1, (int)Math.Ceiling(60 * chart.Count / Plot.Width));
        for (var column = 0; column < chart.Count; column += step)
        {
            var x = Project((column + .5) / chart.Count, 0, 0);
            canvas.Label(chart.Category(column), x.X, x.Y + 15, 11, 78, center: true);
        }
        if (string.Equals(chart.Type, "surface-3d", StringComparison.Ordinal))
        {
            for (var row = 0; row < chart.Series.Count; row += Math.Max(1, chart.Series.Count / 4))
            {
                var y = Project(1, (row + .5) / chart.Series.Count, 0);
                canvas.Label(chart.Series[row].Name, y.X, y.Y + 16, 11, 74);
            }
        }
    }

    private void DrawScatter(CancellationToken token)
    {
        var points = chart.Series.SelectMany((series, index) => series.Points!.Select(point => (Point: point, Color: chart.Colors[index])));
        foreach (var (point, color) in points.OrderByDescending(item => yRange.Scale(item.Point.Y)))
        {
            token.ThrowIfCancellationRequested();
            canvas.Dot(Project(xRange.Scale(point.X), yRange.Scale(point.Y), zRange.Scale(point.Z)), color, 5);
        }
    }

    private void DrawSurface(CancellationToken token)
    {
        var rows = chart.Series.Count - 1;
        var columns = chart.Count - 1;
        for (var row = rows - 1; row >= 0; row--)
        {
            token.ThrowIfCancellationRequested();
            for (var column = columns - 1; column >= 0; column--)
            {
                var points = new[] { SurfacePoint(row, column), SurfacePoint(row, column + 1),
                    SurfacePoint(row + 1, column + 1), SurfacePoint(row + 1, column) };
                var height = zRange.Scale(chart.Series[row].Values![column]);
                var color = MatrixChart.Interpolate(canvas.Background, chart.Colors[row], height);
                canvas.Polygon(points, color);
                canvas.Polygon(points, canvas.GridColor, stroke: 1);
            }
        }
    }

    private SKPoint SurfacePoint(int row, int column) => Project((double)column / (chart.Count - 1),
        (double)row / (chart.Series.Count - 1), zRange.Scale(chart.Series[row].Values![column]));

    private void DrawColumns(CancellationToken token)
    {
        for (var series = chart.Series.Count - 1; series >= 0; series--)
        {
            token.ThrowIfCancellationRequested();
            for (var column = chart.Count - 1; column >= 0; column--)
            {
                DrawPrism(series, column);
            }
        }
    }

    private void DrawPrism(int series, int column)
    {
        var left = (column + .16) / chart.Count;
        var right = (column + .83) / chart.Count;
        var front = (series + .15) / chart.Series.Count;
        var back = (series + .77) / chart.Series.Count;
        var value = chart.Series[series].Values![column];
        var low = zRange.Scale(Math.Min(0, value));
        var high = zRange.Scale(Math.Max(0, value));
        var color = chart.Colors[series];
        var lowerLeft = Project(left, front, low);
        var lowerRight = Project(right, front, low);
        var topLeft = Project(left, front, high);
        var topRight = Project(right, front, high);
        var backTopRight = Project(right, back, high);
        canvas.Polygon([lowerLeft, lowerRight, topRight, topLeft], color);
        canvas.Polygon([lowerRight, Project(right, back, low), backTopRight, topRight],
            MatrixChart.Interpolate(SKColors.Black, color, .65));
        canvas.Polygon([topLeft, topRight, backTopRight, Project(left, back, high)],
            MatrixChart.Interpolate(SKColors.White, color, .7));
    }
}
