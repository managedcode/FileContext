namespace ManagedCode.FileContext;

/// <summary>Static chart appearance and axis formatting. Percent axes format fractional values as percentages.</summary>
public sealed record FileContextChartSpec(
    string Type,
    string? Title = null,
    string? XLabel = null,
    string? YLabel = null,
    string? RightYLabel = null,
    string? ZLabel = null,
    string XFormat = FileContextChartSpec.DefaultNumberFormat,
    string YFormat = FileContextChartSpec.DefaultNumberFormat,
    string RightYFormat = FileContextChartSpec.DefaultNumberFormat,
    string ZFormat = FileContextChartSpec.DefaultNumberFormat,
    bool Legend = true,
    int Width = 900,
    int Height = 500,
    string Theme = "light")
{
    public const string DefaultNumberFormat = "number";
}
