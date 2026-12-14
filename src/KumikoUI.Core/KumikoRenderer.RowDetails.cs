using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core;

// Row details (#341): the panels below the cells of open rows, over the column panes and under everything that lies over
// the rows. Their heights are measured with the row heights (KumikoRenderer.RowHeights.cs).
public sealed partial class KumikoRenderer
{
    // The bar at the left edge of a panel that ties it to its row
    private const float DetailsIndicatorWidth = 3f;

    private readonly RowDetailsToggleCellRenderer _detailsToggleRenderer = new();

    /// <summary>Draws the open panels of the rows on screen. A grid without any pays one check.</summary>
    private void DrawRowDetails(IDrawingContext ctx, GridFrame f, KumikoSource dataSource, ScrollState scroll,
        KumikoSelectionModel selection, KumikoStyle style)
    {
        if (dataSource.RowDetailsOrNull is not { HasPanels: true, Renderer: { } renderer } details) return;

        // In viewport coordinates, like the bounds a tap on a panel is tested against
        ctx.Save();
        if (f.GroupPanelOffset > 0) ctx.Translate(0, -f.GroupPanelOffset);

        float top = f.GroupPanelOffset + f.DataAreaTop;
        float scrollingTop = f.GroupPanelOffset + f.ScrollingRowsTop;
        float bottom = f.GroupPanelOffset + f.DataClipBottom;
        float rowsBottom = f.FixedBottomRowCount > 0 ? f.GroupPanelOffset + f.RowsClipBottom : bottom;

        DrawRowDetails(ctx, f, dataSource, details, renderer, 0, f.FrozenRowCount - 1, top, Math.Min(bottom, scrollingTop),
            scroll, selection, style);
        if (_slideAnchor < 0)
        {
            DrawRowDetails(ctx, f, dataSource, details, renderer, f.FirstRow, f.LastRow, scrollingTop, rowsBottom, scroll,
                selection, style);
        }
        else
        {
            // The rows after a sliding group's header show below it only (#101)
            DrawRowDetails(ctx, f, dataSource, details, renderer, f.FirstRow, Math.Min(f.LastRow, _slideAnchor),
                scrollingTop, rowsBottom, scroll, selection, style);
            DrawRowDetails(ctx, f, dataSource, details, renderer, Math.Max(f.FirstRow, _slideAnchor + 1), f.LastRow,
                Math.Max(scrollingTop, f.GroupPanelOffset + _slideTop), rowsBottom, scroll, selection, style);
        }
        if (f.FixedBottomRowCount > 0)
            DrawRowDetails(ctx, f, dataSource, details, renderer, dataSource.RowCount - f.FixedBottomRowCount,
                dataSource.RowCount - 1, scrollingTop, bottom, scroll, selection, style);
        ctx.Restore();
    }

    /// <summary>The panels of rows <paramref name="firstRow"/> to <paramref name="lastRow"/>, clipped between <paramref name="clipTop"/> and <paramref name="clipBottom"/>.</summary>
    private void DrawRowDetails(IDrawingContext ctx, GridFrame f, KumikoSource dataSource, KumikoRowDetails details,
        IKumikoRowDetailsRenderer renderer, int firstRow, int lastRow, float clipTop, float clipBottom, ScrollState scroll,
        KumikoSelectionModel selection, KumikoStyle style)
    {
        if (firstRow > lastRow || clipBottom <= clipTop) return;
        var (left, width) = RowDetailsGeometry.GetSpan(scroll, style);
        bool isScrolling = firstRow >= f.FrozenRowCount && firstRow < dataSource.RowCount - f.FixedBottomRowCount;

        ctx.Save();
        ctx.ClipRect(new KumikoRect(left, clipTop, width, clipBottom - clipTop));
        for (int row = firstRow; row <= lastRow; row++)
        {
            if (dataSource.IsNonDataRow(row)) continue;
            object item = dataSource.GetItem(row);
            if (!details.ShowsPanel(item)) continue;

            float height = f.Rows.GetDetailsHeight(row, style);
            float y = f.GroupPanelOffset + f.Rows.GetRowY(row, f.DataAreaTop, scroll.OffsetY, f.BottomBandTop, style)
                + f.Rows.GetCellHeight(row, style) + (isScrolling ? RowShift(row) : 0f);
            if (y >= clipBottom || y + height <= clipTop) continue;

            var bounds = new KumikoRect(left, y, width, height);
            ctx.Save();
            ctx.ClipRect(bounds);
            ctx.FillRect(bounds, _paintCache.RowDetailsBackground);
            var context = new KumikoRowDetailsContext(item, row, bounds, selection.IsRowSelected(row), style, dataSource);
            renderer.Render(ctx, in context);
            ctx.FillRect(new KumikoRect(left, y, DetailsIndicatorWidth, height), _paintCache.RowDetailsIndicator);
            ctx.FillRect(new KumikoRect(left, y + height - 1, width, 1), _paintCache.RowDetailsBorder);
            ctx.Restore();
        }
        ctx.Restore();
    }

    /// <summary>
    /// After a panel was opened (<see cref="KumikoRowDetails.ScrollIntoViewOnExpand"/>): moves <paramref name="offset"/> just
    /// far enough to show all of it, or as much as fits with the row at the top. A row that is not on screen, or that
    /// does not scroll, stays where it is. Returns whether the offset moved.
    /// </summary>
    private static bool RevealDetails(KumikoSource source, ScrollState scroll, KumikoStyle style, RowMeasurer measurer,
        ref float offset, ref bool exhausted)
    {
        if (source.RowDetailsOrNull is not { } details || details.TakeReveal() is not { } item || !details.ShowsPanel(item))
            return false;
        int row = source.IndexOfItem(item);
        if (row < 0 || source.IsFixedRow(row)) return false;

        var rows = source.RowLayout;
        float viewport = KumikoScroller.GetScrollableRowsViewportHeight(scroll, style, source);
        float top = rows.GetScrollTop(row, style);
        if (top >= offset + viewport || top + rows.GetCellHeight(row, style) <= offset) return false;

        measurer.Measure(row, ref exhausted);
        float band = PinnedGroupHeaders.BandHeightAbove(source, style, row);
        float target = Math.Min(top + rows.GetRowHeight(row, style) - viewport, top - band);
        if (target <= offset) return false;
        offset = target;
        return true;
    }
}
