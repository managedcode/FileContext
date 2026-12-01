using System.Globalization;
using Microsoft.Playwright;

namespace ManagedCode.FileContext;

internal static class FileContextHtmlPdfRenderer
{
    private const double DefaultMargin = 12;
    private const double MaximumMargin = 80;
    private static readonly Lazy<string> Font = new(() =>
    {
        using var font = BundledDocumentFont.Open();
        using var bytes = new MemoryStream();
        font.CopyTo(bytes);
        return Convert.ToBase64String(bytes.ToArray());
    });

    public static async Task<byte[]> RenderAsync(string document, FileContextHtmlPdfOptions options, CancellationToken token)
    {
        var settings = PrintOptions(options);
        using var playwright = await Playwright.CreateAsync().ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        var browser = await playwright.Chromium.LaunchAsync(new()
        {
            Headless = true,
            Args = ["--disable-background-networking", "--no-proxy-server"]
        }).ConfigureAwait(false);
        await using var browserLease = browser.ConfigureAwait(false);
        var context = await browser.NewContextAsync(new()
        {
            JavaScriptEnabled = false,
            Offline = true,
            ServiceWorkers = ServiceWorkerPolicy.Block,
            AcceptDownloads = false
        }).ConfigureAwait(false);
        await using var contextLease = context.ConfigureAwait(false);
        await context.RouteAsync("**/*", static route => route.AbortAsync()).ConfigureAwait(false);
        var page = await context.NewPageAsync().ConfigureAwait(false);
        var html = FileContextReportHtmlSanitizer.SanitizeDocument(document, $$"""
            <style>@font-face{font-family:ReportSans;src:url(data:font/ttf;base64,{{Font.Value}});}body{font-family:ReportSans,system-ui,sans-serif;}</style>
            """);
        await page.SetContentAsync(html, new() { WaitUntil = WaitUntilState.Load }).WaitAsync(token).ConfigureAwait(false);
        return await page.PdfAsync(settings).WaitAsync(token).ConfigureAwait(false);
    }

    private static PagePdfOptions PrintOptions(FileContextHtmlPdfOptions options)
    {
        var format = options.PageSize?.ToUpperInvariant() switch
        {
            "LETTER" => "Letter",
            "A4" => "A4",
            _ => throw new ArgumentException("PageSize must be Letter or A4.", nameof(options))
        };
        return new PagePdfOptions
        {
            Format = format,
            PrintBackground = true,
            PreferCSSPageSize = true,
            Margin = new Margin
            {
                Top = MarginValue(options.TopMillimeters),
                Right = MarginValue(options.RightMillimeters),
                Bottom = MarginValue(options.BottomMillimeters),
                Left = MarginValue(options.LeftMillimeters)
            }
        };
    }

    private static string MarginValue(double? value)
    {
        var margin = value ?? DefaultMargin;
        if (!double.IsFinite(margin) || margin is < 0 or > MaximumMargin)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "PDF margins must be finite and between 0 and 80 mm.");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{margin}mm");
    }
}
