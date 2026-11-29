using KumikoUI.Core.Export;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.SkiaSharp.Export.Internal;

/// <summary>
/// A column of the PDF table: which snapshot column it prints, its width on the page and the static look of its cells
/// (the column's alignment and <c>CellStyle</c>), resolved once before the first page.
/// </summary>
internal sealed class PdfColumn
{
    public PdfColumn(int snapshotIndex, KumikoExportColumn source, float naturalWidth, float minWidth,
        KumikoTextAlignment alignment, KumikoCellStyle? cellStyle)
    {
        SnapshotIndex = snapshotIndex;
        Source = source;
        NaturalWidth = naturalWidth;
        MinWidth = Math.Min(minWidth, naturalWidth);
        Width = naturalWidth;
        Alignment = alignment;
        CellStyle = cellStyle;
    }

    /// <summary>The index of the column in <see cref="KumikoExportSnapshot.Columns"/> (and of its cell in a row).</summary>
    public int SnapshotIndex { get; }

    public KumikoExportColumn Source { get; }

    /// <summary>The grid width in points.</summary>
    public float NaturalWidth { get; }

    /// <summary>The narrowest the column may be shrunk to, in points.</summary>
    public float MinWidth { get; }

    /// <summary>The width on the page, in points.</summary>
    public float Width { get; set; }

    public KumikoTextAlignment Alignment { get; }

    /// <summary>The column's static cell style (fonts, colors), or <c>null</c>.</summary>
    public KumikoCellStyle? CellStyle { get; }

    /// <summary>The data cell font: the style's cell font, or the column's <c>CellStyle</c> font, at the export's text scale.</summary>
    public KumikoFont CellFont { get; set; }
}

/// <summary>The columns printed on one page across: the repeated key columns, then the band's own.</summary>
internal sealed class PdfBand
{
    public PdfBand(int[] columns, float[] x, float width)
    {
        Columns = columns;
        X = x;
        Width = width;
    }

    /// <summary>Indices into <see cref="PdfLayout.Columns"/>.</summary>
    public int[] Columns { get; }

    /// <summary>The left edge of each column, from the content area's left edge.</summary>
    public float[] X { get; }

    /// <summary>The table's width on this band's pages.</summary>
    public float Width { get; }
}

/// <summary>
/// The geometry of an export, computed before the first page so the output streams: the page size, the content
/// area, the column plan (fitting and bands), the fonts at the chosen text scale and the fixed row heights.
/// Independent of the grid's renderer and layout engine (no viewport, no frozen panes, no scrolling).
/// </summary>
internal sealed class PdfLayout
{
    private const float PageTextGap = 6f;

    public float PageWidth { get; private init; }
    public float PageHeight { get; private init; }
    public float Margin { get; private init; }
    public float ContentWidth => PageWidth - 2 * Margin;

    /// <summary>Whether the page is used with its longer side as the width.</summary>
    public bool IsLandscape { get; private init; }

    /// <summary>The fitting actually used (<see cref="KumikoPdfColumnFitting.ShrinkToFit"/> may fall back to splitting).</summary>
    public KumikoPdfColumnFitting Fitting { get; private init; }

    /// <summary>The scale of the table's text, 1 unless the columns were shrunk.</summary>
    public float FontScale { get; private init; }

    public IReadOnlyList<PdfColumn> Columns { get; private init; } = [];
    public IReadOnlyList<PdfBand> Bands { get; private init; } = [];

    public KumikoFont CellFont { get; private init; }
    public KumikoFont HeaderFont { get; private init; }
    public KumikoFont GroupHeaderFont { get; private init; }
    public KumikoFont SummaryFont { get; private init; }
    public KumikoFont PageTextFont { get; private init; }

    /// <summary>The height of every row (data, group and summary) without wrapping, and the least height with it.</summary>
    public float RowHeight { get; private init; }

    /// <summary>The height of the column header row; 0 without one.</summary>
    public float HeaderRowHeight { get; private init; }

    /// <summary>The top of the table on every page.</summary>
    public float BodyTop { get; private init; }

    /// <summary>The bottom limit of the table on every page.</summary>
    public float BodyBottom { get; private init; }

    /// <summary>The baseline area of the page header text (its top) and of the footer.</summary>
    public float PageHeaderTop { get; private init; }
    public float PageFooterTop { get; private init; }
    public float PageTextHeight { get; private init; }

    public KumikoPdfStyle Style { get; private init; } = KumikoPdfStyle.Print;

    /// <summary>The number of grouping levels of the row layout, for the indent of the first column.</summary>
    public int GroupLevels { get; private init; }

