using PdfPecker;

namespace ManagedCode.FileContext;

internal static class FileContextHtmlPdfRenderer
{
    private const float DefaultMargin = 12;
    private const float MaximumMargin = 80;
    private static readonly Lazy<string> Font = new(() =>
    {
        using var font = BundledDocumentFont.Open();
        using var bytes = new MemoryStream();
        font.CopyTo(bytes);
        return Convert.ToBase64String(bytes.ToArray());
    });

    public static Task<byte[]> RenderAsync(string document, FileContextHtmlPdfOptions options, CancellationToken token)
    {
        var settings = PrintOptions(options);
        var html = FileContextReportHtmlSanitizer.SanitizeDocument(document, $$"""
            <style>@font-face{font-family:ReportSans;src:url(data:font/ttf;base64,{{Font.Value}});}body{font-family:ReportSans,system-ui,sans-serif;}</style>
            """);
        return HtmlToPdf.ConvertAsync(html, settings, token);
    }

    private static PdfOptions PrintOptions(FileContextHtmlPdfOptions options)
    {
        var pageSize = options.PageSize?.ToUpperInvariant() switch
        {
            "LETTER" => PageSize.Letter,
            "A4" => PageSize.A4,
            _ => throw new ArgumentException("PageSize must be Letter or A4.", nameof(options))
        };
        return new PdfOptions
        {
            PageSize = pageSize,
            Margins = PageMargins.FromMillimeters(
                MarginValue(options.TopMillimeters),
                MarginValue(options.RightMillimeters),
                MarginValue(options.BottomMillimeters),
                MarginValue(options.LeftMillimeters))
        };
    }

    private static float MarginValue(double? value)
    {
        var margin = value ?? DefaultMargin;
        if (!double.IsFinite(margin) || margin is < 0 or > MaximumMargin)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "PDF margins must be finite and between 0 and 80 mm.");
        }

        return (float)margin;
    }
}
