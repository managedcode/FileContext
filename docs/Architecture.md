# Architecture

ManagedCode.FileContext is a narrow adapter between ManagedCode.Storage and Microsoft Agent Framework. It keeps storage-provider choice outside the package while adding agent-ready file and Markdown graph context.

## System map

```mermaid
flowchart LR
  Agent["Microsoft Agent Framework agent"]
  Provider["FileContextProvider"]
  BuiltIn["FileAccessProvider"]
  Extended["FileContext tools"]
  Adapter["ManagedCodeStorageFileStore"]
  Service["FileContextService"]
  Storage(("IStorage"))
  Markdown["ManagedCode.MarkdownLd.Kb"]

  Agent --> Provider
  Provider --> BuiltIn
  Provider --> Extended
  BuiltIn --> Adapter
  Extended --> Service
  Service --> Adapter
  Adapter --> Storage
  Service --> Storage
  Service --> Markdown
```

## Invocation flow

```mermaid
sequenceDiagram
  participant Caller
  participant Agent
  participant Provider as FileContextProvider
  participant Tool as File tool
  participant Store as ManagedCodeStorageFileStore
  participant Storage as IStorage

  Caller->>Agent: Run with user request
  Agent->>Provider: InvokingAsync
  Provider-->>Agent: instructions plus standard and extended tools
  Agent->>Tool: selected tool call
  Tool->>Store: normalized relative path
  Store->>Storage: stream or metadata operation
  Storage-->>Store: provider-neutral result
  Store-->>Tool: bounded result
  Tool-->>Agent: observable content or metadata
  Agent-->>Caller: final response
```

## Modules and contracts

