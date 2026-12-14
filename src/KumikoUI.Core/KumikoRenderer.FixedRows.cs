using KumikoUI.Core.Editing;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core;

// The rows that do not scroll (#356): pinned, then frozen rows at the top, frozen, then pinned rows at the bottom.
public sealed partial class KumikoRenderer
{
    /// <summary>
    /// Draws <paramref name="count"/> fixed rows from <paramref name="firstRow"/> on in one pane, over the scrolling rows:
    /// the rows fixed at the top below the header and the top summaries, or the ones fixed at the bottom at
    /// <see cref="GridFrame.BottomBandTop"/>.
    /// </summary>
    private void DrawFixedRows(
        IDrawingContext ctx,
        GridFrame f,
        KumikoSource dataSource,
        List<(KumikoColumn Column, float X, int OriginalIndex)> visibleCols,
        int firstRow,
        int count,
        ScrollState scroll,
        KumikoSelectionModel selection,
        KumikoStyle style,
        ColumnFreezeMode freezeMode,
        EditSession? editSession)
    {
        bool hasCurrentRow = selection.CurrentCell.IsValid;
        int currentRow = selection.CurrentCell.Row;
        bool isBottom = firstRow >= f.FrozenRowCount;

        var rows = f.Rows;
        int end = Math.Min(firstRow + count, dataSource.RowCount);
        for (int row = firstRow; row < end; row++)
        {
            // Fixed rows are at fixed Y positions, unaffected by scroll.OffsetY
            float rowY = rows.GetRowY(row, f.DataAreaTop, scroll.OffsetY, f.BottomBandTop, style);
            float rowHeight = rows.GetRowHeight(row, style);

            // Skip group headers/summaries in fixed rows (shouldn't normally happen)
            if (dataSource.IsGroupHeaderRow(row) || dataSource.IsGroupSummaryRow(row))
                continue;

            // Resolve conditional row style
            object dataItem = dataSource.GetItem(row);
            bool isLoaded = dataSource.IsRowLoaded(row); // #360: a row to be loaded has no item to style or show
            KumikoRowStyle? dynamicRowStyle = isLoaded ? style.RowStyleResolver?.Invoke(dataItem) : null;
            if (isLoaded) dynamicRowStyle = ApplyRowRules(dynamicRowStyle, row, dataItem, dataSource); // #369

            bool isSelected = selection.DrawsRowSelected(row);
            bool isFocused = hasCurrentRow && row == currentRow;
            bool isPinned = dataSource.GetRowPinPosition(row) != KumikoPinPosition.None;

            // Resolve the row background — prefer cached PaintCache instances
            KumikoPaint unselectedPaint;
            if (dynamicRowStyle?.BackgroundColor != null)
            {
                unselectedPaint = _rowBackground;
                unselectedPaint.Color = dynamicRowStyle.BackgroundColor.Value;
            }
            else if (style.AlternateRowBackground && row % 2 == 1)
            {
                unselectedPaint = _paintCache.AlternateRowBackground;
            }
            else
            {
                unselectedPaint = isPinned ? _paintCache.PinnedRowBackground : _paintCache.FrozenRowBackground;
            }
            KumikoPaint rowBgPaint = isSelected ? _paintCache.SelectionBackground
                : isFocused ? _paintCache.FocusedRowBackground
                : unselectedPaint;

            var rowRect = new KumikoRect(0, rowY, scroll.ViewportWidth, rowHeight);
            ctx.FillRect(rowRect, rowBgPaint);
            if (row == _fadeRow && (isSelected || isFocused))
                FadeInHighlight(ctx, rowRect, unselectedPaint);

            if (!isLoaded)
                DrawPlaceholderCells(ctx, visibleCols, row, rowY, rowHeight, scroll, style);
            else
                DrawRowCells(ctx, dataSource, visibleCols, row, rowY, rows.GetCellHeight(row, style), dataItem, dynamicRowStyle, scroll, style,
                    isSelected, editSession);
            QueueRowBorder(dynamicRowStyle, visibleCols, scroll, freezeMode, rowY, rowHeight); // #400

            // The row fill covers the grid lines drawn before it, so a fixed row gets its own
            if (style.ShowHorizontalGridLines)
            {
                float lineY = rowY + rowHeight;
                ctx.DrawLine(0, lineY, scroll.ViewportWidth, lineY, _paintCache.GridLine);
            }

            FlushBorders(ctx); // #400: over the row's own grid line
        }
        DrawActiveRangeOutline(ctx, dataSource, visibleCols, firstRow, end - 1, scroll, style, f.TopSummaryHeight, f.FrozenRowCount);

        // The fill covers the current cell's border too. (Not for a frozen row at the top, drawn as it always was.)
        if (hasCurrentRow && currentRow >= firstRow && currentRow < end &&
            (isBottom || dataSource.GetRowPinPosition(currentRow) != KumikoPinPosition.None))
            DrawFixedCurrentCellBorder(ctx, f, visibleCols, scroll, selection.CurrentCell, style);
    }

