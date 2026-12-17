using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core;

/// <summary>Selected cells and the outline of the active range (#336). Only used when cells are selected; allocation-free.</summary>
public sealed partial class KumikoRenderer
{
    // The selection whose cells this frame draws, or null when whole rows are selected
    private KumikoSelectionModel? _cellSelection;

    // Position in the display order by column index, for this frame; grown only
    private int[] _displayPositions = Array.Empty<int>();

    /// <summary>Puts the selection on the columns as they are now; once per frame, before anything is drawn.</summary>
    private void BeginCellSelectionFrame(KumikoSource dataSource, KumikoSelectionModel selection)
    {
        _cellSelection = selection.SelectsCells ? selection : null;
        if (_cellSelection == null) return;

        selection.SyncColumnLayout();
        int count = dataSource.Columns.Count;
        if (_displayPositions.Length < count) _displayPositions = new int[count];
        Array.Fill(_displayPositions, -1);
        for (int display = dataSource.DisplayColumns.Count - 1; display >= 0; display--)
            _displayPositions[dataSource.ToColumnIndex(display)] = display;
    }

    /// <summary>
    /// The outline of the active range, as far as its columns are in this pane and its rows among
    /// <paramref name="firstRow"/>..<paramref name="lastRow"/>. An edge is drawn only where the range really ends, so a
    /// range across a frozen divider has no line along it. One cell has no outline: the current cell's border shows it.
    /// </summary>
    private void DrawActiveRangeOutline(IDrawingContext ctx, KumikoSource dataSource,
        List<(KumikoColumn Column, float X, int OriginalIndex)> cols, int firstRow, int lastRow, ScrollState scroll,
        KumikoStyle style, float topSummaryHeight, int frozenRowCount)
    {
        if (_cellSelection?.OutlinedRange is not { } range || style.SelectionBorderWidth <= 0) return;
        int top = Math.Max(range.TopRow, firstRow), bottom = Math.Min(range.BottomRow, lastRow);
        if (top > bottom) return;

        float left = float.MaxValue, right = float.MinValue;
        bool hasLeftEdge = false, hasRightEdge = false;
        foreach (var (col, colX, origIdx) in cols)
        {
            int display = _displayPositions[origIdx];
            if (display < range.FirstDisplayColumn || display > range.LastDisplayColumn) continue;
            float x = ColumnScreenX(colX, scroll, col.Pane);
            left = Math.Min(left, x);
            right = Math.Max(right, x + col.Width);
            hasLeftEdge |= display == range.FirstDisplayColumn;
            hasRightEdge |= display == range.LastDisplayColumn;
        }
        if (left >= right) return;

        var rows = dataSource.RowLayout;
        float dataTop = HeaderBottom + topSummaryHeight;
        float y1 = RowTop(top), y2 = RowTop(bottom) + rows.GetCellHeight(bottom, style); // above the last row's details panel
        var paint = _paintCache.SelectionBorder;
        if (hasLeftEdge) ctx.DrawLine(left, y1, left, y2, paint);
        if (hasRightEdge) ctx.DrawLine(right, y1, right, y2, paint);
        if (top == range.TopRow) ctx.DrawLine(left, y1, right, y1, paint);
        if (bottom == range.BottomRow) ctx.DrawLine(left, y2, right, y2, paint);

        // The rows fixed at the bottom (#356) are where the frame placed them, its transition included
        float RowTop(int row) => rows.GetRowY(row, dataTop, scroll.OffsetY, _frame.BottomBandTop, style) +
            (row >= frozenRowCount && !dataSource.IsFixedRow(row) ? RowShift(row) : 0);
    }
}
