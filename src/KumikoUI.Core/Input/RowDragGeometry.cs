using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

/// <summary>
/// The geometry of a row drag, shared by the input controller (drag start, drop, edge autoscroll) and the renderer
/// (ghost and drop indicator), so the drop indicator always shows where the drop lands. Every y is in viewport
/// coordinates: from the top of the grid, grouping panel included. Allocation-free.
/// </summary>
/// <remarks>
/// The drop target is the row under the middle of the ghost (move semantics: the dragged row ends up at that index
/// and the rows in between shift by one). The ghost's middle is kept within the rows area, between the top of the
/// data area (below the grouping panel, header and top summaries) and the pinned summary footer, so the ghost never
/// covers the header and the target is always a row on screen. Rows come from the source's row layout, so with rows
/// of varying height (#320) the ghost is as tall as the dragged row and a drop splits at the real boundary between
/// rows. A pinned row (#356) drops only among the rows pinned with it, and no other row drops on a pinned one.
/// </remarks>
internal static class RowDragGeometry
{
    /// <summary>The top of the rows: below the grouping panel, the header and the top summary rows.</summary>
    public static float DataAreaTop(KumikoStyle style, KumikoSource dataSource) =>
        (dataSource.IsGroupingActive ? style.GroupPanelHeight : 0) + style.HeaderHeight +
        dataSource.TopSummaryCount * style.SummaryRowHeight;

    /// <summary>The top of the scrolling rows: below the frozen rows.</summary>
    public static float ScrollableTop(KumikoStyle style, KumikoSource dataSource) =>
        DataAreaTop(style, dataSource) + dataSource.RowLayout.GetFrozenHeight(style);

    /// <summary>The bottom of the rows area: the viewport bottom, or the top of the pinned summary footer.</summary>
    public static float RowsBottom(ScrollState scroll, KumikoStyle style, KumikoSource dataSource) =>
        scroll.ViewportHeight - style.GetPinnedBottomSummaryHeight(dataSource.BottomSummaryCount);

    /// <summary>The bottom of the scrolling rows: the top of the rows fixed at the bottom, or the bottom of the rows area.</summary>
    public static float ScrollableBottom(ScrollState scroll, KumikoStyle style, KumikoSource dataSource) =>
        dataSource.FixedBottomRowCount == 0
            ? RowsBottom(scroll, style, dataSource)
            : dataSource.RowLayout.GetBottomBandTop(DataAreaTop(style, dataSource), scroll, style);

    /// <summary>The top of visible row <paramref name="row"/>: fixed for a pinned or frozen row, scrolled otherwise.</summary>
    public static float RowTop(int row, ScrollState scroll, KumikoStyle style, KumikoSource dataSource) =>
        dataSource.RowLayout.GetRowY(row, DataAreaTop(style, dataSource), scroll, style);

    /// <summary>The height of the ghost of <paramref name="dragRow"/>: the height of the row's cells (<see cref="KumikoStyle.RowHeight"/> when unknown).</summary>
    public static float GhostHeight(int dragRow, KumikoStyle style, KumikoSource dataSource) =>
        dragRow >= 0 && dragRow < dataSource.RowCount ? dataSource.RowLayout.GetCellHeight(dragRow, style) : style.RowHeight;

    /// <summary>
    /// Keeps a ghost top so that the ghost's middle stays within the rows area (see the remarks). The ghost is as tall
    /// as <paramref name="dragRow"/> (<see cref="KumikoStyle.RowHeight"/> when it is -1).
    /// </summary>
    public static float ClampGhostTop(float ghostTop, ScrollState scroll, KumikoStyle style, KumikoSource dataSource,
        int dragRow = -1)
    {
        float half = GhostHeight(dragRow, style, dataSource) / 2;
        float min = DataAreaTop(style, dataSource) - half;
        float max = Math.Max(min, RowsBottom(scroll, style, dataSource) - half - 1);
        return Math.Clamp(ghostTop, min, max);
    }

    /// <summary>
    /// The visible row at viewport <paramref name="y"/>, clamped to the rows (-1 when there are none). Over the
    /// fixed rows it is a fixed row; between them the scroll offset counts. With <paramref name="dragRow"/> it is
    /// clamped to the rows that row can be dragged among (<see cref="KumikoSource.GetPinBand"/>).
    /// </summary>
    public static int RowAt(float y, ScrollState scroll, KumikoStyle style, KumikoSource dataSource, int dragRow = -1)
    {
        int rowCount = dataSource.RowCount;
        if (rowCount == 0 || style.RowHeight <= 0) return -1;

        int row = dataSource.RowLayout.GetRowAtY(y, DataAreaTop(style, dataSource), scroll, style);
        var (first, last) = dragRow >= 0 && dragRow < rowCount ? dataSource.GetPinBand(dragRow) : (0, rowCount - 1);
        // Between the scrolling rows and the rows fixed at the bottom (over a load-more row): the last scrolling row
        int bottom = dataSource.FixedBottomRowCount;
        if (row >= rowCount && bottom > 0 && y < ScrollableBottom(scroll, style, dataSource)) row = rowCount - bottom - 1;
        return Math.Clamp(row, first, last);
    }

    /// <summary>
    /// The drop target for a ghost of <paramref name="dragRow"/> whose top is at <paramref name="ghostTop"/>: the row
    /// under its middle.
    /// </summary>
    public static int DropTarget(float ghostTop, ScrollState scroll, KumikoStyle style, KumikoSource dataSource,
        int dragRow = -1) =>
        RowAt(ClampGhostTop(ghostTop, scroll, style, dataSource, dragRow) + GhostHeight(dragRow, style, dataSource) / 2,
            scroll, style, dataSource, dragRow);

    /// <summary>
    /// Whether a drop of <paramref name="dragRow"/> on <paramref name="target"/> can move it: a different data row
    /// in the same group, or pinned to the same end. (A sort or an unsupported source is reported by the drop itself.)
    /// </summary>
    public static bool IsDroppable(int dragRow, int target, KumikoSource dataSource) =>
        target >= 0 && target != dragRow && target < dataSource.RowCount && !dataSource.IsNonDataRow(target) &&
        dataSource.GetRowPinPosition(dragRow) is var pin && pin == dataSource.GetRowPinPosition(target) &&
        (pin != KumikoPinPosition.None || dataSource.AreInSameGroup(dragRow, target));

    /// <summary>
    /// The viewport y of the drop indicator for a drop of <paramref name="dragRow"/> on <paramref name="target"/>:
    /// below the target when the row moves down, above it when it moves up, kept within the area of the target's
    /// band (fixed or scrolling) so it never draws over the other.
    /// </summary>
    public static float IndicatorY(int dragRow, int target, ScrollState scroll, KumikoStyle style, KumikoSource dataSource)
    {
        float y = RowTop(target, scroll, style, dataSource)
            + (target > dragRow ? dataSource.RowLayout.GetRowHeight(target, style) : 0);
        float top = target < dataSource.FixedTopRowCount
            ? DataAreaTop(style, dataSource)
            : ScrollableTop(style, dataSource);
        float bottom = dataSource.IsFixedRow(target)
            ? RowsBottom(scroll, style, dataSource)
            : ScrollableBottom(scroll, style, dataSource);
        return Math.Clamp(y, top, Math.Max(top, bottom));
    }
}