    private void DrawFixedCurrentCellBorder(IDrawingContext ctx, GridFrame f,
        List<(KumikoColumn Column, float X, int OriginalIndex)> visibleCols, ScrollState scroll, CellPosition cell,
        KumikoStyle style)
    {
        if (Find(visibleCols, cell.Column) is not { } found) return;
        ctx.DrawRect(new KumikoRect(ColumnScreenX(found.X, scroll, found.Column.Pane),
            f.Rows.GetRowY(cell.Row, f.DataAreaTop, scroll.OffsetY, f.BottomBandTop, style), found.Column.Width,
            f.Rows.GetCellHeight(cell.Row, style)), _paintCache.CurrentCellBorder);
    }

    /// <summary>
    /// The lines between the fixed rows and the scrolling rows: the frozen row divider below the rows fixed at the top,
    /// the pinned row divider between pinned and frozen rows and above rows pinned to the bottom, and the frozen row
    /// divider above frozen bottom rows.
    /// </summary>
    private void DrawFixedRowDividers(IDrawingContext ctx, GridFrame f, KumikoSource dataSource, ScrollState scroll,
        KumikoStyle style)
    {
        if (f.FrozenRowCount > 0)
        {
            int pinnedTop = dataSource.PinnedTopRowCount;
            if (pinnedTop > 0 && pinnedTop < f.FrozenRowCount)
                DrawRowDivider(ctx, f.Rows.GetRowY(pinnedTop, f.DataAreaTop, scroll, style), scroll, _paintCache.PinnedRowDivider);
            DrawRowDivider(ctx, f.DataAreaTop + f.FrozenRowHeight, scroll, _paintCache.FrozenRowDivider);
        }

        if (f.FixedBottomRowCount == 0 || f.BottomBandTop < f.ScrollingRowsTop) return; // no room: the band is cut off
        int pinnedBottom = dataSource.PinnedBottomRowCount;
        if (pinnedBottom < f.FixedBottomRowCount)
        {
            DrawRowDivider(ctx, f.BottomBandTop, scroll, _paintCache.FrozenRowDivider);
            if (pinnedBottom > 0)
                DrawRowDivider(ctx, f.Rows.GetRowY(dataSource.RowCount - pinnedBottom, f.DataAreaTop, scroll.OffsetY,
                    f.BottomBandTop, style), scroll, _paintCache.PinnedRowDivider);
        }
        else
        {
            DrawRowDivider(ctx, f.BottomBandTop, scroll, _paintCache.PinnedRowDivider);
        }
    }

    private static void DrawRowDivider(IDrawingContext ctx, float y, ScrollState scroll, KumikoPaint paint) =>
        ctx.DrawLine(0, y, scroll.ViewportWidth, y, paint);
}
