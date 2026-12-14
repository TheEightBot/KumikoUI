using KumikoUI.Core.Editing;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core;

/// <summary>
/// The frame split into painters (#446). <see cref="LayoutPanes"/> computes everything the painters draw from into a
/// <see cref="GridFrame"/>, with no drawing; <see cref="PaintPane"/> draws one column pane (its clip, background, row
/// band, header band and fixed rows); <see cref="PaintFullWidthBands"/> draws what spans every pane (table summaries,
/// group rows, the load-more row, sticky group headers, drag handles, the pinned footer, the empty view and the busy
/// indicator); <see cref="PaintOverlays"/> draws the column and row drag ghosts. Each painter reads its geometry from
/// the frame it is given, not from values left behind by an earlier pass. The renderer composes them in
/// <see cref="RenderFrame"/>, and publishes the rows it laid out as <see cref="RowViewport"/> for a sibling pane.
/// </summary>
public sealed partial class KumikoRenderer
{
    private readonly GridFrame _frame = new();

    /// <summary>The bottom of the header band in this frame, below the grouping panel (<see cref="KumikoGridGeometry"/>).</summary>
    private float HeaderBottom => _frame.Bands.HeaderBottom;

    /// <summary>
    /// The rows the last frame laid out: which rows are on screen and where each sits. A pane drawn beside the grid on
    /// the same surface (a Gantt chart's bars, a pivot grid's row headers) reads it to draw the same rows at the same
    /// heights, and shares the grid's <see cref="ScrollState"/> to scroll with it. Updated by every frame, without
    /// allocating.
    /// </summary>
    [Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
    public KumikoRowViewport RowViewport { get; } = new();

    /// <summary>The left edge and width of the scrolling columns in the last frame, for anchoring a zoom (#412).</summary>
    internal (float Left, float Width) ScrollingPane => _scrollPane;

    /// <summary>
    /// The geometry of one frame, filled by <see cref="LayoutPanes"/> and read by the painters. One instance per
    /// renderer, reused every frame.
    /// </summary>
    private sealed class GridFrame
    {
        /// <summary>The header and the other fixed bands above the rows.</summary>
        public KumikoGridGeometry Bands;

        public float GroupPanelOffset, TopSummaryHeight, BottomSummaryHeight, LoadMoreHeight;
        public float HandleOffset, RightHandleWidth, EffectiveViewportWidth, AdjustedViewportHeight, FilterPanelHeight;
        public float FrozenWidth, RightFrozenWidth, RightFrozenLeft, ScrollClipLeft, ScrollClipWidth;
        /// <summary>The rows fixed at the top (pinned, then frozen) and at the bottom (frozen, then pinned, #356).</summary>
        public int FrozenRowCount, FixedBottomRowCount;
        public float FrozenRowHeight, DataAreaTop, DataClipBottom, DataClipHeight, ScrollingRowsTop, PinnedBandBottom;

        /// <summary>
        /// The top of the rows fixed at the bottom, and where the scrolling rows stop painting: there, or at the bottom
        /// of the data area when there are none.
        /// </summary>
        public float BottomBandTop, RowsClipBottom;
        public KumikoRect DataClip;

        /// <summary>The first and last row drawn (the last extended below the viewport while a group slides shut).</summary>
        public int FirstRow, LastRow;

        public bool IsMultiSort;
        public KumikoRowLayout Rows = KumikoRowLayout.Detached;

        public List<(KumikoColumn Column, float X, int OriginalIndex)> FrozenCols = null!;
        public List<(KumikoColumn Column, float X, int OriginalIndex)> ScrollableCols = null!;
        public List<(KumikoColumn Column, float X, int OriginalIndex)> RightFrozenCols = null!;
        public List<(KumikoColumn Column, float X, int OriginalIndex)> AllCols = null!;
    }

    /// <summary>
    /// Lays out the panes and the visible rows of the frame into <paramref name="f"/> (whose band heights and handle
    /// widths the caller set): pane extents and their visible columns, the data area and its clip, the row range,
    /// transitions and sticky group headers. Draws nothing.
    /// </summary>
    private void LayoutPanes(GridFrame f, KumikoSource dataSource, ScrollState scroll, KumikoSelectionModel selection,
        KumikoStyle style)
    {
        var columns = dataSource.Columns;
        f.AdjustedViewportHeight = scroll.ViewportHeight - f.GroupPanelOffset;

        // Frozen column panes; the lists are reused to avoid per-frame allocation
        f.FrozenWidth = _layout.GetFrozenColumnWidth(columns);
        f.RightFrozenWidth = _layout.GetRightFrozenColumnWidth(columns);
        _layout.PopulateVisibleFrozenColumns(columns, _frozenCols);
        _layout.PopulateVisibleRightFrozenColumns(columns, scroll.ViewportWidth - f.RightHandleWidth, _rightFrozenCols);
        _layout.PopulateVisibleScrollableColumns(columns, scroll, f.FrozenWidth, f.RightFrozenWidth, _scrollableCols);
        f.FrozenCols = _frozenCols;
        f.RightFrozenCols = _rightFrozenCols;
        f.ScrollableCols = _scrollableCols;

        // Offset column X positions for drag handle on the left
        if (f.HandleOffset > 0)
        {
            for (int i = 0; i < _frozenCols.Count; i++)
            {
                var (col, x, idx) = _frozenCols[i];
                _frozenCols[i] = (col, x + f.HandleOffset, idx);
            }
            for (int i = 0; i < _scrollableCols.Count; i++)
            {
                var (col, x, idx) = _scrollableCols[i];
                _scrollableCols[i] = (col, x + f.HandleOffset, idx);
            }
        }

        f.ScrollClipLeft = f.FrozenWidth + f.HandleOffset;
        f.ScrollClipWidth = f.EffectiveViewportWidth - f.FrozenWidth - f.RightFrozenWidth;
        f.RightFrozenLeft = scroll.ViewportWidth - f.RightHandleWidth - f.RightFrozenWidth;

        // Frozen rows
        var rows = dataSource.RowLayout;
        f.Rows = rows;
        f.FrozenRowHeight = _layout.GetFrozenRowHeight(dataSource, style);

        // Data rows start after header + top summaries + frozen rows. The vertical offset may have been clamped
        // since the range was first computed (the row count or viewport changed), so compute it again.
        f.DataAreaTop = f.Bands.DataAreaTop;
        var (firstRow, lastRow) = _layout.GetVisibleRowRangeWithOffset(scroll, style, dataSource, f.TopSummaryHeight);
        _lastFirstRow = firstRow;
        _lastLastRow = lastRow;
        f.IsMultiSort = dataSource.IsMultiSortActive;

        // Vertical extent rows may paint in: below header + top summaries, above a pinned footer.
        f.DataClipBottom = f.AdjustedViewportHeight - (style.PinBottomSummaryRows ? f.BottomSummaryHeight : 0) - f.FilterPanelHeight;
        f.DataClipHeight = Math.Max(0, f.DataClipBottom - f.DataAreaTop);
        f.ScrollingRowsTop = f.DataAreaTop + f.FrozenRowHeight;
        f.BottomBandTop = f.RowsClipBottom = f.DataClipBottom;
        if (f.FixedBottomRowCount > 0) PlaceBottomBand(f, scroll, style, 0);

        RowViewport.Update(dataSource, style, f.GroupPanelOffset, f.DataAreaTop, f.ScrollingRowsTop, f.DataClipBottom,
            scroll.OffsetY, f.FrozenRowCount, firstRow, lastRow, f.FixedBottomRowCount, f.BottomBandTop);

        // Transitions (#101): a group sliding open draws rows from below the viewport too, while they slide up into it
        CaptureTransitions(dataSource, selection, scroll, style, f.FrozenRowCount, f.ScrollingRowsTop, f.RowsClipBottom);
        int lastScrollingRow = dataSource.RowCount - f.FixedBottomRowCount - 1;
        if (_slideShift < 0)
            lastRow = rows.IsUniform(style)
                ? Math.Min(lastScrollingRow, lastRow + (int)MathF.Ceiling(-_slideShift / style.RowHeight) + 1)
                : Math.Min(lastScrollingRow, Math.Max(lastRow,
                    rows.GetScrollRowAt(rows.GetScrollTop(lastRow + 1, style) - _slideShift, style)) + 1);
        // Short rows that slide take the rows fixed below them along
        if (f.FixedBottomRowCount > 0) PlaceBottomBand(f, scroll, style, RowShift(dataSource.RowCount));
        f.DataClip = new KumikoRect(0, f.DataAreaTop, scroll.ViewportWidth,
            f.FixedBottomRowCount > 0 ? Math.Max(0, f.RowsClipBottom - f.DataAreaTop) : f.DataClipHeight);
        dataSource.PrepareCellTextCache(f.FrozenRowCount, Math.Max(0, lastRow - firstRow + 1), f.FixedBottomRowCount);
        PrepareRules(dataSource); // conditional formatting (#369): column ranges and the columns with row rules
        PrepareValueFlashes(dataSource, style); // #399: start the flashes queued since the last frame
        f.FirstRow = firstRow;
        f.LastRow = lastRow;

        // Sticky group headers (#174): pinned below the frozen rows, over the scrolling rows.
        f.PinnedBandBottom = PinnedGroupHeaders.Compute(dataSource, style, f.ScrollingRowsTop, scroll.OffsetY,
            f.FrozenRowCount, _pinnedGroupHeaders);

        // Every visible column, in pane order, for the bands that span the panes
        _allCols.Clear();
        _allCols.AddRange(_frozenCols);
        _allCols.AddRange(_scrollableCols);
        _allCols.AddRange(_rightFrozenCols);
        f.AllCols = _allCols;
    }

    /// <summary>Places the rows fixed at the bottom (#356), with the end of the scrolling rows moved by <paramref name="shift"/>.</summary>
    private static void PlaceBottomBand(GridFrame f, ScrollState scroll, KumikoStyle style, float shift)
    {
        f.BottomBandTop = f.Rows.GetBottomBandTop(f.DataAreaTop, scroll, style, shift);
        f.RowsClipBottom = Math.Min(f.DataClipBottom, f.BottomBandTop);
    }

    /// <summary>
    /// Paints one column pane: clipped to the pane's extent, its background (frozen panes), the row band (clipped to
    /// the data area), the header band (header cells, sort and filter glyphs, menu buttons) and the fixed rows (pinned and frozen).
    /// </summary>
    private void PaintPane(IDrawingContext ctx, GridFrame f, ColumnFreezeMode pane, KumikoSource dataSource,
        ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, EditSession? editSession)
    {
        var (left, width, cols) = pane switch
        {
            ColumnFreezeMode.Left => (f.HandleOffset, f.FrozenWidth, f.FrozenCols),
            ColumnFreezeMode.Right => (f.RightFrozenLeft, f.RightFrozenWidth, f.RightFrozenCols),
            // Always clipped to the pane (also without frozen columns): rows partly above the data area must not
            // reach the grouping panel, which is drawn before the translation.
            _ => (f.ScrollClipLeft, f.ScrollClipWidth, f.ScrollableCols),
        };
        // The right pane's extent, which its row band and header band clip their lines and cells to
        float rightLeft = pane == ColumnFreezeMode.Right ? left : 0;
        float rightWidth = pane == ColumnFreezeMode.Right ? width : 0;

        using (KumikoPaneClip.Begin(ctx, new KumikoRect(left, 0, width, f.AdjustedViewportHeight)))
        {
            if (pane == ColumnFreezeMode.Left)
                ctx.FillRect(new KumikoRect(left, 0, width, f.AdjustedViewportHeight), _paintCache.FrozenColumnBackground);
            else if (pane == ColumnFreezeMode.Right)
                DrawRightFrozenBackground(ctx, left, width, scroll, style);

            // Row band: further clipped to the data area (below the header and top summaries, above a pinned footer);
            // the header band is drawn after it with only the pane clip.
            DrawPaneRows(ctx, dataSource, cols, f.FirstRow, f.LastRow, scroll, selection, style, pane, f.FrozenWidth,
                editSession, f.TopSummaryHeight, f.FrozenRowCount, f.DataClip, rightLeft, rightWidth);
            DrawFirstLoadSkeleton(ctx, f, dataSource, cols, scroll, style); // in place of the rows (#390)
            PaintHeaderBand(ctx, f, pane, cols, dataSource, scroll, style, rightLeft, rightWidth);

            if (f.FrozenRowCount > 0)
                DrawFixedRows(ctx, f, dataSource, cols, 0, f.FrozenRowCount, scroll, selection, style, pane, editSession);
            if (f.FixedBottomRowCount > 0)
            {
                // Inside the data area below the rows fixed at the top, whatever the number of fixed rows
                ctx.Save();
                ctx.ClipRect(new KumikoRect(0, f.ScrollingRowsTop, scroll.ViewportWidth,
                    Math.Max(0, f.DataClipBottom - f.ScrollingRowsTop)));
                DrawFixedRows(ctx, f, dataSource, cols, dataSource.RowCount - f.FixedBottomRowCount, f.FixedBottomRowCount,
                    scroll, selection, style, pane, editSession);
                ctx.Restore();
            }
        }
    }

    /// <summary>The header band of a pane: header cells, sort indicators, filter icons and column menu buttons.</summary>
    private void PaintHeaderBand(IDrawingContext ctx, GridFrame f, ColumnFreezeMode pane,
        List<(KumikoColumn Column, float X, int OriginalIndex)> cols, KumikoSource dataSource, ScrollState scroll,
        KumikoStyle style, float rightLeft, float rightWidth)
    {
        DrawHeader(ctx, cols, scroll, style, pane, f.FrozenWidth, rightLeft, rightWidth, f.HandleOffset, f.RightHandleWidth);
        if (_bandSource != null) DrawPaneBands(ctx, f, pane, cols, scroll, style); // #346
        DrawSortIndicators(ctx, cols, scroll, style, pane, f.FrozenWidth, f.IsMultiSort);
        DrawFilterIcons(ctx, cols, scroll, style, pane, f.FrozenWidth);
        DrawColumnMenuButtons(ctx, cols, scroll, style);
        if (f.Bands.FilterRowHeight > 0) DrawFilterRow(ctx, f, pane, cols, dataSource, scroll, style); // #343
    }

    /// <summary>
    /// The bands that span every pane, in z-order: table summaries, group header and group summary rows with the
    /// load-more row (clipped to the data area), sticky group headers, the drag handle column, the pinned footer, the
    /// empty view and the busy indicator.
    /// </summary>
    private void PaintFullWidthBands(IDrawingContext ctx, GridFrame f, KumikoSource dataSource, ScrollState scroll,
        KumikoStyle style)
    {
        var allCols = f.AllCols;
        var rows = f.Rows;

        if (dataSource.TopSummaryCount > 0)
            DrawTableSummaryRows(ctx, dataSource, allCols, scroll, style, f.FrozenWidth,
                dataSource.ComputedTopSummaries, f.Bands.HeaderBottom, f.HandleOffset);

        if (dataSource.BottomSummaryCount > 0 && !style.PinBottomSummaryRows)
        {
            float bottomSummaryY = f.DataAreaTop + RowsHeight(dataSource, style) - scroll.OffsetY
                + RowShift(dataSource.RowCount) + KumikoGridGeometry.BottomSummaryOffset(style, dataSource);
            DrawTableSummaryRows(ctx, dataSource, allCols, scroll, style, f.FrozenWidth,
                dataSource.ComputedBottomSummaries, bottomSummaryY, f.HandleOffset);
        }

        // Full-width rows (group headers + group summaries) outside the column clips, clipped to the data area
        // (below header + top summaries) so they don't scroll over the header
        float dataClipTop = f.DataAreaTop;
        using (KumikoPaneClip.Begin(ctx,
                   new KumikoRect(0, dataClipTop, scroll.ViewportWidth,
                       (f.FixedBottomRowCount > 0 ? f.RowsClipBottom : f.AdjustedViewportHeight) - dataClipTop)))
        {
            for (int row = f.FirstRow; row <= f.LastRow; row++)
            {
                // The rows after a sliding group's header are drawn below it only (#101)
                if (_slideAnchor >= 0 && row == _slideAnchor + 1)
                {
                    ctx.Save();
                    ctx.ClipRect(new KumikoRect(0, _slideTop, scroll.ViewportWidth,
                        Math.Max(0, f.AdjustedViewportHeight - _slideTop)));
                }

                float rowY = rows.GetRowY(row, f.DataAreaTop, scroll, style)
                    + RowShift(row);

                if (dataSource.IsGroupHeaderRow(row))
                    DrawGroupHeaderRow(ctx, dataSource, row, rowY, allCols, scroll, style, f.FrozenWidth, f.HandleOffset);
                else if (dataSource.IsGroupSummaryRow(row))
                    DrawGroupSummaryRow(ctx, dataSource, row, rowY, allCols, scroll, style, f.FrozenWidth, f.HandleOffset);
            }
            if (_slideAnchor >= 0 && _slideAnchor + 1 >= f.FirstRow && _slideAnchor + 1 <= f.LastRow) ctx.Restore();

            if (f.FixedBottomRowCount == 0)
                DrawLoadMoreRow(ctx, dataSource, scroll, style, f.DataAreaTop, f.LoadMoreHeight, f.HandleOffset,
                    f.RightHandleWidth);
        }
        if (f.FixedBottomRowCount > 0 && f.LoadMoreHeight > 0)
        {
            // Below the rows fixed at the bottom, so outside their clip
            using (KumikoPaneClip.Begin(ctx, new KumikoRect(0, f.ScrollingRowsTop, scroll.ViewportWidth,
                       Math.Max(0, f.DataClipBottom - f.ScrollingRowsTop))))
                DrawLoadMoreRow(ctx, dataSource, scroll, style, f.DataAreaTop, f.LoadMoreHeight, f.HandleOffset,
                    f.RightHandleWidth);
        }

        // Sticky group headers (#174): on top of every pane's rows, inside the data area below the frozen rows.
        // Innermost first, so a pushed-up inner header slides under the outer ones.
        if (_pinnedGroupHeaders.Count > 0)
        {
            using (KumikoPaneClip.Begin(ctx, new KumikoRect(0, f.ScrollingRowsTop, scroll.ViewportWidth,
                       Math.Max(0, f.RowsClipBottom - f.ScrollingRowsTop))))
            {
                for (int i = _pinnedGroupHeaders.Count - 1; i >= 0; i--)
                {
                    var pinned = _pinnedGroupHeaders[i];
                    DrawGroupHeaderRow(ctx, dataSource, pinned.Row, pinned.Y, allCols, scroll, style, f.FrozenWidth,
                        f.HandleOffset, isPinned: true);
                }
            }
        }

        if (style.ShowRowDragHandle)
        {
            DrawDragHandleColumn(ctx, dataSource, f.FirstRow, f.LastRow, scroll, style,
                f.HandleOffset, f.RightHandleWidth, f.TopSummaryHeight, f.FrozenRowCount, f.FrozenRowHeight,
                f.AdjustedViewportHeight, f.FixedBottomRowCount, f.BottomBandTop, f.DataClipBottom,
                _pinnedGroupHeaders.Count > 0 ? f.PinnedBandBottom : float.NegativeInfinity);
        }

        // Pinned bottom summary (footer): drawn on top of all scrolling data — and after the drag-handle
        // column so row grip icons never paint over it — at the viewport bottom. Its opaque, full-width
        // SummaryRowBackgroundColor covers the rows behind it; the scroll range already reserves
        // bottomSummaryHeight so the last row scrolls to exactly the footer's top edge. Hit testing and
        // keyboard ensure-visible exclude this band (see KumikoHitTester / EnsureCurrentCellVisible).
        if (dataSource.BottomSummaryCount > 0 && style.PinBottomSummaryRows)
        {
            float pinnedBottomSummaryY = f.AdjustedViewportHeight - f.FilterPanelHeight - f.BottomSummaryHeight;
            DrawTableSummaryRows(ctx, dataSource, allCols, scroll, style, f.FrozenWidth,
                dataSource.ComputedBottomSummaries, pinnedBottomSummaryY, f.HandleOffset);
        }

        float newRow = KumikoGridGeometry.NewRowHeight(style, dataSource, KumikoNewRowPosition.Bottom); // an empty grid's new-item row stays above the text
        DrawEmptyView(ctx, dataSource, style, new KumikoRect(0, f.DataAreaTop + newRow, scroll.ViewportWidth,
            f.DataClipHeight - newRow)); // #326
        DrawBusyIndicator(ctx, style, scroll.ViewportWidth, f.DataAreaTop, f.DataClipBottom); // KumikoRenderer.Busy.cs (#327)
        DrawPageLoading(ctx, dataSource, style, scroll.ViewportWidth, f.DataAreaTop, f.DataClipBottom); // #345
    }

    /// <summary>The drag ghosts: a dragged (or settling) column header and a dragged row.</summary>
    private void PaintOverlays(IDrawingContext ctx, GridFrame f, KumikoSource dataSource,
        IReadOnlyList<KumikoColumn> columns, ScrollState scroll, KumikoStyle style, int dragColumnIndex,
        float dragColumnScreenX, int dragRowIndex, float dragRowScreenY)
    {
        var animations = _inputController?.Animations;
        if (DrawGroupDrag(ctx, dataSource, columns, dragColumnIndex, style, -f.GroupPanelOffset))
        {
            // Drawn over the grouping panel (#347)
        }
        else if (dragColumnIndex >= 0)
        {
            DrawColumnDragOverlay(ctx, columns, dragColumnIndex, dragColumnScreenX, scroll, style,
                animations?.LiftProgress ?? 1f);
        }
        else if (animations is { IsDropping: true, DropColumn: { } dropped } && IndexOf(columns, dropped) is var droppedIndex
                 && droppedIndex >= 0)
        {
            // A dropped header settles into its slot while its shadow fades (#101)
            float p = animations.DropProgress;
            DrawColumnDragOverlay(ctx, columns, droppedIndex,
                animations.DropFromX + (animations.DropToX - animations.DropFromX) * p, scroll, style, 1f - p);
        }

        if (dragRowIndex >= 0)
            DrawRowDragOverlay(ctx, dataSource, columns, dragRowIndex, dragRowScreenY, scroll, style,
                f.GroupPanelOffset, f.HandleOffset, f.RightHandleWidth);
        else
            _ghostItem = null; // the next drag reads its row's texts afresh
    }
}
