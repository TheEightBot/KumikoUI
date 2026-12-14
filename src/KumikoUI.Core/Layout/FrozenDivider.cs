using KumikoUI.Core.Models;

namespace KumikoUI.Core.Layout;

/// <summary>
/// The geometry of the lines beside the frozen panes and of dragging them (#381), in viewport x. A position of a line is
/// the number of columns on its frozen side: the first ones of <see cref="KumikoSource.DisplayColumns"/> for the left
/// line, the last ones for the right line. Allocation-free.
/// </summary>
internal static class FrozenDivider
{
    /// <summary>The x of the left or right line as drawn, or NaN when that pane has no pinned column.</summary>
    public static float LineX(IReadOnlyList<KumikoColumn> columns, ColumnFreezeMode side, ScrollState scroll, KumikoStyle style)
    {
        var (left, right) = FrozenPanes.GetWidths(columns);
        var (leftHandle, rightHandle) = Handles(style);
        return side == ColumnFreezeMode.Left
            ? left > 0 ? leftHandle + left : float.NaN
            : right > 0 ? scroll.ViewportWidth - rightHandle - right : float.NaN;
    }

    /// <summary>How many columns the pane shows now, the ones the viewport is too narrow to pin (#268) not counted.</summary>
    public static int PinnedCount(KumikoSource source, ColumnFreezeMode side)
    {
        var columns = source.DisplayColumnArray;
        int count = 0;
        foreach (var column in columns)
            if (column.Pane == side) count++;
        return count;
    }

    /// <summary>
    /// The position whose column edge on screen is nearest to <paramref name="x"/>, among those the user may choose: no
    /// column that does not allow freezing changes sides, and the frozen columns fit their share of the viewport.
    /// </summary>
    /// <param name="source">The columns.</param>
    /// <param name="side">The line.</param>
    /// <param name="x">The pointer.</param>
    /// <param name="scroll">The viewport and its scroll position.</param>
    /// <param name="style">The grid style.</param>
    /// <param name="edge">The x of that column edge.</param>
    public static int Snap(KumikoSource source, ColumnFreezeMode side, float x, ScrollState scroll, KumikoStyle style, out float edge)
    {
        var columns = source.DisplayColumnArray;
        bool left = side == ColumnFreezeMode.Left;
        var (leftHandle, rightHandle) = Handles(style);
        var (leftWidth, rightWidth) = FrozenPanes.GetWidths(source.Columns);
        float scrollLeft = leftHandle + leftWidth, scrollRight = scroll.ViewportWidth - rightHandle - rightWidth;
        int pinned = PinnedCount(source, side);

        float total = 0f;
        foreach (var column in columns) total += column.Width;

        int best = pinned;
        edge = left ? scrollLeft : scrollRight;
        float distance = Math.Abs(x - edge);
        float width = 0f; // of the columns on the frozen side
        for (int count = 0; count <= columns.Length; count++)
        {
            if (count > 0)
            {
                var added = At(count - 1);
                var other = left ? ColumnFreezeMode.Right : ColumnFreezeMode.Left;
                if (added.FreezeMode == other || (added.FreezeMode != side && !added.AllowFreezing)) break;
                width += added.Width;
            }
            if (count == pinned) continue; // where it is now
            if (KeepsALockedColumn(count)) continue;
            if (count > pinned && !Fits(source, style, scroll.ViewportWidth, width + FrozenWidth(source, left ? ColumnFreezeMode.Right : ColumnFreezeMode.Left))) break;

            float at = count < pinned
                ? left ? leftHandle + width : scroll.ViewportWidth - rightHandle - width
                : left ? leftHandle + width - scroll.OffsetX : leftHandle + total - width - scroll.OffsetX;
            // A column edge scrolled under a frozen pane, or out of the grid, cannot be pointed at
            if (count > pinned && (at <= scrollLeft || at >= scrollRight)) continue;
            if (Math.Abs(x - at) >= distance) continue;
            (best, edge, distance) = (count, at, Math.Abs(x - at));
        }
        return best;

        KumikoColumn At(int position) => columns[left ? position : columns.Length - 1 - position];

        // Whether a frozen column that may not be unfrozen would end up on the scrolling side
        bool KeepsALockedColumn(int count)
        {
            for (int i = count; i < columns.Length && At(i).FreezeMode == side; i++)
                if (!At(i).AllowFreezing) return true;
            return false;
        }
    }

    /// <summary>
    /// Whether the user may put <paramref name="column"/> in the pane of <paramref name="mode"/>: it allows freezing, and
    /// the frozen columns would fit, so the layout would not unpin one again (<see cref="FrozenPanes.Resolve"/>).
    /// </summary>
    public static bool CanFreeze(KumikoColumn column, ColumnFreezeMode mode, KumikoSource source, KumikoStyle style, float viewportWidth)
    {
        if (!column.AllowFreezing) return false;
        if (mode == ColumnFreezeMode.None || column.FreezeMode == mode) return true;
        float frozen = FrozenWidth(source, ColumnFreezeMode.Left) + FrozenWidth(source, ColumnFreezeMode.Right);
        if (column.FreezeMode == ColumnFreezeMode.None) frozen += column.Width;
        return Fits(source, style, viewportWidth, frozen);
    }

    private static float FrozenWidth(KumikoSource source, ColumnFreezeMode mode)
    {
        float width = 0f;
        foreach (var column in source.DisplayColumnArray)
            if (column.FreezeMode == mode) width += column.Width;
        return width;
    }

    /// <summary>The rule of <see cref="FrozenPanes.Resolve"/>: nothing scrolls, or the frozen columns take at most their share.</summary>
    private static bool Fits(KumikoSource source, KumikoStyle style, float viewportWidth, float frozen)
    {
        float total = 0f;
        foreach (var column in source.DisplayColumnArray) total += column.Width;
        float area = viewportWidth - (style.ShowRowDragHandle ? style.RowDragHandleWidth : 0);
        float ratio = style.MaxFrozenColumnsWidthRatio;
        return total <= area || frozen <= area * (float.IsNaN(ratio) ? 0 : Math.Clamp(ratio, 0f, 1f));
    }

    private static (float Left, float Right) Handles(KumikoStyle style) =>
        !style.ShowRowDragHandle ? (0f, 0f)
        : style.RowDragHandlePosition == DragHandlePosition.Left ? (style.RowDragHandleWidth, 0f)
        : (0f, style.RowDragHandleWidth);
}
