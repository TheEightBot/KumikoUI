using KumikoUI.Core.Export;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using SkiaSharp;

namespace KumikoUI.SkiaSharp.Export.Internal;

/// <summary>What a placed line of a page slice is.</summary>
internal enum PdfLineKind
{
    ColumnHeader,
    Data,
    GroupHeader,
    ContinuedGroupHeader,
    GroupSummary,
    TableSummary,
}

/// <summary>One placed line of a page slice, with the texts copied out of the reused export row.</summary>
internal sealed class PdfLine
{
    public PdfLine(int columns) => Texts = new string[columns];

    public PdfLineKind Kind { get; set; }
    public int Level { get; set; }
    public float Y { get; set; }
    public float Height { get; set; }

    /// <summary>The data row's position among the data rows of the export, for alternating backgrounds.</summary>
    public int DataIndex { get; set; }

    /// <summary>One text per column of <see cref="PdfLayout.Columns"/>; a group header's title is the first.</summary>
    public string[] Texts { get; }
}

/// <summary>
/// The page painter: collects the lines of one page slice from the <see cref="PdfPaginator"/>, then draws one page per
/// column band through a <see cref="SkiaDrawingContext"/> over the export's own <see cref="SkiaResourceCache"/>, so the
/// text uses the same fonts, fallback and shaping as the screen. It draws onto whatever canvas
/// the page callback returns, so the layout can serve other paged outputs as well.
/// </summary>
internal sealed class PdfPageWriter : IPdfPageSink
{
    private readonly PdfLayout _layout;
    private readonly SkiaResourceCache _cache;
    private readonly Func<float, float, SKCanvas> _beginPage;
    private readonly Action _endPage;
    private readonly PdfPageText _pageText;
    private readonly string _continued;
    private readonly bool _wrap;
    private readonly int _maxPages;
    private readonly CancellationToken _cancellationToken;
    private readonly List<PdfLine> _lines = [];
    private readonly List<PdfLine> _pool = [];
    private readonly KumikoPaint _fill = new() { IsAntiAlias = false };
    private readonly KumikoPaint _text = new();
    private readonly KumikoPaint _stroke = new();
    private int _dataRows;

    public PdfPageWriter(PdfLayout layout, SkiaResourceCache cache, Func<float, float, SKCanvas> beginPage, Action endPage,
        PdfPageText pageText, string continued, bool wrap, int maxPages, CancellationToken cancellationToken)
    {
        _layout = layout;
        _cache = cache;
        _beginPage = beginPage;
        _endPage = endPage;
        _pageText = pageText;
        _continued = continued;
        _wrap = wrap;
        _maxPages = maxPages;
        _cancellationToken = cancellationToken;
        _stroke.Color = layout.Style.GridLineColor;
        _stroke.StrokeWidth = layout.Style.GridLineWidth;
    }

    /// <summary>The row being added to the paginator; <see cref="PlaceRow"/> copies its texts.</summary>
    public KumikoExportRow? Current { get; set; }

    /// <summary>The number of pages written.</summary>
    public int PagesWritten { get; private set; }

    /// <summary>Called after every slice's pages have ended, so the output can be flushed.</summary>
    public Action? SliceWritten { get; set; }

    public void BeginSlice(int slice)
    {
        _cancellationToken.ThrowIfCancellationRequested();
        if ((long)(slice + 1) * _layout.Bands.Count > _maxPages)
            throw new InvalidOperationException($"The export needs more than MaxPages ({_maxPages}) pages.");
        foreach (var line in _lines) _pool.Add(line);
        _lines.Clear();
    }

    public void PlaceHeader(float y, float height)
    {
        var line = Rent(PdfLineKind.ColumnHeader, 0, y, height);
        for (int i = 0; i < _layout.Columns.Count; i++) line.Texts[i] = _layout.Columns[i].Source.Header;
    }