    /// <summary>
    /// Plans the table: picks the orientation, fits the columns, scales the fonts and measures the fixed heights with
    /// <paramref name="measure"/> (a context over the export's own cache).
    /// </summary>
    public static PdfLayout Create(KumikoExportSnapshot snapshot, IReadOnlyList<PdfColumn> columns, KumikoPdfOptions pdf,
        IDrawingContext measure, bool hasPageHeader, bool hasPageFooter, int groupLevels)
    {
        var style = pdf.Style;
        float margin = pdf.Margins;
        var size = pdf.PageSize;
        float natural = 0;
        foreach (var c in columns) natural += c.NaturalWidth;

        bool landscape = pdf.Orientation switch
        {
            KumikoPageOrientation.Landscape => true,
            KumikoPageOrientation.Portrait => false,
            _ => natural > size.ShortSide - 2 * margin,
        };
        float pageWidth = landscape ? size.LongSide : size.ShortSide;
        float pageHeight = landscape ? size.ShortSide : size.LongSide;
        float content = pageWidth - 2 * margin;
        if (content < 36f || pageHeight - 2 * margin < 36f)
            throw new ArgumentException("The margins leave less than half an inch of the page to print on.", nameof(pdf));

        var fitting = pdf.ColumnFitting;
        float fontScale = 1f;
        if (fitting == KumikoPdfColumnFitting.ShrinkToFit)
        {
            if (!TryShrink(columns, content, pdf.MinFontScale, out fontScale))
            {
                fitting = KumikoPdfColumnFitting.SplitColumns;
                fontScale = 1f;
                foreach (var c in columns) c.Width = c.NaturalWidth;
            }
        }

        var bands = fitting == KumikoPdfColumnFitting.SplitColumns
            ? Split(columns, content, pdf.RepeatColumns)
            : [Single(columns)];

        var cellFont = Scale(style.CellFont, fontScale);
        var headerFont = Scale(style.HeaderFont, fontScale);
        var groupFont = Scale(style.GroupHeaderFont, fontScale);
        var summaryFont = Scale(style.SummaryFont, fontScale);
        var paint = new KumikoPaint();
        float LineHeight(KumikoFont font)
        {
            paint.Font = font;
            return measure.GetFontMetrics(paint).LineHeight;
        }

        float line = Math.Max(LineHeight(cellFont), Math.Max(LineHeight(groupFont), LineHeight(summaryFont)));
        foreach (var c in columns)
        {
            c.CellFont = c.CellStyle?.Font is { } own
                ? own with { Size = own.Size * style.GridUnitScale * fontScale }
                : cellFont;
            line = Math.Max(line, LineHeight(c.CellFont));
        }
        float vpad = style.CellVerticalPadding * 2;
        float rowHeight = line + vpad;

        float headerHeight = 0;
        if (snapshot.IncludeHeaders)
        {
            headerHeight = LineHeight(headerFont) + vpad;
            if (pdf.WrapText)
            {
                paint.Font = headerFont;
                foreach (var c in columns)
                {
                    float w = Math.Max(1f, c.Width - 2 * style.CellPadding);
                    headerHeight = Math.Max(headerHeight, measure.MeasureText(c.Source.Header, paint, w, KumikoTextWrap.Word).Height + vpad);
                }
            }
        }

        float pageTextHeight = LineHeight(style.PageTextFont);
        float bodyTop = margin + (hasPageHeader ? pageTextHeight + PageTextGap : 0);
        float bodyBottom = pageHeight - margin - (hasPageFooter ? pageTextHeight + PageTextGap : 0);
        // Room for the header row, the repeated headers of every open group and one row.
        if (bodyBottom - bodyTop < headerHeight + rowHeight * (groupLevels + 1))
            throw new ArgumentException("The page is too small for the header row and one row of the table.", nameof(pdf));

        return new PdfLayout
        {
            PageWidth = pageWidth,
            PageHeight = pageHeight,
            Margin = margin,
            IsLandscape = landscape,
            Fitting = fitting,
            FontScale = fontScale,
            Columns = columns,
            Bands = bands,
            CellFont = cellFont,
            HeaderFont = headerFont,
            GroupHeaderFont = groupFont,
            SummaryFont = summaryFont,
            PageTextFont = style.PageTextFont,
            RowHeight = rowHeight,
            HeaderRowHeight = headerHeight,
            BodyTop = bodyTop,
            BodyBottom = bodyBottom,
            PageHeaderTop = margin,
            PageFooterTop = pageHeight - margin - pageTextHeight,
            PageTextHeight = pageTextHeight,
            Style = style,
            GroupLevels = groupLevels,
        };
    }

