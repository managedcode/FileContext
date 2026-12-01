using System.Text;

namespace ManagedCode.FileContext;

public sealed partial class FileContextDocumentService
{
    private const string HtmlMediaType = "text/html; charset=utf-8";

    public Task<FileContextCreatedFile> CreateHtmlAsync(string fileName, string html, CancellationToken cancellationToken = default) =>
        CreateAsync(RequireExtension(fileName, ".html"), HtmlMediaType, (_, token) =>
        {
            CheckHtmlInput(html, token);
            return new MemoryStream(Encoding.UTF8.GetBytes(FileContextReportHtmlSanitizer.Sanitize(html)), writable: false);
        }, cancellationToken);

    public Task<FileContextCreatedFile> CreatePdfFromHtmlAsync(string fileName, string html,
        FileContextHtmlPdfOptions? printOptions = null, CancellationToken cancellationToken = default)
    {
        options.Validate();
        if (!options.EnableWriteTools)
        {
            throw new InvalidOperationException("Document creation requires EnableWriteTools.");
        }

        var path = RequireExtension(fileName, ".pdf");
        return FileContextOperation.RunAsync(options.OperationTimeout, async token =>
        {
            CheckHtmlInput(html, token);
            var pdf = await FileContextHtmlPdfRenderer.RenderAsync(html, printOptions ?? new(), token).ConfigureAwait(false);
            using var content = new MemoryStream(pdf, writable: false);
            return await store.CreatePreparedFileAsync(path, content, "application/pdf",
                store.GetGeneratedFileLimit(options.MaximumGeneratedFileBytes), token).ConfigureAwait(false);
        }, cancellationToken);
    }

    private void CheckHtmlInput(string html, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ArgumentException.ThrowIfNullOrWhiteSpace(html);
        if (Encoding.UTF8.GetByteCount(html) > options.MaximumReportInputBytes)
        {
            throw new ArgumentException("HTML exceeds the configured report input budget.", nameof(html));
        }
    }
}
