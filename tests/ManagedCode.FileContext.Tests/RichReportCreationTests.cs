using SkiaSharp;
using UglyToad.PdfPig;

namespace ManagedCode.FileContext.Tests;

public sealed class RichReportCreationTests
{
    private const string OfflineReport = """
        <!doctype html>
        <html lang="uk"><head>
        <title>Daily sales</title>
        <link rel="stylesheet" href="https://assets.invalid/remote.css">
        <style>
          @import "https://assets.invalid/import.css";
          @font-face { font-family: remote; src: url(https://assets.invalid/remote.woff2); }
          @page { margin: 15mm; }
          main { display: grid; grid-template-columns: repeat(2, 1fr); gap: 12px; }
          .card { display: flex; border-radius: 12px; background-color: #e7f2ff; break-inside: avoid; }
          .remote { background-image: url("https://assets.invalid/bg.png"); }
          @media (max-width: 500px) { main { grid-template-columns: 1fr; } }
        </style></head>
        <body onload="bad()">
        <h1>Звіт · Daily sales</h1>
        <script>document.write('Injected content')</script>
        <main><div class="card">June result</div><table><tr><th>Revenue</th><td>$12,300</td></tr></table></main>
        <img src="https://assets.invalid/remote.png" srcset="https://assets.invalid/remote2.png 2x" alt="Blocked">
        <img src="file:///etc/hosts" alt="Blocked">
        <svg viewBox="0 0 30 20" width="30" height="20"><rect width="30" height="20" fill="#287d7e"/>
          <foreignObject><iframe src="https://assets.invalid/frame"></iframe></foreignObject>
        </svg>
        <div style="break-before: page">Second page</div>
        </body></html>
        """;

    [Fact]
    public async Task Html_is_utf8_and_keeps_layout_while_removing_active_and_remote_content()
    {
        await using var scope = await TestStorageScope.CreateAsync();
        var options = new FileContextOptions { EnableWriteTools = true };
        var store = new ManagedCodeStorageFileStore(scope.Storage, options);
        var writer = new FileContextDocumentService(store, options);

        var file = await writer.CreateTextAsync("daily.HTML", OfflineReport);
        var html = await store.ReadAsync(file.Path);

        file.MediaType.ShouldBe("text/html; charset=utf-8");
        html.ShouldNotBeNull();
        html.ShouldContain("Звіт");
        html.ShouldContain("grid-template-columns");
        html.ShouldContain("display: flex");
        html.ShouldContain("break-inside: avoid");
        html.ShouldContain("<svg");
        html.ShouldContain("viewBox");
        html.ShouldContain("Content-Security-Policy");
        html.ShouldNotContain("assets.invalid");
        html.ShouldNotContain("file://");
        html.ShouldNotContain("onload");
        html.ShouldNotContain("<script");
        html.ShouldNotContain("Injected content");
        html.ShouldNotContain("foreignObject");
    }

    [Theory]
    [InlineData("Letter", 612)]
    [InlineData("A4", 595)]
    public async Task Styled_pdf_embeds_chart_and_font_and_applies_paper_size(string paper, int widthInPoints)
    {
        await using var scope = await TestStorageScope.CreateAsync();
        var options = new FileContextOptions { EnableWriteTools = true };
        var store = new ManagedCodeStorageFileStore(scope.Storage, options);
        var writer = new FileContextDocumentService(store, options);
        var chart = await writer.CreateChartAsync("orders", new([new("Orders", [3, 5, 7])]), new("line"));
        await using var png = await store.OpenReadAsync(chart.Png.Path);
        using var image = new MemoryStream();
        await png.CopyToAsync(image);
        var input = OfflineReport.Replace("</main>",
            $"<img width=\"200\" alt=\"Orders\" src=\"data:image/png;base64,{Convert.ToBase64String(image.ToArray())}\"></main>", StringComparison.Ordinal);

        var result = await writer.CreatePdfFromHtmlAsync("daily.pdf", input, new(paper));
        await using var pdf = await store.OpenReadAsync(result.Path);
        using var document = PdfDocument.Open(pdf);

        result.MediaType.ShouldBe("application/pdf");
        document.NumberOfPages.ShouldBe(2);
        var page = document.GetPage(1);
        Math.Abs(page.Width - widthInPoints).ShouldBeLessThan(2);
        page.Text.ShouldContain("Звіт");
        page.Text.ShouldContain("June result");
        page.Text.ShouldContain("$12,300");
        page.Text.ShouldNotContain("Injected content");
        page.GetImages().ShouldNotBeEmpty();
        document.GetPage(2).Text.ShouldContain("Second page");
    }

