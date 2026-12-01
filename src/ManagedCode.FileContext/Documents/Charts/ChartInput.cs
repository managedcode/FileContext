// Named bounds govern the data and picture allocation. Layout coordinates belong to chart painters.
#pragma warning disable MA0015
using System.Globalization;
using SkiaSharp;

namespace ManagedCode.FileContext;

internal sealed class ChartInput
{
    private const int MinimumWidth = 240;
    private const int MinimumHeight = 120;
    private const int MaximumDimension = 2400;
    private const int MaximumSeries = 24;
    private const int MaximumPoints = 500;
    private const int MinimumSurfaceSamples = 2;
    private const double MaximumMagnitude = 1e15;
    private static readonly SKColor[] Palette =
        [new(43, 110, 211), new(220, 119, 41), new(24, 152, 108), new(156, 100, 206),
         new(218, 73, 101), new(56, 159, 190), new(193, 149, 56), new(106, 122, 159)];

    public ChartInput(FileContextChartData data, FileContextChartSpec spec)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(spec);
        Spec = spec;
        Type = spec.Type?.ToLowerInvariant() ?? string.Empty;
        if (Type is not ("line" or "area" or "sparkline" or "bar" or "grouped-bar" or "stacked-bar" or "horizontal-bar" or
            "horizontal-grouped-bar" or "horizontal-stacked-bar" or "pie" or "donut" or "scatter" or
            "combo" or "heatmap" or "column-3d" or "bar-3d" or "surface-3d" or "scatter-3d"))
        {
            throw new ArgumentException("spec.type is not a supported chart type.");
        }

        if (spec.Width is < MinimumWidth or > MaximumDimension || spec.Height is < MinimumHeight or > MaximumDimension)
        {
            throw new ArgumentException("spec.width must be 240–2400 pixels and spec.height must be 120–2400 pixels.");
        }

        Dark = spec.Theme?.ToLowerInvariant() switch
        {
            "dark" => true,
            "light" => false,
            _ => throw new ArgumentException("spec.theme must be light or dark.")
        };

        _ = new[] { spec.XFormat, spec.YFormat, spec.RightYFormat, spec.ZFormat }.Select(value => Format(0, value)).ToArray();
        Series = data.Series;
        ArgumentNullException.ThrowIfNull(Series);
        if (Series.Count is < 1 or > MaximumSeries || Series.Any(static item => item is null))
        {
            throw new ArgumentException("data.series must contain between 1 and 24 series.");
        }

        Categories = data.Categories ?? [];
        ValidateData();
        Colors = Series.Select((series, index) => series.Color is { } color ? ReportCanvas.Parse(color) : CategoryColor(index)).ToArray();
    }

    public FileContextChartSpec Spec { get; }
    public string Type { get; }
    public bool Dark { get; }
    public IReadOnlyList<FileContextChartSeries> Series { get; }
    public IReadOnlyList<string> Categories { get; }
    public IReadOnlyList<SKColor> Colors { get; }
    public int Count => Series[0].Values?.Count ?? 0;
    public bool Scatter => Type is "scatter" or "scatter-3d";
    public bool Horizontal => Type.StartsWith("horizontal-", StringComparison.Ordinal);
    public bool Stacked => Type.EndsWith("stacked-bar", StringComparison.Ordinal);
    public bool Pie => Type is "pie" or "donut";
    public string Category(int index) => Categories.Count == 0 ? (index + 1).ToString(CultureInfo.InvariantCulture) : Categories[index] ?? string.Empty;
    public static SKColor CategoryColor(int index) => Palette[index % Palette.Length];

    private void ValidateData()
    {
        if (Scatter)
        {
            if (Series.Any(static item => item.Points is not { Count: >= 1 and <= MaximumPoints } || item.Values is not null ||
                item.Points.Any(static point => point is null || !Valid(point.X) || !Valid(point.Y) || !Valid(point.Z))))
            {
                throw new ArgumentException("Scatter series require 1–500 finite points with x, y and optional z, and no values array.");
            }

            return;
        }

        if (Count is < 1 or > MaximumPoints || (Categories.Count != 0 && Categories.Count != Count) ||
            Series.Any(item => item.Points is not null || item.Values is null || item.Values.Count != Count || item.Values.Any(static value => !Valid(value))))
        {
            throw new ArgumentException("Supply 1–500 finite values per series. All value arrays and any category labels must have the same length.");
        }

        if (Pie && (Series.Count != 1 || Series[0].Values!.Any(static value => value < 0) || Series[0].Values!.Sum() <= 0))
        {
            throw new ArgumentException("Pie and donut require exactly one nonnegative series with a positive total.");
        }

        if (string.Equals(Type, "surface-3d", StringComparison.Ordinal) && (Series.Count < MinimumSurfaceSamples || Count < MinimumSurfaceSamples))
        {
            throw new ArgumentException("The surface matrix requires at least two rows and two columns.");
        }

        if (string.Equals(Type, "combo", StringComparison.Ordinal) && (Series.Any(static item => item.Mark is not ("line" or "bar")) ||
            !Series.Any(static item => string.Equals(item.Mark, "line", StringComparison.Ordinal)) || !Series.Any(static item => string.Equals(item.Mark, "bar", StringComparison.Ordinal))))
        {
            throw new ArgumentException("Combo requires both a bar series (left axis) and a line series (right axis). Set each series mark.");
        }
    }

    private static bool Valid(double value) => double.IsFinite(value) && Math.Abs(value) <= MaximumMagnitude;

    public static string Format(double value, string format) => value.ToString(format?.ToLowerInvariant() switch
    {
        "number" => "0.##",
        "thousands" => "#,##0.##",
        "currency" or "$" => "$#,##0.00;-$#,##0.00",
        "percent" or "%" => "0.##%",
        _ => throw new ArgumentException("Number formats must be number, thousands, currency ($), or percent (%).")
    }, CultureInfo.InvariantCulture);
}
