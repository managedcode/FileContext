namespace ManagedCode.FileContext;

/// <summary>Categories label value arrays. Heatmap and surface use one series per matrix row.</summary>
public sealed record FileContextChartData(IReadOnlyList<FileContextChartSeries> Series, IReadOnlyList<string>? Categories = null);