    [Theory]
    [InlineData("", 612, 68)]
    [InlineData("@page { size: A4 landscape; margin: 18mm; }", 842, 51)]
    public async Task Html_pdf_preserves_default_and_css_page_settings(string printCss, int width, int leftMargin)
    {
        await using var scope = await TestStorageScope.CreateAsync();
        var options = new FileContextOptions { EnableWriteTools = true };
        var store = new ManagedCodeStorageFileStore(scope.Storage, options);
        var writer = new FileContextDocumentService(store, options);
        var html = $"<style>body {{ margin: 0; }}{printCss}</style><p>Revenue</p>";

        var result = await writer.CreatePdfFromHtmlAsync("revenue.pdf", html, new(LeftMillimeters: 24));
        await using var pdf = await store.OpenReadAsync(result.Path);
        using var document = PdfDocument.Open(pdf);

        var page = document.GetPage(1);
        Math.Abs(page.Width - width).ShouldBeLessThan(2);
        page.Text.ShouldBe("Revenue");
        Math.Abs(page.Letters[0].BoundingBox.Left - leftMargin).ShouldBeLessThan(3);
    }

    [Theory]
    [InlineData("line")]
    [InlineData("area")]
    [InlineData("sparkline")]
    [InlineData("bar")]
    [InlineData("grouped-bar")]
    [InlineData("stacked-bar")]
    [InlineData("horizontal-bar")]
    [InlineData("horizontal-grouped-bar")]
    [InlineData("horizontal-stacked-bar")]
    [InlineData("pie")]
    [InlineData("donut")]
    [InlineData("scatter")]
    [InlineData("combo")]
    [InlineData("heatmap")]
    [InlineData("column-3d")]
    [InlineData("bar-3d")]
    [InlineData("surface-3d")]
    [InlineData("scatter-3d")]
    public async Task All_chart_types_store_real_vector_and_raster_images(string kind)
    {
        await using var scope = await TestStorageScope.CreateAsync();
        var options = new FileContextOptions { EnableWriteTools = true };
        var store = new ManagedCodeStorageFileStore(scope.Storage, options);
        var width = 640;
        var height = 420;
        var result = await new FileContextDocumentService(store, options).CreateChartAsync("performance",
            ChartData(kind), new(kind, Title: "Performance", Width: width, Height: height,
                Theme: "dark", YFormat: "currency", RightYFormat: "%", ZFormat: "thousands"));

        var svg = await store.ReadAsync(result.Svg.Path);
        svg.ShouldNotBeNull();
        svg.ShouldContain("<svg");
        svg.ShouldContain("<path");
        svg.ShouldNotContain("<script");
        svg.ShouldNotContain("href=");
        await using var png = await store.OpenReadAsync(result.Png.Path);
        using var bitmap = SKBitmap.Decode(png);
        bitmap.Width.ShouldBe(width);
        bitmap.Height.ShouldBe(height);
        bitmap.GetPixel(0, 0).ShouldNotBe(bitmap.GetPixel(width / 2, 24));
    }

    private static FileContextChartData ChartData(string kind) => kind switch
    {
        "scatter" or "scatter-3d" => new([new("Visits", Points: [new(10, -5, 4), new(12, 9, 0), new(14, 2, -2)])]),
        "pie" or "donut" => new([new("Revenue", [11, 3, 5])], ["North", "South", "West"]),
        _ => new([new("Revenue", [11, -3, 5], Color: "#28A38C", Mark: "bar"), new("Growth", [.1, -.02, .08], Mark: "line")],
            ["North", "South", "West"])
    };
}