    public void PlaceContinued(string? title, int level, float y, float height)
    {
        var line = Rent(PdfLineKind.ContinuedGroupHeader, level, y, height);
        line.Texts[0] = string.IsNullOrEmpty(title) ? _continued : title + " " + _continued;
    }

    public void PlaceRow(float y, float height)
    {
        var row = Current!;
        var kind = row.Kind switch
        {
            KumikoExportRowKind.GroupHeader => PdfLineKind.GroupHeader,
            KumikoExportRowKind.GroupSummary => PdfLineKind.GroupSummary,
            KumikoExportRowKind.TableSummary => PdfLineKind.TableSummary,
            _ => PdfLineKind.Data,
        };
        var line = Rent(kind, row.Level, y, height);
        if (kind == PdfLineKind.GroupHeader)
        {
            line.Texts[0] = row.Cells[0].Text;
            return;
        }

        var columns = _layout.Columns;
        var cells = row.Cells;
        for (int i = 0; i < columns.Count; i++) line.Texts[i] = cells[columns[i].SnapshotIndex].Text;
        if (kind == PdfLineKind.Data) line.DataIndex = _dataRows++;
    }

    public void EndSlice(int slice)
    {
        var bands = _layout.Bands;
        for (int b = 0; b < bands.Count; b++)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            int page = slice * bands.Count + b + 1;
            var canvas = _beginPage(_layout.PageWidth, _layout.PageHeight);
            using (var context = new SkiaDrawingContext(canvas, _cache))
            {
                DrawPage(context, bands[b], page);
            }

            _endPage();
            PagesWritten++;
        }

