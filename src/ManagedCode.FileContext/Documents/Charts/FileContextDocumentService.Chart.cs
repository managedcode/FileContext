namespace ManagedCode.FileContext;

public sealed partial class FileContextDocumentService
{
    public Task<FileContextChartFiles> CreateChartAsync(string fileName, FileContextChartData data,
        FileContextChartSpec spec, CancellationToken cancellationToken = default)
    {
        options.Validate();
        if (!options.EnableWriteTools)
        {
            throw new InvalidOperationException("Document creation requires EnableWriteTools.");
        }

        var name = StoragePathScope.Normalize(fileName);
        if (Path.GetExtension(name) is ".png" or ".svg")
        {
            name = Path.ChangeExtension(name, null);
        }

        return FileContextOperation.RunAsync(options.OperationTimeout, async token =>
        {
            var (svgBytes, pngBytes) = ChartImageRenderer.Render(data, spec, token);
            var limit = store.GetGeneratedFileLimit(options.MaximumGeneratedFileBytes);
            StorageFileCreator.EnsureWithinLimit(svgBytes.Length, limit);
            StorageFileCreator.EnsureWithinLimit(pngBytes.Length, limit);
            using var png = new MemoryStream(pngBytes, writable: false);
            using var svg = new MemoryStream(svgBytes, writable: false);
            var vector = await store.CreatePreparedFileAsync(name + ".svg", svg, "image/svg+xml", limit, token).ConfigureAwait(false);
            var raster = await store.CreatePreparedFileAsync(name + ".png", png, "image/png", limit, token).ConfigureAwait(false);
            return new FileContextChartFiles(vector, raster);
        }, cancellationToken);
    }
}
