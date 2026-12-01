using KumikoUI.Core.Export;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.SkiaSharp.Export.Internal;
using SkiaSharp;

namespace KumikoUI.SkiaSharp.Export;

/// <summary>
/// Exports a <see cref="KumikoSource"/> as a paginated PDF document: a table with the column header (repeated on every
/// page), group header rows (repeated with "(continued)" when a group runs onto the next page), group and table
/// summary rows, and a page header and footer. The pages are drawn with SkiaSharp's PDF backend through the same text
/// pipeline the grid draws with on screen (font fallback, emoji shaping), and the fonts used are embedded as subsets.
/// </summary>
/// <remarks>
/// <para>
/// The table has its own layout, independent of the grid's renderer: no viewport, no frozen panes, no scrolling. The
/// column plan comes from the columns' <c>Width</c> and is computed before the first page so the output streams:
/// <see cref="KumikoPdfOptions.ColumnFitting"/> decides whether wide tables shrink, split into column bands, or are cut
/// off. With column bands, each slice of rows is printed band by band before the next slice.
/// </para>
/// <para>
/// Cells show the grid's display text in the export culture. The header row is bold; a column's
/// <c>TextAlignment</c> is honored and a left-aligned numeric column is printed right-aligned; a column's static
/// <c>CellStyle</c> (font, text and background color, alignment) is applied to its data cells. Host-side resolvers
/// such as per-cell style callbacks are not consulted. Image, Template, Selection, ProgressBar and action-button
/// columns are skipped unless listed in <see cref="KumikoExportOptions.Columns"/>.
/// </para>
/// <para>
/// The exporter keeps its own Skia resource cache for the export and disposes it at the end, so exporting never
/// touches a control's per-frame cache and can run off the UI thread. It uses no reflection and is trimming and Native
/// AOT safe.
/// </para>
/// </remarks>
public sealed class KumikoPdfExporter : IKumikoExporter
{
    private readonly KumikoPdfOptions _pdf;

    /// <summary>Creates a PDF exporter.</summary>
    /// <param name="pdf">How the pages are laid out; <see langword="null"/> uses the defaults of <see cref="KumikoPdfOptions"/>.</param>
    public KumikoPdfExporter(KumikoPdfOptions? pdf = null)
    {
        _pdf = pdf ?? new KumikoPdfOptions();
    }

    /// <summary>"PDF".</summary>
    public string FormatName => "PDF";

    /// <summary>".pdf".</summary>
    public string FileExtension => ".pdf";

    /// <summary>"application/pdf".</summary>
    public string MediaType => "application/pdf";

    /// <summary>
    /// Writes the source as a PDF document to <paramref name="destination"/>. Call it on the thread that owns the source
    /// (the UI thread): the rows are copied there before the first <see langword="await"/>, then the values are read and
    /// the pages drawn on a thread-pool thread (or on the calling thread in chunks with
    /// <see cref="KumikoExportOptions.ReadOnCallerThread"/>).
    /// </summary>
    /// <param name="source">The grid's data source.</param>
    /// <param name="destination">A writable stream, written from its current position; it need not be seekable and is not closed.</param>
    /// <param name="options">What to export; <see langword="null"/> exports what the grid shows.</param>
    /// <param name="progress">Receives the number of rows written; may be <see langword="null"/>.</param>
    /// <param name="cancellationToken">Cancels the export, checked between pages and every 256 rows; the stream then holds an incomplete document.</param>
    /// <returns>A task that completes when the document has been written and the destination flushed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> or <paramref name="destination"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// The destination is not writable, the options are invalid, the page is too small for the table, or the export
    /// needs more than <see cref="KumikoPdfOptions.MaxPages"/> pages when that is known up front. Nothing has been written.
    /// </exception>
    /// <exception cref="InvalidOperationException">The page count was not known up front and the export reached <see cref="KumikoPdfOptions.MaxPages"/>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public async Task ExportAsync(KumikoSource source, Stream destination, KumikoExportOptions? options = null,
        IProgress<KumikoExportProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        if (!destination.CanWrite) throw new ArgumentException("The destination stream is not writable.", nameof(destination));
        var pdf = _pdf;
        Validate(pdf);
        cancellationToken.ThrowIfCancellationRequested();