        SliceWritten?.Invoke();
    }

    /// <summary>The height of a data or summary row whose text wraps: the tallest cell, at least the fixed row height.</summary>
    public static float MeasureWrapped(PdfLayout layout, IDrawingContext measure, KumikoExportRow row, KumikoPaint paint)
    {
        if (row.Kind is KumikoExportRowKind.GroupHeader) return layout.RowHeight;
        var style = layout.Style;
        float height = layout.RowHeight;
        float vpad = 2 * style.CellVerticalPadding;
        bool summary = row.Kind is KumikoExportRowKind.GroupSummary or KumikoExportRowKind.TableSummary;
        var cells = row.Cells;
        for (int i = 0; i < layout.Columns.Count; i++)
        {
            var column = layout.Columns[i];
            string text = cells[column.SnapshotIndex].Text;
            if (text.Length == 0) continue;
            paint.Font = summary ? layout.SummaryFont : column.CellFont;
            float width = Math.Max(1f, column.Width - 2 * style.CellPadding - Indent(layout, i, row.Level));
            height = Math.Max(height, measure.MeasureText(text, paint, width, KumikoTextWrap.Word).Height + vpad);
        }

        return height;
    }

    private PdfLine Rent(PdfLineKind kind, int level, float y, float height)
    {
        PdfLine line;
        if (_pool.Count > 0)
        {
            line = _pool[^1];
            _pool.RemoveAt(_pool.Count - 1);
        }
        else
        {
            line = new PdfLine(Math.Max(1, _layout.Columns.Count));
        }

        line.Kind = kind;
        line.Level = level;
        line.Y = y;
        line.Height = height;
        line.DataIndex = 0;
        _lines.Add(line);
        return line;
    }

    private static float Indent(PdfLayout layout, int column, int level) =>
        column == 0 ? level * layout.Style.GroupIndent : 0f;

    private void DrawPage(SkiaDrawingContext context, PdfBand band, int page)
    {
        var layout = _layout;
        var style = layout.Style;
        float left = layout.Margin;
        var contentRect = new KumikoRect(left, 0, layout.ContentWidth, layout.PageHeight);

        if (_pageText.Header is { } header)
            DrawPageText(context, _pageText.Expand(header, page), layout.PageHeaderTop);
        if (_pageText.Footer is { } footer)
            DrawPageText(context, _pageText.Expand(footer, page), layout.PageFooterTop);

        context.Save();
        context.ClipRect(contentRect);
        foreach (var line in _lines)
            DrawLine(context, band, line, left);
        if (style.GridLineWidth > 0 && _lines.Count > 0)
            DrawGridLines(context, band, left);
        context.Restore();
    }

    private void DrawPageText(SkiaDrawingContext context, string text, float top)
    {
        if (text.Length == 0) return;
        _text.Font = _layout.PageTextFont;
        _text.Color = _layout.Style.PageTextColor;
        context.DrawTextInRect(text, new KumikoRect(_layout.Margin, top, _layout.ContentWidth, _layout.PageTextHeight), _text,
            KumikoTextAlignment.Center, KumikoVerticalAlignment.Center, clip: true);
    }

    private void DrawLine(SkiaDrawingContext context, PdfBand band, PdfLine line, float left)
    {
        var layout = _layout;
        var style = layout.Style;
        var rowRect = new KumikoRect(left, line.Y, band.Width, line.Height);

        switch (line.Kind)
        {
            case PdfLineKind.GroupHeader:
            case PdfLineKind.ContinuedGroupHeader:
                Fill(context, rowRect, style.GroupHeaderBackgroundColor);
                float indent = line.Level * style.GroupIndent + style.CellPadding;
                _text.Font = layout.GroupHeaderFont;
                _text.Color = style.GroupHeaderTextColor;
                context.DrawTextInRect(line.Texts[0] ?? string.Empty,
                    new KumikoRect(left + indent, line.Y, Math.Max(0, band.Width - indent - style.CellPadding), line.Height),
                    _text, KumikoTextAlignment.Left, KumikoVerticalAlignment.Center, clip: true);
                return;
            case PdfLineKind.ColumnHeader:
                Fill(context, rowRect, style.HeaderBackgroundColor);
                break;
            case PdfLineKind.GroupSummary:
                Fill(context, rowRect, style.GroupSummaryBackgroundColor);
                break;
            case PdfLineKind.TableSummary:
                Fill(context, rowRect, style.SummaryBackgroundColor);
                break;
            default:
                if (style.AlternateRowColor is { } alternate && (line.DataIndex & 1) == 1)
                    Fill(context, rowRect, alternate);
                break;
        }

        var columns = layout.Columns;
        for (int k = 0; k < band.Columns.Length; k++)
        {
            int index = band.Columns[k];
            var column = columns[index];
            var cellRect = new KumikoRect(left + band.X[k], line.Y, column.Width, line.Height);
            string text = line.Texts[index] ?? string.Empty;
            KumikoColor color;
            KumikoFont font;
            switch (line.Kind)
            {
                case PdfLineKind.ColumnHeader:
                    font = layout.HeaderFont;
                    color = style.HeaderTextColor;
                    break;
                case PdfLineKind.GroupSummary:
                    font = layout.SummaryFont;
                    color = style.GroupSummaryTextColor;
                    break;
                case PdfLineKind.TableSummary:
                    font = layout.SummaryFont;
                    color = style.SummaryTextColor;
                    break;
                default:
                    font = column.CellFont;
                    color = column.CellStyle?.TextColor ?? style.TextColor;
                    if (column.CellStyle?.BackgroundColor is { } background) Fill(context, cellRect, background);
                    break;
            }

            if (text.Length == 0) continue;
            var alignment = column.Alignment;
            float width = cellRect.Width;
            if (IsSummary(line.Kind))
            {
                // A summary title runs on over the empty cells after it, left-aligned, so "Subtotal" is not cut in a narrow key column.
                int span = SpanEnd(line, band, k);
                if (span > k)
                {
                    width = band.X[span] + columns[band.Columns[span]].Width - band.X[k];
                    alignment = KumikoTextAlignment.Left;
                }
            }

            float indent = line.Kind == PdfLineKind.ColumnHeader ? 0 : Indent(layout, index, line.Level);
            float pad = style.CellPadding;
            var textRect = new KumikoRect(cellRect.X + pad + indent, cellRect.Y + style.CellVerticalPadding,
                Math.Max(0, width - 2 * pad - indent), Math.Max(0, cellRect.Height - 2 * style.CellVerticalPadding));
            _text.Font = font;
            _text.Color = color;
            if (_wrap)
            {
                context.DrawTextInRect(text, textRect, _text, alignment, KumikoVerticalAlignment.Top, clip: true,
                    wrap: KumikoTextWrap.Word);
            }
            else
            {
                context.DrawTextInRect(text, textRect, _text, alignment, KumikoVerticalAlignment.Center, clip: true);
            }
        }
    }

    private static bool IsSummary(PdfLineKind kind) => kind is PdfLineKind.GroupSummary or PdfLineKind.TableSummary;

    /// <summary>The last band column of the run of empty cells after the cell at <paramref name="k"/> (or <paramref name="k"/>).</summary>
    private static int SpanEnd(PdfLine line, PdfBand band, int k)
    {
        int end = k;
        while (end + 1 < band.Columns.Length && string.IsNullOrEmpty(line.Texts[band.Columns[end + 1]])) end++;
        return end;
    }

    /// <summary>Whether a summary row's cell at band position <paramref name="k"/> is covered by a title spanning from the left.</summary>
    private static bool IsSpanned(PdfLine line, PdfBand band, int k)
    {
        if (!string.IsNullOrEmpty(line.Texts[band.Columns[k]])) return false;
        for (int j = 0; j < k; j++)
            if (!string.IsNullOrEmpty(line.Texts[band.Columns[j]])) return true;
        return false;
    }

    private void DrawGridLines(SkiaDrawingContext context, PdfBand band, float left)
    {
        float right = left + band.Width;
        float top = _lines[0].Y;
        context.DrawLine(left, top, right, top, _stroke);
        foreach (var line in _lines)
        {
            float bottom = line.Y + line.Height;
            context.DrawLine(left, bottom, right, bottom, _stroke);
            context.DrawLine(left, line.Y, left, bottom, _stroke);
            context.DrawLine(right, line.Y, right, bottom, _stroke);
            if (line.Kind is PdfLineKind.GroupHeader or PdfLineKind.ContinuedGroupHeader) continue;
            bool summary = IsSummary(line.Kind);
            for (int k = 1; k < band.Columns.Length; k++)
            {
                if (summary && IsSpanned(line, band, k)) continue;
                float x = left + band.X[k];
                context.DrawLine(x, line.Y, x, bottom, _stroke);
            }
        }
    }

    private void Fill(SkiaDrawingContext context, KumikoRect rect, KumikoColor color)
    {
        if (color.A == 0) return;
        _fill.Color = color;
        context.FillRect(rect, _fill);
    }
}

/// <summary>The page header and footer templates and what their placeholders stand for.</summary>
internal sealed class PdfPageText
{
    public PdfPageText(string? header, string? footer, int? pageCount, string date, string title)
    {
        Header = string.IsNullOrEmpty(header) ? null : header;
        Footer = string.IsNullOrEmpty(footer) ? null : footer;
        PageCount = pageCount;
        Date = date;
        Title = title;
    }

    public string? Header { get; }
    public string? Footer { get; }
    public int? PageCount { get; }
    public string Date { get; }
    public string Title { get; }

    /// <summary>Replaces <c>{page}</c>, <c>{pages}</c> (empty when the count is not known), <c>{date}</c> and <c>{title}</c>.</summary>
    public string Expand(string template, int page)
    {
        if (template.IndexOf('{', StringComparison.Ordinal) < 0) return template;
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        return template
            .Replace("{pages}", PageCount?.ToString(culture) ?? string.Empty, StringComparison.Ordinal)
            .Replace("{page}", page.ToString(culture), StringComparison.Ordinal)
            .Replace("{date}", Date, StringComparison.Ordinal)
            .Replace("{title}", Title, StringComparison.Ordinal);
    }
}
