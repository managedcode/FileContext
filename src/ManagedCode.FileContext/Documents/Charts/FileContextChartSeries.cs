namespace ManagedCode.FileContext;

/// <summary>Use values for categorical charts, points for scatter. Combo series select bar or line via Mark.</summary>
public sealed record FileContextChartSeries(
    string Name,
    IReadOnlyList<double>? Values = null,
    IReadOnlyList<FileContextChartPoint>? Points = null,
    string? Color = null,
    string? Mark = null);