- [`ManagedCodeStorageFileStore`](https://github.com/managedcode/FileContext/tree/main/src/ManagedCode.FileContext) implements Microsoft `AgentFileStore` over `IStorage`. It owns path normalization, prefix isolation, direct-child projection, bounded full reads, and regex scanning.
- [`FileContextProvider`](https://github.com/managedcode/FileContext/tree/main/src/ManagedCode.FileContext) composes the Microsoft `FileAccessProvider` with package-owned read-range, metadata, and Markdown graph tools.
- [`IFileContext`](https://github.com/managedcode/FileContext/tree/main/src/ManagedCode.FileContext) is the direct application API for bounded range reads, metadata, graph search, and graph export.
- [`FileContextService`](https://github.com/managedcode/FileContext/tree/main/src/ManagedCode.FileContext) streams line windows and metadata, loads scoped Markdown through `IStorage`, builds a Markdown-LD knowledge graph, and maps results to package-owned records.
- [`FileContextServiceCollectionExtensions`](https://github.com/managedcode/FileContext/tree/main/src/ManagedCode.FileContext) is the composition root for default and keyed `IStorage` registrations.

`FileContextService` exceeds the 200-line type limit across its partial declarations. It keeps the existing file and PDF contracts on the same public facade, with separate source files for the PDF and file-listing entry points.

## Dependency rules

```mermaid
flowchart TD
  Product["ManagedCode.FileContext"] --> StorageCore["ManagedCode.Storage.Core"]
  Product --> AgentFramework["Microsoft.Agents.AI"]
  Product --> MarkdownLd["ManagedCode.MarkdownLd.Kb"]
  Product --> Extensions["Microsoft.Extensions.*"]
  Tests["ManagedCode.FileContext.Tests"] --> Product
  Tests --> FileSystem["ManagedCode.Storage.FileSystem"]
  Tests --> LlmTestServer["ManagedCode.LlmTestServer"]
```

- Product code may depend on `ManagedCode.Storage.Core` but never a concrete provider. PDF inspection uses PdfPig; page rasterization uses the Apache-2.0 PdfPig Skia renderer and returns bounded PNG content to the host.
- Tests own concrete filesystem storage, LlmTestServer hosting, and OpenAI-compatible protocol dependencies.
- Microsoft owns the standard file-access tool names and behavior. This package adapts storage and adds only complementary tools.
- File contents remain untrusted data and are never elevated to system instructions.

## Operational limits

PDF callers share `FileContextPdfProcessor`, acquiring a permit before reading or downloading the
source and retaining it through parsing/rendering when the host sets `MaximumConcurrentPdfOperations`.
`FileContextPdfRenderDocument` exposes page count and sequential page rendering from one parsed PDF;
dispose it after the batch. The low-level synchronous image helpers remain caller-scheduled APIs.

PDF rasterization ships the native HarfBuzz assets for Linux. If Skia cannot read its default system font, the page factory uses the bundled Noto Sans as its fallback and removes the temporary font file when the render document is disposed.

PDF text, page rendering and embedded-image APIs accept bounded seekable streams. Storage-backed PDF tools retain seekable local `FileStream`/`MemoryStream` inputs but asynchronously stage other streams, including seekable cloud streams, to an automatically deleted temporary file. PdfPig's synchronous byte reads and seeks then remain local, without blocking on repeated network ranges. `PdfSourceStagingMode.TemporaryFile` also stages local inputs. `PdfSourceBufferBytes` bounds every copy read and `PdfTemporaryDirectory` optionally selects an existing host directory. No whole-document managed array is created. Native raster decoding has a separate per-page source-image pixel budget; lowering output scale does not reduce source bitmap allocation.

Hosts can configure bounds for large operations through `IOptions<FileContextOptions>`: PDF source/page/image budgets, full-read bytes, range bytes, files scanned, bytes per searched file, matches per file, total search results, graph documents, graph source bytes, and exported graph characters. Non-seekable cloud streams are supported by sequential streaming.

## Start here

- Behavior: [file context feature](Features/file-context.md)
- Public API: [API overview](API/index.md)
- Setup: [development setup](Development/setup.md)
- Safety model: [security](Security.md)
- Verification: [testing](Testing/index.md)

## Generated documents

`FileContextDocumentService` shares `ManagedCodeStorageFileStore` with standard navigation and bounded reads. It creates new UTF-8 text/CSV, XLSX workbooks, paginated PDF documents, branded report PDF/HTML/chart PNG output, and offline HTML/CSS and static chart documents under unique relative paths. The rich-document path uses an HTML/CSS allowlist, in-process PDF rendering with PdfPecker, and Skia vector and raster drawing without network assets. Report rendering uses an embedded Noto Sans font and Skia, receives host-resolved image bytes, and never makes network requests. See [branded reports](Features/ReportRendering.md). `FileContextDocumentTools` supplies the same native functions to FileContextProvider or a host-owned tool registry.

```mermaid
flowchart LR
  Provider[FileContextProvider] --> Tools[FileContextDocumentTools]
  Host[Host native and JavaScript tools] --> Tools
  Tools --> Documents[FileContextDocumentService]
  Documents --> Writers[CSV OpenXml PdfPig Skia report renderer]
  Documents --> Store[ManagedCodeStorageFileStore]
  Store --> Storage[IStorage]
```

## Native workbook reads

`FileContextDocumentService` opens XLSX packages read-only from the scoped storage adapter. Local seekable streams can be read directly when the host has left the source budget unset. Other streams and reads with a configured source budget are staged before parsing.
`FileContextWorkbookReader` maps worksheets and cell rectangles into package-owned result records.
It preserves coordinates and stored types without evaluating formulas or accessing external links.
The same service opens DOCX packages read-only and streams bounded paragraph text through
`FileContextDocxReader`, returning a cursor for later paragraph windows.

```mermaid
flowchart LR
  Provider[FileContextProvider] --> Tools[Workbook metadata and range tools]
  Tools --> Documents[FileContextDocumentService]
  Documents --> Store[Scoped storage adapter]
  Documents --> Reader[Read-only Open XML reader]
  Reader --> Result[Sparse cells with coordinates and cached values]
```
