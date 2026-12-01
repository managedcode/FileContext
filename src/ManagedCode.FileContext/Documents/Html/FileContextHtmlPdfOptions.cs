namespace ManagedCode.FileContext;

/// <summary>Paper size and optional default page margins in millimeters. CSS @page rules take precedence.</summary>
public sealed record FileContextHtmlPdfOptions(
    string PageSize = "Letter",
    double? TopMillimeters = null,
    double? RightMillimeters = null,
    double? BottomMillimeters = null,
    double? LeftMillimeters = null);
