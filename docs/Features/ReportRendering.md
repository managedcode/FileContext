# Branded reports

`FileContextDocumentService.CreateReportAsync` generates a `FileContextReportResult` containing scoped file references. The caller supplies a title, base file name, ordered blocks, output kinds (`pdf`, `html`, `png`), Letter/A4 page size, portrait/landscape orientation, and server-resolved visual theme. The library never fetches URLs or loads external fonts. A host must resolve and validate remote images before passing base64 PNG/JPEG bytes in an `image` block.

```mermaid
flowchart LR
    A[Host validates input and resolves images] --> B[FileContextReport]
    B --> C[PDF pages]
    B --> D[Self-contained HTML]
    B --> E[PNG chart images]
    C --> F[Scoped IStorage]
    D --> F
    E --> F
```

Block content is JSON:

- `heading`: `title`, optional `subtitle`.
- `text`: `text` with bold spans (`**bold**`), dash bullets, and HTTPS Markdown links.
- `kpi-row`: `items` with entries containing `label`, `value`, optional `change`, and optional `indicator` (`up` or `down`).
- `chart`: `title`, `chartType` (`line`, `bar`, `stacked-bar`, `pie`, `donut`), `labels`, `series` entries with `name` and numeric `values`, optional `xAxis` and `yAxis`.
- `table`: `columns` with `key`, `label`, optional .NET numeric `format`; `rows` as objects; optional `totals` object and `highlightCells` entries with zero-based `row` and column `key`.
- `image`: base64 PNG/JPEG bytes in `base64`, optional `caption`.
- `callout`: `text`.
- `page-break`: omit `content` or pass an empty object.

All requested outputs render in memory before FileContext stores any file. When configured, `MaximumGeneratedFileBytes` applies to the combined size of the outputs. Hosts can also set `MaximumReportInputBytes`, `MaximumReportPages`, and an `OperationTimeout` for rendering and upload. PDF headings can continue onto additional pages, and KPI cards flow onto additional rows and pages as needed. PDF chart and table rows are kept intact across pages, table headers repeat after a page break, and each page has a title, NYWD mark or theme logo, UTC date, and page number. Failures name the block index and type where possible.

Named template and theme persistence, network allowlists, operator authorization, and authenticated download links belong to the host. `AIAgents.App` implements that boundary in its `AgentFiles/Reports` module.

## Offline HTML and static charts

Use file_context_create_text with a .html file name to store UTF-8 HTML. The writer strips scripts, event handlers, remote assets, navigation targets and active elements. Documents can use print styles, CSS Grid, Flexbox, tables, inline SVG geometry and embedded PNG data URLs. Saved HTML uses an offline content policy and a responsive viewport.

Use file_context_create_pdf_from_html with fileName, html and optional printOptions. Letter is the default paper, and A4 is supported. Margins use millimeters, with 12 mm as their default. The sanitized document can set its own print rules with @page and break-before, break-after or break-inside. Chromium applies print CSS, prints backgrounds, embeds fonts and blocks network loading and JavaScript. Install the pinned Playwright Chromium headless shell and operating-system dependencies on the rendering host before invoking this tool.

Use file_context_create_chart with fileName, data and spec. The chart returns one SVG file and one PNG file under unique FileContext paths. Its SVG is static and uses vector paths for labels, allowing either output to travel without fonts or scripts. Chart types include line, area, sparkline, bar, grouped-bar, stacked-bar, horizontal-bar, horizontal-grouped-bar, horizontal-stacked-bar, pie, donut, scatter, combo, heatmap, column-3d, bar-3d, surface-3d and scatter-3d.

Supply named series with values for categorical charts or points with x, y and z for scatter. Pie and donut use one nonnegative series. Heatmaps and surfaces use one series per matrix row. For combo charts, mark each series as bar or line and supply at least one of both. The left axis uses yFormat and the right axis uses rightYFormat. Axis formats are number, thousands, currency or $, and percent or %. Percent inputs are fractions. The spec also controls axis labels, title, legend, dimensions and theme. Use each series color to override the default palette.