    /// <summary>The number of rows of <see cref="RowHeight"/> a page holds below the header row and <paramref name="continued"/> repeated group headers.</summary>
    public int RowsPerPage(int continued = 0) =>
        (int)MathF.Floor((BodyBottom - BodyTop - HeaderRowHeight - continued * RowHeight + 0.001f) / RowHeight);

    /// <summary>
    /// Scales the widths down so they sum to at most <paramref name="content"/>, no column below its minimum, and
    /// returns the text scale (the overall width ratio, at least <paramref name="minFontScale"/>). False when the
    /// columns cannot fit at that scale or at their minimum widths.
    /// </summary>
    internal static bool TryShrink(IReadOnlyList<PdfColumn> columns, float content, float minFontScale, out float fontScale)
    {
        float total = 0, mins = 0;
        foreach (var c in columns)
        {
            total += c.NaturalWidth;
            mins += c.MinWidth;
            c.Width = c.NaturalWidth;
        }

        fontScale = 1f;
        if (total <= content) return true;
        float ratio = content / total;
        if (ratio < minFontScale || mins > content) return false;

        // Scale everything by one factor; columns that would go below their minimum are pinned there and the rest
        // share what is left, until nothing changes.
        var pinned = new bool[columns.Count];
        for (int pass = 0; pass <= columns.Count; pass++)
        {
            float pinnedWidth = 0, free = 0;
            for (int i = 0; i < columns.Count; i++)
            {
                if (pinned[i]) pinnedWidth += columns[i].MinWidth;
                else free += columns[i].NaturalWidth;
            }

            float factor = free > 0 ? Math.Max(0, content - pinnedWidth) / free : 0;
            bool changed = false;
            for (int i = 0; i < columns.Count; i++)
            {
                if (pinned[i]) { columns[i].Width = columns[i].MinWidth; continue; }
                float w = columns[i].NaturalWidth * factor;
                if (w < columns[i].MinWidth)
                {
                    pinned[i] = true;
                    changed = true;
                }
                columns[i].Width = w;
            }

            if (!changed) break;
        }

        // Rounding never pushes the table past the content area.
        float sum = 0;
        foreach (var c in columns) sum += c.Width;
        if (sum > content)
        {
            float fix = content / sum;
            foreach (var c in columns) c.Width *= fix;
        }

        fontScale = ratio;
        return true;
    }

    private static PdfBand Single(IReadOnlyList<PdfColumn> columns)
    {
        var indices = new int[columns.Count];
        var x = new float[columns.Count];
        float left = 0;
        for (int i = 0; i < columns.Count; i++)
        {
            indices[i] = i;
            x[i] = left;
            left += columns[i].Width;
        }

        return new PdfBand(indices, x, left);
    }

    /// <summary>
    /// Splits the columns into bands of at most <paramref name="content"/> width, each starting with the first
    /// <paramref name="repeat"/> columns. A column wider than a band's room is narrowed to it.
    /// </summary>
    internal static List<PdfBand> Split(IReadOnlyList<PdfColumn> columns, float content, int repeat)
    {
        repeat = Math.Clamp(repeat, 0, Math.Max(0, columns.Count - 1));
        // Key columns that leave less than a quarter of the page for the rest are not repeated (fewer of them are).
        float keyWidth = 0;
        int keys = 0;
        while (keys < repeat && keyWidth + columns[keys].Width <= content * 0.75f)
        {
            keyWidth += columns[keys].Width;
            keys++;
        }

        var bands = new List<PdfBand>();
        int next = keys;
        // With every column repeated (a single column) the band is just the keys.
        if (next >= columns.Count)
        {
            bands.Add(Single(columns));
            return bands;
        }

        // Only the key columns get room first; the first band's own columns follow them like on every other band.
        var indices = new List<int>();
        var x = new List<float>();
        while (next < columns.Count)
        {
            indices.Clear();
            x.Clear();
            float left = 0;
            for (int k = 0; k < keys; k++)
            {
                indices.Add(k);
                x.Add(left);
                left += columns[k].Width;
            }

            int added = 0;
            while (next < columns.Count)
            {
                var column = columns[next];
                float room = content - left;
                if (column.Width > room)
                {
                    if (added > 0) break;
                    column.Width = room; // a column wider than the band's room is narrowed to it
                }

                indices.Add(next);
                x.Add(left);
                left += column.Width;
                next++;
                added++;
            }

            bands.Add(new PdfBand(indices.ToArray(), x.ToArray(), left));
        }

        return bands;
    }

    private static KumikoFont Scale(KumikoFont font, float scale) => scale == 1f ? font : font with { Size = font.Size * scale };
}
