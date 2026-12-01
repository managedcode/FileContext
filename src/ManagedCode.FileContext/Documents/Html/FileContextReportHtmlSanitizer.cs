using System.Text.RegularExpressions;
using AngleSharp.Css.Dom;
using AngleSharp.Dom;
using Ganss.Xss;

namespace ManagedCode.FileContext;

/// <summary>Produces a self-contained, passive HTML document suitable for storage and offline printing.</summary>
public static partial class FileContextReportHtmlSanitizer
{
    private const string PngPrefix = "data:image/png;base64,";
    private const string OfflineHead = """
        <meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
        <meta http-equiv="Content-Security-Policy" content="default-src 'none'; img-src data:; style-src 'unsafe-inline'; font-src data:; base-uri 'none'; form-action 'none'">
        """;
    private static readonly HtmlSanitizer Sanitizer = CreateSanitizer();

    public static string Sanitize(string html) => SanitizeDocument(html, string.Empty);

    internal static string SanitizeDocument(string html, string trustedHead)
    {
        ArgumentNullException.ThrowIfNull(html);
        var document = Sanitizer.SanitizeDom(html);
        foreach (var element in document.All.ToArray())
        {
            if (string.Equals(element.LocalName, "style", StringComparison.Ordinal) && !IsOfflineCss(element.TextContent))
            {
                element.Remove();
                continue;
            }

            CleanAttributes(element);
        }

        var head = document.Head!;
        head.InnerHtml = OfflineHead + trustedHead + head.InnerHtml;
        return "<!doctype html>\n" + document.DocumentElement.OuterHtml;
    }

    private static HtmlSanitizer CreateSanitizer()
    {
        var sanitizer = new HtmlSanitizer();
        sanitizer.AllowedTags.Clear();
        sanitizer.AllowedTags.UnionWith("""
            html head body title style main article section header footer aside div span p h1 h2 h3 h4 h5 h6
            ul ol li dl dt dd figure figcaption blockquote pre code strong em b i small sub sup br hr
            table caption thead tbody tfoot tr th td col colgroup a img
            svg g path rect circle ellipse line polyline polygon text tspan defs clippath lineargradient radialgradient stop
            """.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        sanitizer.AllowedAttributes.Clear();
        sanitizer.AllowedAttributes.UnionWith("""
            lang dir id class title role aria-label style width height src alt colspan rowspan scope span align
            viewbox preserveaspectratio d x y x1 y1 x2 y2 cx cy r rx ry points fill fill-opacity fill-rule
            stroke stroke-width stroke-linecap stroke-linejoin stroke-dasharray stroke-opacity opacity
            transform clip-path clip-rule offset stop-color stop-opacity gradientunits gradienttransform
            text-anchor dominant-baseline font-family font-size font-weight dx dy
            """.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        sanitizer.AllowedAtRules.Clear();
        sanitizer.AllowedAtRules.UnionWith([CssRuleType.Style, CssRuleType.Media, CssRuleType.Supports, CssRuleType.Page]);
        sanitizer.AllowedCssProperties.UnionWith("""
            display grid gap row-gap column-gap grid-template-columns grid-template-rows grid-auto-flow grid-column grid-row
            grid-template-areas grid-area grid-auto-columns grid-auto-rows flex flex-grow flex-shrink flex-basis flex-flow
            flex-wrap flex-direction justify-content justify-items justify-self align-content align-items align-self
            place-items place-content place-self break-before break-after break-inside page-break-before page-break-after
            page-break-inside size print-color-adjust -webkit-print-color-adjust aspect-ratio object-fit object-position
            overflow-wrap hyphens font-variant-numeric box-sizing min-width max-width min-height max-height
            """.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        sanitizer.AllowedSchemes.Clear();
        sanitizer.AllowedSchemes.Add("data");
        sanitizer.FilterUrl += (_, args) =>
        {
            if (!IsPngDataUrl(args.SanitizedUrl))
            {
                args.SanitizedUrl = null;
            }
        };
        return sanitizer;
    }

    private static void CleanAttributes(IElement element)
    {
        foreach (var attribute in element.Attributes.ToArray())
        {
            var allowed = attribute.LocalName switch
            {
                "src" => string.Equals(element.LocalName, "img", StringComparison.Ordinal) && IsPngDataUrl(attribute.Value),
                "style" => IsOfflineCss(attribute.Value),
                "fill" or "stroke" or "clip-path" => IsOfflineCss(attribute.Value) || LocalSvgReference().IsMatch(attribute.Value),
                _ => true
            };

            if (!allowed)
            {
                element.RemoveAttribute(attribute.Name);
            }
        }
    }

    private static bool IsPngDataUrl(string? value) =>
        value?.StartsWith(PngPrefix, StringComparison.OrdinalIgnoreCase) == true &&
        value.AsSpan(PngPrefix.Length).StartsWith("iVBORw0KGgo".AsSpan(), StringComparison.Ordinal) &&
        PngPayload().IsMatch(value.AsSpan(PngPrefix.Length));

    private static bool IsOfflineCss(string css) => !ExternalCss().IsMatch(css);

    [GeneratedRegex(@"[\\<>]|(?:url|src|image|(?:-webkit-)?image-set|paint|element|attr|expression|local)\s*\(|@(?:import|namespace|font-face)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex ExternalCss();

    [GeneratedRegex(@"\Aurl\(#[A-Za-z_][A-Za-z0-9_.-]*\)\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex LocalSvgReference();

    [GeneratedRegex(@"\A[A-Za-z0-9+/]+={0,2}\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)]
    private static partial Regex PngPayload();
}
