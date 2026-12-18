# Exporting

`KumikoUI.Core` exports what a grid shows as CSV, the optional `KumikoUI.Export.Excel` package as an Excel
workbook (`.xlsx`), and `KumikoUI.SkiaSharp` as a paginated PDF document. All three build on the same
format-neutral core (`IKumikoExporter`, `KumikoExportOptions`, `KumikoExportSnapshot`). The design is in
[specs/105-export.md](specs/105-export.md); the clipboard's tab-separated text ([README](../README.md#keyboard)) uses
the same column order and escaping.

The exporter writes to a `Stream` and never touches the file system or shows a dialog: choosing where the bytes go
is the app's job (see [Saving the file](#saving-the-file)). Only the grids' `PrintAsync` writes a temporary file, for
the platform's print dialog (see [Printing](#printing)).

These exports write the data. To draw the grid itself as a PNG, as the user sees it, use `ExportToImageAsync` on the
grid or `KumikoImageExporter` in `KumikoUI.SkiaSharp` (1.1.0-preview.2, #402); see
[Exporting an image](../README.md#exporting-an-image) in the README.

## Contents

- [A first export](#a-first-export)
- [What is exported](#what-is-exported)
- [CSV options](#csv-options)
- [Culture and values](#culture-and-values)
- [Formula injection](#formula-injection)
- [Per-cell control and styles](#per-cell-control-and-styles)
- [Excel](#excel)
- [PDF](#pdf)
- [Printing](#printing)
- [Async, cancellation and progress](#async-cancellation-and-progress)
- [Saving the file](#saving-the-file)
- [Writing another format](#writing-another-format)
- [Performance](#performance)

## A first export

```csharp
// On the UI thread (or whichever thread owns the source).
await using var file = File.Create(path);
await grid.DataSource.ExportToCsvAsync(file);

string csv = grid.DataSource.ExportToCsvString();   // small data, synchronous, no byte order mark
```

With no options the export writes what the user sees: the rows that pass the filters in the grid's sort order, the
visible columns in the order they are drawn, a header row, the group and table summaries, and the cells as display
text (the column's `Format` in the grid's culture).

## What is exported

`KumikoExportOptions` is an immutable record; the defaults are in the first column.

| Option | Default | Meaning |
|---|---|---|
| `Rows` | `Filtered` | `Filtered`: every row passing the filters, sorted and grouped as in the grid, including the rows and summaries of collapsed groups. `Visible`: exactly the rows in the grid's flat view (a collapsed group contributes only its header). `Selected`: the rows of `Selection`, in view order. `All`: every item of the source in source order, ignoring filters, sorting, grouping and summaries. |
| `Selection` | `null` | Required for `Selected`: `KumikoExportSelection.FromItems(items)`, `FromRows(visibleRows)` (the input of `KumikoTsvFormatter.Format`) or `FromSelection(model)` (read when the export starts). Matching is by item reference; duplicates and group rows are ignored. A group header is written for a group that has selected rows. Summaries are not written for a selection. |
| `Columns` | `null` | An explicit list of columns, in this order, hidden or valueless ones included. `null`: the visible columns in pane order (left-frozen, scrolling, right-frozen). |
| `IncludeHiddenColumns`, `ColumnFilter` | `false`, `null` | Applied when `Columns` is `null`. Image, Template and selection columns, and columns drawn by a custom renderer with no property and no `ValueAccessor`, are skipped unless listed in `Columns`. |
| `IncludeHeaders`, `HeaderSelector` | `true`, `null` | The header row and the header text of a column (default `KumikoColumn.Header`). |
| `GroupLayout` | `Rows` | `Rows`: a group header row (`Header: Key (count)` plus the caption summary), the group's rows, then its summary rows. `Columns`: no group rows; one leading column per grouping level holds the group's key text (right for pivot tables and re-import). `None`: ignore grouping. |
| `IncludeSummaries` | `null` | `null` means "when `GroupLayout` is `Rows`". Table summaries are written at the top or the bottom as in the grid; group summaries only with the `Rows` layout. A summary value goes in the column whose `PropertyName` matches (ignoring case), with the label the grid shows; several aggregates of one property are joined as the grid joins them. The summary title goes in the first column when it has no value. |
| `ValueMode`, `Culture`, `ReadOnCallerThread` | `Auto`, `null`, `false` | See below. |

The snapshot is taken on the source's thread and freezes row membership and order. It reads nothing from the live
grid afterwards, so sorting, filtering or replacing the items while the export runs does not change the output.
Values are read as the rows are written; an item that changes meanwhile shows its value at that moment.

## CSV options

`KumikoCsvOptions` (how the file is written) is given to `ExportToCsvAsync`, `ExportToCsvString` or
`new KumikoCsvExporter(options)`.

| Option | Default | Meaning |
|---|---|---|
| `Delimiter` | `,` | One character, not a quote, CR or LF. |
| `UseCultureListSeparator` | `false` | Use the export culture's list separator instead (`;` in de-DE, fr-FR and tr-TR), which Excel in that locale expects when it opens a `.csv`. |
| `LineEnding`, `EndWithLineEnding` | `\r\n`, `true` | RFC 4180 line endings; the last row ends with one too. |
| `Encoding`, `EmitByteOrderMark` | UTF-8, `true` | Excel needs the byte order mark to read non-ASCII UTF-8 when it opens a `.csv` directly. Turn it off for strict machine consumers. |
| `QuoteAllFields` | `false` | Quote every field; an empty one is written `""`. |
| `FormulaInjection` | `Prefix` | See below. |
| `NullText` | empty | Text for a `null` value in a data row. |

Fields are quoted when they contain the delimiter, a double quote, a carriage return or a line feed, or start or end
with a space; an embedded quote is doubled. The escaping is the code the clipboard uses
(`KumikoTsvFormatter.EscapeField` with a tab delimiter), so copy and export agree.

## Culture and values

Display text uses `KumikoExportOptions.Culture`, else `KumikoSource.Culture`, else the current culture. It is read
once when the export starts, so a thread culture that changes mid-export has no effect. Group key text is the text
the grid shows.

`ValueMode`:

- `DisplayText`: what the grid shows (numbers and dates as the column's format and the culture write them).
- The display text is the one the grid shows, so a `Time` or `DateTime` column without a `Format` is written as a short
  time or a short date and time, and a `Sparkline` column as the description of its values (in both modes: a series has no
  raw text).
- `RawValue`: invariant, round-trippable text: numbers with `R`, `DateTime` and `DateTimeOffset` as ISO 8601,
  `DateOnly` as `yyyy-MM-dd`, `TimeOnly` and `TimeSpan` in their invariant forms, booleans as `true` and `false`.
- `Auto` (default): the format decides: display text for CSV (a CSV for a person who opens it in Excel wants what the
  grid showed; pick `RawValue` for a CSV another program reads) and typed values for Excel.

## Formula injection

A cell that starts with `=`, `+`, `-`, `@`, a tab or a carriage return is read as a formula by Excel, LibreOffice and
Google Sheets, and exported data is often user-supplied (OWASP "CSV Injection"). With `FormulaInjection.Prefix` (the
default) the CSV writer puts a single quote in front of such a **string** value (and of group key text, summary titles
and values of other reference types, whose text comes from `ToString`). Numbers, dates, booleans and headers are never
altered: a negative number stays `-5`.

The cost is a visible `'` on a legitimate string such as a phone number `+49 171 ...` in Excel. Use
`FormulaInjection.None` for a consumer that is not a spreadsheet. There is deliberately no "looks like a number"
heuristic: guessing would weaken a security control.

## Per-cell control and styles

The options so far choose rows, columns and column-level formats. For one cell at a time (mask an account number,
write "N/A" for an empty value, skip a cell, keep the red background a `CellStyleResolver` puts on an overdue
invoice) `KumikoExportOptions` has four more members:

```csharp
var options = new KumikoExportOptions
{
    // Run for every cell of every kind of row, just before a format writes it.
    ExportingCell = cell =>
    {
        if (cell.RowKind == KumikoExportRowKind.Data && cell.Column?.PropertyName == "Account")
            cell.Text = "****" + cell.Text[^4..];                 // the masked text, in every format
        if (cell.RowKind == KumikoExportRowKind.Data && cell.Column?.PropertyName == "Notes" && cell.Text.Length == 0)
            cell.Text = "N/A";
    },
    // Carry the grid's own conditional colors into the Excel and PDF files.
    ApplyCellStyles = true,
    CellStyleResolver = grid.GridStyle.CellStyleResolver,
    RowStyleResolver = grid.GridStyle.RowStyleResolver,
};
await grid.DataSource.ExportToExcelAsync(file, options);
```

`KumikoExportingCell` is one instance reused for every cell of an export, so a million cells allocate nothing for it:

| Member | Meaning |
|---|---|
| `RowKind`, `DataItem`, `Column`, `ColumnIndex`, `FormatName` | What is being written: the row's kind (`Header`, `Data`, `GroupHeader`, `GroupSummary`, `TableSummary`), the item of a data row, the grid column (`null` for a group key column and a group header's title), the index in `KumikoExportSnapshot.Columns`, and `"CSV"`, `"Excel"` or `"PDF"`. |
| `Value`, `Text` | What the cell holds; assign to change it (see below). |
| `Style` | The cell's `KumikoCellStyle` (background, text color, font, alignment; padding is not written). Only used with `ApplyCellStyles`, by Excel and PDF. |
| `Skip` | Write an empty cell. The row and column structure does not change, so Excel's used range and the PDF's column bands stay as planned. A style still paints the empty cell. |

**Value versus text.** Excel in the default raw mode writes `Value` as a typed cell; CSV, PDF and display-text Excel
write `Text`. Set only `Value` and the text is recomputed from it (invariant text in raw mode, the column's `Format`
otherwise). Set only `Text` and the cell becomes a text cell with that text, even in raw mode, so `cell.Text = "N/A"`
on a number column writes the string. Set both and both are written as given. A cell whose value you change is no longer
the summary the grid computed, so it takes Excel's General format.

**Which cells.** Every cell of the header, data, group summary and table summary rows, empty ones included (so an empty
summary cell can be filled). A group header row has one cell, the title, in the first column. With
`GroupLayout = Columns` the leading key columns have no grid column (`Column` is `null`).

**Styles.** `ApplyCellStyles` is off by default; CSV ignores styles either way. With it on, a data cell's starting
`Style` is what the grid would draw: the cell resolver's style over the column's `CellStyle`, with the row resolver's
background, text color and font under both (the order the screen uses). A `KumikoSource` does not hold the style, so the
resolvers are passed in the options (`grid.GridStyle.CellStyleResolver` and `RowStyleResolver`; a host can also read them
from its `GridStyle` property). The callback can replace the style, merge with it (`KumikoCellStyle.Merge`) or set `null`;
the starting instance can be shared, so assign a new one instead of changing it. The header, group and summary rows start
without a style and keep their own look unless the callback sets one.

- **Excel.** Background becomes the cell's fill, text color and font the font (family, size in points as grid pixels times
  0.75, bold, italic), alignment the alignment, on top of the column's number format, so a styled number is still a number.
  Equal styles share one cell format. Because the formats are only known after the sheet has been streamed, the style
  sheet (`xl/styles.xml`) is written after the sheet in the package when `ApplyCellStyles` is on; readers do not care
  about the order, and the Open XML SDK validator passes. Excel allows 512 fonts and 64,000 cell formats in a workbook; a
  cell whose style would pass a limit keeps the look of its column and kind of row (the export does not fail).
- **PDF.** Background, text color, font and alignment are drawn over the table's own look. Cell fonts are in grid pixels
  and scaled by `GridUnitScale` and the column shrink, like the column `CellStyle`. Rows have one fixed height (from the
  style's fonts): a larger cell font is clipped unless `WrapText` is on.

**Threading.** The callback and the resolvers run where the values are read: on a thread-pool thread by default, and on
the calling thread with `ReadOnCallerThread`. A callback or resolver that touches UI state or objects that are not
thread-safe must set `ReadOnCallerThread`. They are called once per cell and pass over the rows; the PDF exporter reads
the rows twice with `WrapText` and `MeasurePageCount`, so keep them deterministic. An exception from either surfaces
from the export call unchanged.

## Excel

The `KumikoUI.Export.Excel` package adds `ExportToExcelAsync` and `KumikoXlsxExporter` (an `IKumikoExporter`, so code
that picks a format at run time treats it like CSV). It writes one sheet, row by row, through the BCL's `ZipArchive`
and plain XML text: no third-party dependency, no reflection, trimming and Native AOT safe.

```csharp
await using var file = File.Create(path);
await grid.DataSource.ExportToExcelAsync(file, xlsx: new KumikoXlsxOptions { SheetName = "Orders", Title = "Orders" });
```

`KumikoExportOptions` chooses the rows and columns as for CSV. With `ValueMode = Auto` (the default) the cells are
typed:

| Value | Cell |
|---|---|
| `int`, `long`, `decimal`, `double` and the other numbers | a number, in the number format the column's `Format` maps to |
| `bool` | a boolean |
| `DateTime`, `DateOnly` | a date (1900 date system; dates before 1900 are written as the grid's text) |
| `DateTimeOffset` | its clock time in its own offset, as the grid shows it |
| `TimeOnly`, `TimeSpan` | a time, and an elapsed time `[h]:mm:ss` (a negative duration is written as text) |
| `string`, enums and anything else | text (an inline string: Excel never evaluates it, so `=1+2` stays text) |

The format mapping covers the .NET standard formats `N`, `F`, `D`, `C`, `P`, `E`, `G` with or without a precision,
custom numeric formats made of `0 # . , %`, exponents, literals and up to three sections, and date and time patterns
(`d`, `D`, `f`, `F`, `g`, `G`, `M`, `s`, `t`, `T`, `Y` and custom ones such as `yyyy-MM-dd`, `HH:mm` or `dd MMM yyyy`).
Currency symbols and patterns, percent patterns, separators and month names come from the export culture (with a
locale prefix for names). A format Excel cannot show exactly (`X`, per mille, eras, offsets, a 12-hour clock without
AM/PM, a one-digit year, more than three fraction digits, or a number format such as `C2` on a date) writes the grid's display text instead, so the sheet never
shows a different value than the grid. Excel draws digit grouping and the decimal separator in the reader's locale.
`ValueMode = DisplayText` writes every cell as the grid's text.

`KumikoXlsxOptions`:

| Option | Default | Meaning |
|---|---|---|
| `SheetName` | "Sheet1" | Made valid for Excel: `[ ] : * ? / \` and control characters removed, no leading or trailing apostrophe, at most 31 characters, "History" gets an underscore. |
| `FreezeHeader` | `true` | Freeze the header row and the columns frozen at the left of the grid. |
| `AutoFilter` | `true` | Filter and sort buttons on the header row. |
| `ColumnWidths` | `FromGrid` | `FromGrid`: the grid's `Width` in Excel's character units. `Fixed`: Excel's default width. |
| `ApplyColumnAlignment` | `true` | Center and right `TextAlignment` on the cells and the header. |
| `UseGridColors`, `Style` | `false`, `null` | Header, group header and summary rows in the colors of `Style` (pass the grid's `GridStyle`) instead of plain bold. |
| `Title`, `Author` | `null` | The workbook's document properties. |

Group headers (`GroupLayout = Rows`) become rows with outline levels, so Excel shows collapsible groups with the button
on the group header row; summary rows follow their group. A sum, average, minimum or maximum takes the
column's number format; a count or a custom summary uses Excel's General format (a count of a currency column is not
currency). Excel's limits are checked before any byte is written: more than
1,048,576 rows (the header and summaries included) or 16,384 columns throws `ArgumentException`; text over 32,767
characters is cut. Characters XML cannot hold (control characters other than tab, CR and LF) are removed.

## PDF

`KumikoUI.SkiaSharp` (which every host already references) adds `ExportToPdfAsync` and `KumikoPdfExporter` (an
`IKumikoExporter`: "PDF", `.pdf`, `application/pdf`). It draws paginated pages with SkiaSharp's PDF backend, through
the same text code the grid draws with on screen: registered fonts, the fallback families for characters a font lacks,
and emoji shaping, so the PDF covers the same characters the grid shows.

```csharp
using KumikoUI.SkiaSharp.Export;

await using var file = File.Create(path);
await grid.DataSource.ExportToPdfAsync(file, pdf: new KumikoPdfOptions
{
    Header = "{title} - {date}",
    Metadata = new KumikoPdfMetadata { Title = "Orders" },
    Style = KumikoPdfStyle.FromGridStyle(grid.GridStyle),   // or KumikoPdfStyle.Print (the default)
});
```

`KumikoExportOptions` chooses the rows and columns as for the other formats; cells show the display text in the export
culture. The page is a table with its own layout, independent of the grid's renderer (no viewport, no frozen panes,
no scrolling):

- The column header row (bold) is printed at the top of every page (`RepeatHeader`).
- Group header rows are indented by their level. A page that starts inside a group begins with that group's header,
  and its enclosing groups' headers, followed by "(continued)" (`RepeatGroupHeader`). A group header is never the last
  row of a page.
- Group and table summary rows are printed in their own colors; a summary title runs on over the empty cells after it.
- A column's `TextAlignment` is honored, and a left-aligned numeric column is printed right-aligned. A column's static
  `CellStyle` (font, text and background color, alignment) applies to its data cells. The grid's cell and row style
  resolvers apply with `ApplyCellStyles`, and `ExportingCell` can restyle any cell
  ([Per-cell control and styles](#per-cell-control-and-styles)).
- Image, Template and Selection columns (as for every format), ProgressBar columns and action-button columns are
  skipped unless listed in `KumikoExportOptions.Columns`.
- Text that does not fit its cell ends with an ellipsis, unless `WrapText` is on; then rows grow to fit their text.

`KumikoPdfOptions`:

| Option | Default | Meaning |
|---|---|---|
| `PageSize` | `A4` | `KumikoPageSize.A4`, `Letter`, `Legal` or `Custom(width, height)`, in points (1/72 inch). |
| `Orientation` | `Auto` | `Auto`: portrait unless the columns at their grid widths are wider than a portrait page, then landscape. `Portrait`, `Landscape`. |
| `Margins` | 36 | In points: one number for every side, or `new KumikoPageMargins(left, top, right, bottom)`. |
| `ColumnFitting` | `ShrinkToFit` | `ShrinkToFit`: the widths are scaled down (no column below its `MinWidth`) and the text with them, down to `MinFontScale` (0.7); a table that needs more is split as with `SplitColumns`. `SplitColumns`: the columns keep their widths and are split into bands that each fit the page, the first `RepeatColumns` (1) repeated on every band; each slice of rows is printed band by band. `Fixed`: the widths are kept and the table is cut off at the right margin. |
| `WrapText`, `MeasurePageCount` | `false`, `false` | Wrap cell text and grow rows. The page count is then not known before the pages are written, so `{pages}` is empty and the default footer is "Page n"; `MeasurePageCount` measures every row in a first pass (reading every value twice) so it is known. |
| `RepeatHeader`, `RepeatGroupHeader` | `true`, `true` | See above. |
| `Header`, `Footer` | none, "Page {page} of {pages}" | Text centered above and below the table on every page. `{page}`, `{pages}`, `{date}` (today as a short date in the export culture) and `{title}` (`Metadata.Title`) are replaced. A `null` footer uses `KumikoStrings.ExportPageFooter` (or `ExportPageFooterWithoutCount`) of the source; an empty string prints none. |
| `Style` | `KumikoPdfStyle.Print` | Fonts, colors, padding, grid lines and group indent in points. `Print` is black on white with light gray header and group rows in 9 point text; `FromGridStyle(style)` takes the fonts (scaled by `GridUnitScale`, 0.75 points per grid unit) and colors of a grid's `KumikoStyle`. Adjust either with `with`. |
| `Metadata` | none | `KumikoPdfMetadata`: title, author, subject, keywords, creator, creation and modification dates. |
| `MaxPages` | 10,000 | When the page count is known up front (always, unless `WrapText` without `MeasurePageCount`), a larger export throws `ArgumentException` before any byte is written; otherwise `InvalidOperationException` when the next page would pass it. |

Column widths come from the columns' `Width` (grid units, 0.75 points each). Without `WrapText` every row has the same
height (one line of the largest table font plus `CellVerticalPadding` above and below), so the page count is known
before the first page is written and `{pages}` costs nothing: it is counted from the row kinds alone
(`KumikoExportSnapshot.GetRowKind` and `GetRowLevel`), without reading a value.

"(continued)" and the default footers come from the source's `KumikoStrings` (`ExportGroupContinued`,
`ExportPageFooter`, `ExportPageFooterWithoutCount`), so they follow the grid's localization.

**Fonts.** A family registered with `SkiaFontRegistrar` is used by name in `KumikoPdfStyle` (or a column's `CellStyle`
font), then the system's, as on screen. The fonts used are embedded in the PDF as subsets (only the glyphs drawn), so
the file looks the same on every reader. Embedding a font is redistributing it: make sure its license allows that.
A bold or italic style the font family has no face for is synthesized and embedded as a Type 3 font.

**Threading and memory.** The exporter keeps its own Skia resource cache for the export, separate from the
control's per-frame cache, and disposes it at the end; the grid's render path is not involved, so exporting adds
nothing to a frame. Rows are read and pages drawn on a thread-pool thread (or on the calling thread in chunks with
`ReadOnCallerThread`); one page of rows is held at a time and the encoded PDF is sent to the destination in 64 KB
writes. Skia keeps a little state per page until the document ends (the page tree and the glyphs used), which is
why `MaxPages` exists. Cancellation is checked between pages and every 256 rows.

**RTL.** Pages are laid out left to right; right-to-left layout follows the grid's own RTL support.

## Printing

`PrintAsync` on the MAUI and Uno `KumikoDataGrid` prints the PDF above through the platform's print dialog, so an
app does not write the platform plumbing itself:

```csharp
if (grid.CanPrint)
{
    var result = await grid.PrintAsync(
        options: null,                                       // what the grid shows; or KumikoExportOptions
        pdf: new KumikoPdfOptions { Metadata = new KumikoPdfMetadata { Title = "Pick list" } },
        jobName: null,                                       // the PDF title, else KumikoStrings.PrintJobName
        progress: progress,
        cancellationToken: token);
}
```

The grid exports the PDF to a temporary file in `Path.GetTempPath()` (a large report never sits in memory), hands it
to its `PrintService` (`IKumikoPrintService`) and deletes the file when the service is done, on success, cancellation
and failure. `progress` covers the export; the dialog is modal and reports only its outcome, a `KumikoPrintResult`:
`Printed`, `Canceled` (the user closed the dialog), `NotSupported` or `Failed`. The job name is `jobName`, else the
PDF's `Metadata.Title`, else `KumikoStrings.PrintJobName` ("Data grid"), so it follows the localization.

| Platform | Print service | Notes |
|---|---|---|
| iOS, Mac Catalyst (MAUI), iOS (Uno) | `UIPrintInteractionController` | The PDF file is the printing item. On iPad and the Mac the panel opens from the grid's bounds. |
| Android (MAUI, Uno) | `PrintManager` | A `PrintDocumentAdapter` copies the PDF to the print framework, which paginates and previews it. No permission or manifest entry. |
| Windows (MAUI, Uno WinAppSDK) | WinUI printing (`PrintManager`, `PrintDocument`) | WinUI prints XAML elements, not documents, so each page is rasterized with `Windows.Data.Pdf` at 150 dpi when the preview or the printer asks for it. |
| Uno WebAssembly | The browser's print dialog | The PDF is loaded into a hidden frame from a blob URL and printed with the browser's PDF viewer. The browser does not say whether the user printed, so the result is `Printed` once the dialog opened. A Content Security Policy must allow `data:` module scripts (the print script is imported from one). |
| Uno desktop (Skia on Windows, macOS, Linux) | none | No print API is common to the three systems: `PrintService` is `null`, `CanPrint` is `false` and `PrintAsync` returns `NotSupported`. |

`NotSupported` is returned, never thrown. Assign your own `IKumikoPrintService` to `PrintService` to print where
there is no default (for example by opening the PDF in the desktop's viewer) or another way (a server print queue),
or `null` to turn printing off. `CanPrint` is `PrintService?.IsSupported == true`; read it when you show a Print
button, since the answer can change when the grid moves to another window. `PrintCommand` (`ICommand`, parameter
ignored) prints with the default options for a toolbar button bound in XAML and can execute while `CanPrint`.

- **Threading.** Call `PrintAsync` on the UI thread, as any export: the rows are copied there, and the service is
  called back on the same context, because print dialogs belong to the UI thread.
- **Cancellation.** The token cancels the export (`OperationCanceledException`). Once the dialog is open it cannot be
  closed from code; the task completes with the user's choice.
- **Preview.** The macOS, Windows and Android dialogs show their own preview; the grid adds no preview UI.
- **Without a grid.** `KumikoSource.PrintAsync(printService, exporter, jobName, ...)` (`KumikoPrintExtensions` in
  KumikoUI.Core) is the same flow with any `IKumikoExporter` and service.
- The PDF options (see the table above) apply to the printed pages too.

## Async, cancellation and progress

```csharp
var progress = new Progress<KumikoExportProgress>(p => status.Text = $"{p.RowsWritten} of {p.TotalRows}");
await grid.DataSource.ExportToCsvAsync(stream, progress: progress, cancellationToken: token);
```

- Call it on the thread that owns the source (the UI thread). The rows are copied before the first `await`; reading
  the values and writing then continue on a thread-pool thread, so the UI stays responsive. The item getters must be
  thread-safe for that; if an item is bound to UI state, set `ReadOnCallerThread = true` to read on the calling
  thread in chunks of about 2,000 rows with a yield (and a flush of the buffered text) in between.
- The token is checked every 256 rows. A canceled export throws `OperationCanceledException` and leaves the stream
  with partial content: discard it.
- `progress` is called at most every 1% of the rows and every 100 ms, and once at the end; `TotalRows` is known up
  front (the header row is not counted).
- `ArgumentException` (invalid combination: `Rows = Selected` without a `Selection`, no column to write, a delimiter
  that is a quote or a line break) is thrown before any byte is written.
- The destination is never closed or disposed, and need not be seekable. It is written from its current position.
- An exception from a `ValueAccessor` or a property getter surfaces unchanged.
- `Expression`, `ValueComputer` and `IsUnbound` columns export the value the grid shows. An expression or computer that fails for a row writes an empty cell (or the value an `UnboundValueRequested` handler supplies); it does not stop the export.

## Saving the file

The grid has no save dialog. Export to a `MemoryStream` for modest sizes or to a temporary file for large ones, then
hand it to the platform. Neither snippet is compiled in the libraries.

.NET MAUI with CommunityToolkit.Maui `FileSaver`:

```csharp
await using var stream = new MemoryStream();
await grid.DataSource.ExportToCsvAsync(stream, cancellationToken: ct);
stream.Position = 0;
var result = await FileSaver.Default.SaveAsync("orders.csv", stream, ct);
if (!result.IsSuccessful) { /* canceled or failed */ }
```

Without that package, write to `FileSystem.CacheDirectory` and use `Share.Default.RequestAsync(new ShareFileRequest { ... })`
(what the MAUI sample does).

Uno Platform with `FileSavePicker` (on the WinAppSDK head, initialize it with the window handle first):

```csharp
var picker = new FileSavePicker { SuggestedFileName = "orders" };
picker.FileTypeChoices.Add("CSV", new List<string> { ".csv" });
var file = await picker.PickSaveFileAsync();
if (file is null) return;
await using var stream = await file.OpenStreamForWriteAsync();
stream.SetLength(0);
await grid.DataSource.ExportToCsvAsync(stream, cancellationToken: ct);
```

Both sample apps have an Export page that does this, for CSV, for Excel (`.xlsx`, media type
`application/vnd.openxmlformats-officedocument.spreadsheetml.sheet`) and for PDF (`.pdf`, `application/pdf`; add
`"PDF document", new List<string> { ".pdf" }` to the picker's `FileTypeChoices` and call `ExportToPdfAsync`).

## Writing another format

An exporter implements `IKumikoExporter` (`FormatName`, `FileExtension`, `MediaType`, `ExportAsync`). It takes a
`KumikoExportSnapshot` on the calling thread and writes its row stream:

```csharp
public async Task ExportAsync(KumikoSource source, Stream destination, KumikoExportOptions? options = null,
    IProgress<KumikoExportProgress>? progress = null, CancellationToken cancellationToken = default)
{
    var snapshot = KumikoExportSnapshot.CreateForFormat(source, options, KumikoExportValueMode.RawValue, FormatName);
    // snapshot.Columns: header, Format, Width, TextAlignment, ColumnType, IsFrozen; group key columns come first
    await snapshot.ForEachRowAsync(row =>
    {
        // row.Kind, row.Level (outline depth), row.Cells[i].Value (typed) and .Text
    }, flushAsync: null, progress, cancellationToken);
}
```

- `KumikoExportSnapshot.Create` validates the options and copies the rows, groups and computed summaries.
  `autoValueMode` is what `KumikoExportValueMode.Auto` stands for in your format; `snapshot.ValueMode` is the
  resolved mode.
- `Rows` is the lazy stream: the header row (`Kind = Header`), top table summaries, then data, group header, group
  summary rows, then bottom table summaries. One `KumikoExportRow` instance is reused for every row; a cell is
  `{ Value, Text }` (`Value` is the typed value for data rows and the text for header and title cells).
- `ForEachRowAsync` adds the async contract: pool-thread or chunked caller-thread reads, cancellation every 256 rows,
  throttled progress. A writer that buffers passes `flushAsync` so a caller-thread export can send its buffer between
  chunks.
- `FormatDisplayText(value, column)` gives the display text of a value, for a typed writer whose number format cannot
  express the column's `Format`.
- `snapshot.TotalRows`, `FrozenColumnCount`, `Culture` and `Options` complete the picture. A writer that wants
  `ExportingCell` to know its name creates the snapshot with `KumikoExportSnapshot.CreateForFormat(source, options,
  autoValueMode, FormatName)`; the callback and the styles are applied as the rows are enumerated, so a cell's `Text`,
  `Value`, `IsSkipped` and `Style` are already final when the writer reads them. `GetRowKind(i)` and
  `GetRowLevel(i)` give the shape of a row (header row not counted) without reading a value, for a paged writer that
  counts its pages before writing the first one.

## Performance

CSV is written row by row through a buffer of about 64 KB: memory use does not grow with the row count beyond the
snapshot (one reference and a small struct per row, about 40 bytes). A 100,000-row by 10-column export allocates a
few tens of megabytes in all (the cell texts) and retains none of it; the unit tests assert a bound. Prefer a file
stream over a `MemoryStream` for very large exports so the output is not held either.

The Excel writer streams the same way: each row is written as XML into a buffer that is compressed into the
`ZipArchive` entry whenever it passes about 64 KB, so memory stays flat whatever the row count, and the destination
need not be seekable. The style sheet is built from the columns before the first row, not from the data (with
`ApplyCellStyles` the cell formats the data needs are added while the sheet streams, and the style sheet follows the
sheet; a cell callback adds no allocation per cell, and the unit tests bound the memory of a 100,000-row by 10-column
export with a callback and styles).

The PDF writer holds one page of rows at a time. 100,000 rows × 6 columns on A4 (1,924 pages) take about 1.8 s and
allocate about 167 MB in all (the cell texts and the encoded pages, none of it retained); the process's working set
grew by 3 to 10 MB during the export (Skia's per-document state; the upper end with grouping), and by less than 1 MB
for 10,000 rows (`PdfExportBenchmarks` and `dotnet run -c Release --project bench/KumikoUI.Benchmarks -- pdf-memory`,
Apple M4 Max). The growth follows the page count, which `MaxPages` bounds.
