using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Layout;

// Wrapped column headers (#379): how tall they are, and how narrow their column can get.
public sealed partial class KumikoLayoutEngine
{
    /// <summary>
    /// The height the column header row needs for its tallest wrapped header, at the columns' current widths; 0 when no
    /// shown column wraps its header. The room of the sort arrow is left out of every sortable header, sorted or not, so
    /// sorting does not move the rows. Measures only what changed.
    /// </summary>
    internal float MeasureHeaderRowHeight(KumikoSource source, IDrawingContext measuringContext, KumikoStyle style,
        bool allowFiltering)
    {
        var columns = source.Columns;
        float bandHeight = Math.Max(0f, style.BandHeaderHeight);
        float needed = 0f;
        for (int i = 0; i < columns.Count; i++)
        {
            var column = columns[i];
            if (!column.IsVisible || column.ColumnType == KumikoColumnType.Selection) continue;
            var wrap = style.HeaderWrapOf(column);
            if (wrap == KumikoTextWrap.None || (column.CustomHeaderRenderer ?? HeaderCellRenderer) is not (null or TextHeaderCellRenderer))
                continue;

            string header = column.Header ?? string.Empty;
            var font = column.HeaderCellStyle?.Font ?? style.HeaderFont;
            float padding = column.HeaderCellStyle?.Padding ?? style.HeaderPadding;
            float width = Math.Max(0f, column.Width - padding * 2 - (column.AllowSorting ? SortGlyphSpace : 0f)
                - (allowFiltering && column.AllowFiltering ? FilterGlyphSpace : 0f) - HeaderMenuButtonSpace);
            int maxLines = Math.Max(1, style.HeaderMaxLines);

            var measured = column.HeaderHeightMeasure;
            if (!measured.IsCurrentFor(header, font, width, wrap, maxLines))
            {
                _headerMeasurePaint.Font = font;
                float height = header.Length == 0 ? 0f : Math.Min(
                    measuringContext.MeasureText(header, _headerMeasurePaint, width, wrap).Height,
                    LinesHeight(measuringContext.GetFontMetrics(_headerMeasurePaint), maxLines));
                measured.Store(header, font, width, wrap, maxLines, height);
            }
            if (measured.Height <= 0f) continue;

            // A column in fewer bands than others has their rows too (#346)
            float above = (source.BandDepth - source.BandLevelOf(column)) * bandHeight;
            needed = Math.Max(needed, MathF.Ceiling(measured.Height + padding * 2 - above));
        }
        return needed;
    }

    /// <summary>The height of <paramref name="lines"/> lines of text.</summary>
    internal static float LinesHeight(KumikoFontMetrics metrics, int lines) => metrics.TextHeight + (lines - 1) * metrics.LineHeight;

    /// <summary>The most lines a wrapped header can show: the style's limit, and what fits a header row that does not grow.</summary>
    private int HeaderLines(IDrawingContext measuringContext, KumikoStyle style)
    {
        int lines = Math.Max(1, style.HeaderMaxLines);
        return style.AutoHeaderHeight
            ? lines
            : Math.Min(lines, KumikoTextLayout.GetMaxLines(style.HeaderHeight, measuringContext.GetFontMetrics(_headerMeasurePaint)));
    }

    /// <summary>
    /// The narrowest width that shows the whole of <paramref name="header"/> on at most <paramref name="maxLines"/> lines
    /// without breaking a word, in the font of the measuring paint; its one-line width when no width does.
    /// </summary>
    private float MeasureWrappedHeaderWidth(string header, float lineWidth, int maxLines, IDrawingContext measuringContext)
    {
        if (maxLines <= 1) return lineWidth;
        float tallest = LinesHeight(measuringContext.GetFontMetrics(_headerMeasurePaint), maxLines) + 0.01f;
        bool Fits(float width) => measuringContext.MeasureText(header, _headerMeasurePaint, width, KumikoTextWrap.Word).Height <= tallest;

        float low = 0f;
        for (int start = 0; start < header.Length;)
        {
            if (char.IsWhiteSpace(header[start])) { start++; continue; }
            int end = start;
            while (end < header.Length && !char.IsWhiteSpace(header[end])) end++;
            low = Math.Max(low, measuringContext.MeasureText(header, start, end - start, _headerMeasurePaint).Width);
            start = end;
        }
        low = MathF.Ceiling(low);
        float high = MathF.Ceiling(lineWidth);
        if (low >= high || !Fits(high)) return lineWidth;
        if (Fits(low)) return low;
        while (high - low > 1f)
        {
            float middle = MathF.Floor((low + high) / 2);
            if (Fits(middle)) high = middle;
            else low = middle;
        }
        return high;
    }
}