        // The snapshot reads the source: this runs on the caller's thread, before the first await.
        var snapshot = KumikoExportSnapshot.CreateForFormat(source, options, KumikoExportValueMode.DisplayText, FormatName);
        var resolved = snapshot.Options;
        var strings = source.Strings;
        int groupLevels = resolved.GroupLayout == KumikoExportGroupLayout.Rows && resolved.Rows != KumikoExportRows.All
            ? source.GroupDescriptions.Count
            : 0;
        var columns = SelectColumns(snapshot, pdf.Style);
        if (columns.Count == 0)
            throw new ArgumentException("The options select no column a PDF can print.", nameof(options));

        string? footerTemplate = pdf.Footer;
        bool countKnown = !pdf.WrapText || pdf.MeasurePageCount;
        footerTemplate ??= countKnown ? strings.ExportPageFooter : strings.ExportPageFooterWithoutCount;
        bool hasHeader = !string.IsNullOrEmpty(pdf.Header);
        bool hasFooter = !string.IsNullOrEmpty(footerTemplate);
        string date = DateTime.Now.ToString("d", snapshot.Culture);
        bool onCaller = snapshot.ReadOnCallerThread;

        using var cache = new SkiaResourceCache();
        using var measureBitmap = new SKBitmap(1, 1);
        using var measureCanvas = new SKCanvas(measureBitmap);
        // A measuring context is a frame of the cache: it is only open while measuring, so text runs the cache evicts
        // are released as the export goes instead of piling up until the end.
        PdfLayout layout;
        using (var measure = cache.CreateContext(measureCanvas))
            layout = PdfLayout.Create(snapshot, columns, pdf, measure, hasHeader, hasFooter, groupLevels);
        var measurePaint = new KumikoPaint();
        float MeasureRow(KumikoExportRow row)
        {
            using var measure = cache.CreateContext(measureCanvas);
            return PdfPageWriter.MeasureWrapped(layout, measure, row, measurePaint);
        }

        int? pageCount = null;
        if (!pdf.WrapText)
        {
            // Every row has the same height: the pages follow from the row kinds alone, no value is read.
            var counter = new PdfPaginator(layout, snapshot.IncludeHeaders, pdf.RepeatHeader, pdf.RepeatGroupHeader, sink: null);
            for (int i = 0; i < snapshot.TotalRows; i++)
                counter.Add(snapshot.GetRowKind(i), snapshot.GetRowLevel(i), layout.RowHeight, null);
            counter.Finish();
            pageCount = checked(counter.Slices * layout.Bands.Count);
            if (pageCount > pdf.MaxPages)
                throw new ArgumentException($"The export needs {pageCount} pages, more than MaxPages ({pdf.MaxPages}).", nameof(options));
        }

        if (pdf.WrapText && pdf.MeasurePageCount)
        {
            var counter = new PdfPaginator(layout, snapshot.IncludeHeaders, pdf.RepeatHeader, pdf.RepeatGroupHeader, sink: null);
            await snapshot.ForEachRowAsync(row =>
            {
                if (row.Kind == KumikoExportRowKind.Header) return;
                counter.Add(row.Kind, row.Level, MeasureRow(row), null);
            }, flushAsync: null, progress: null, cancellationToken).ConfigureAwait(onCaller);
            counter.Finish();
            pageCount = checked(counter.Slices * layout.Bands.Count);
            if (pageCount > pdf.MaxPages)
                throw new ArgumentException($"The export needs {pageCount} pages, more than MaxPages ({pdf.MaxPages}).", nameof(options));
        }

        var pageText = new PdfPageText(pdf.Header, footerTemplate, pageCount, date, pdf.Metadata?.Title ?? string.Empty);
        var output = new PdfOutputBuffer(destination, canBlock: !onCaller);
        using var stream = new SKManagedWStream(output.Buffer);
        using var document = SKDocument.CreatePdf(stream, ToSkia(pdf.Metadata))
            ?? throw new InvalidOperationException("SkiaSharp could not create a PDF document.");

        var writer = new PdfPageWriter(layout, cache, (w, h) => document.BeginPage(w, h), document.EndPage, pageText,
            strings.ExportGroupContinued, pdf.WrapText, pdf.MaxPages, cancellationToken, resolved.ApplyCellStyles);
        writer.SliceWritten = () =>
        {
            stream.Flush();
            output.AfterSlice();
        };
        var paginator = new PdfPaginator(layout, snapshot.IncludeHeaders, pdf.RepeatHeader, pdf.RepeatGroupHeader, writer);

        await snapshot.ForEachRowAsync(
            row =>
            {
                if (row.Kind == KumikoExportRowKind.Header)
                {
                    writer.CaptureHeader(row); // the header row is printed on every page from this copy
                    return;
                }

                writer.Current = row;
                float height = pdf.WrapText ? MeasureRow(row) : layout.RowHeight;
                paginator.Add(row.Kind, row.Level, height, row.Kind == KumikoExportRowKind.GroupHeader ? row.Cells[0].Text : null);
                writer.Current = null;
            },
            output.FlushAsync, progress, cancellationToken).ConfigureAwait(onCaller);

