using SkiaSharp;

namespace ManagedCode.FileContext;

internal static class ChartImageRenderer
{
    public static (byte[] Svg, byte[] Png) Render(FileContextChartData data, FileContextChartSpec spec, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var chart = new ChartInput(data, spec);
        var bounds = SKRect.Create(spec.Width, spec.Height);
        using var recording = new SKPictureRecorder();
        var canvas = new ChartCanvas(recording.BeginRecording(bounds), chart);
        canvas.Start();
        if (chart.Pie)
        {
            PieChart.Draw(canvas, chart, token);
        }
        else if (chart.Type.EndsWith("-3d", StringComparison.Ordinal))
        {
            new SpatialChart(canvas, chart).Draw(token);
        }
        else if (string.Equals(chart.Type, "heatmap", StringComparison.Ordinal))
        {
            MatrixChart.Draw(canvas, chart, token);
        }
        else
        {
            new CartesianChart(canvas, chart).Draw(token);
        }

        using var picture = recording.EndRecording();
        return (RenderSvg(bounds, picture), RenderPng(spec, picture));
    }

    private static byte[] RenderSvg(SKRect bounds, SKPicture picture)
    {
        using var svg = new MemoryStream();
        using (var vector = SKSvgCanvas.Create(bounds, svg))
        {
            vector.DrawPicture(picture);
        }
        return svg.ToArray();
    }

    private static byte[] RenderPng(FileContextChartSpec spec, SKPicture picture)
    {
        using var surface = SKSurface.Create(new SKImageInfo(spec.Width, spec.Height))
            ?? throw new InvalidOperationException("The raster chart surface could not be allocated.");
        surface.Canvas.DrawPicture(picture);
        using var image = surface.Snapshot();
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }
}