        paginator.Finish();
        document.Close();
        stream.Flush();
        await output.SendAsync(cancellationToken).ConfigureAwait(onCaller);
        await destination.FlushAsync(cancellationToken).ConfigureAwait(onCaller);
    }

    /// <summary>
    /// The snapshot's columns a PDF prints, with their widths in points and their static look. ProgressBar and
    /// action-button columns are skipped unless the caller listed the columns.
    /// </summary>
    private static List<PdfColumn> SelectColumns(KumikoExportSnapshot snapshot, KumikoPdfStyle style)
    {
        bool listed = snapshot.Options.Columns != null;
        var result = new List<PdfColumn>(snapshot.Columns.Count);
        float unit = style.GridUnitScale;
        for (int i = 0; i < snapshot.Columns.Count; i++)
        {
            var column = snapshot.Columns[i];
            var grid = column.Column;
            if (!listed && grid != null &&
                (grid.ColumnType == KumikoColumnType.ProgressBar || grid.CustomCellRenderer is IInteractiveCellRenderer))
                continue;

            var cellStyle = grid?.CellStyle;
            var alignment = cellStyle?.TextAlignment
                ?? (column.ColumnType == KumikoColumnType.Numeric && column.TextAlignment == KumikoTextAlignment.Left
                    ? KumikoTextAlignment.Right
                    : column.TextAlignment);
            float width = Math.Max(1f, (column.Width > 0 ? column.Width : KumikoColumn.DefaultWidth) * unit);
            float minWidth = Math.Max(1f, (grid?.MinWidth ?? 40f) * unit);
            result.Add(new PdfColumn(i, column, width, minWidth, alignment, cellStyle));
        }

        return result;
    }

    private static SKDocumentPdfMetadata ToSkia(KumikoPdfMetadata? metadata)
    {
        var result = SKDocumentPdfMetadata.Default;
        if (metadata == null) return result;
        result.Title = metadata.Title;
        result.Author = metadata.Author;
        result.Subject = metadata.Subject;
        result.Keywords = metadata.Keywords;
        result.Creator = metadata.Creator;
        if (metadata.Created is { } created) result.Creation = created.UtcDateTime;
        if (metadata.Modified is { } modified) result.Modified = modified.UtcDateTime;
        return result;
    }

    private static void Validate(KumikoPdfOptions pdf)
    {
        if (!pdf.PageSize.IsValid) throw new ArgumentException("The page size is not set.", nameof(pdf));
        if (!Enum.IsDefined(pdf.Orientation)) throw new ArgumentException("Unknown page orientation.", nameof(pdf));
        if (!Enum.IsDefined(pdf.ColumnFitting)) throw new ArgumentException("Unknown column fitting.", nameof(pdf));
        if (!float.IsFinite(pdf.Margins) || pdf.Margins < 0) throw new ArgumentException("The margins must be 0 or more.", nameof(pdf));
        if (!(pdf.MinFontScale > 0 && pdf.MinFontScale <= 1)) throw new ArgumentException("MinFontScale must be more than 0 and at most 1.", nameof(pdf));
        if (pdf.RepeatColumns < 0) throw new ArgumentException("RepeatColumns must be 0 or more.", nameof(pdf));
        if (pdf.MaxPages < 1) throw new ArgumentException("MaxPages must be at least 1.", nameof(pdf));
        if (pdf.Style == null) throw new ArgumentException("The style cannot be null.", nameof(pdf));
        var style = pdf.Style;
        if (!(style.GridUnitScale > 0) || !float.IsFinite(style.GridUnitScale)) throw new ArgumentException("GridUnitScale must be more than 0.", nameof(pdf));
        if (!(style.CellFont.Size > 0) || !(style.HeaderFont.Size > 0) || !(style.GroupHeaderFont.Size > 0) ||
            !(style.SummaryFont.Size > 0) || !(style.PageTextFont.Size > 0))
            throw new ArgumentException("Every font size of the style must be more than 0.", nameof(pdf));
        if (style.CellPadding < 0 || style.CellVerticalPadding < 0 || style.GroupIndent < 0 || style.GridLineWidth < 0)
            throw new ArgumentException("The paddings, indent and line width of the style must be 0 or more.", nameof(pdf));
    }
}
