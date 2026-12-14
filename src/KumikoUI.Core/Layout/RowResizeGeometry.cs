using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Layout;

/// <summary>Where the rows' resize grips are (#403): a band centered on the bottom edge of the cells of every data row.</summary>
internal static class RowResizeGeometry
{
    /// <summary>The least height a resized row can have: a line of the cell font.</summary>
    public static float MinHeight(KumikoStyle style) =>
        Math.Max(Math.Max(1f, style.MinRowHeight ?? 1f), MathF.Ceiling(style.CellFont.Size * 1.25f));

    /// <summary>A height set for a row, within the limits of <paramref name="style"/>.</summary>
    public static float Clamp(float height, KumikoStyle style)
    {
        float min = MinHeight(style);
        float max = style.MaxRowHeight is { } limit && limit >= min ? limit : float.MaxValue / 8;
        return Math.Clamp(height, min, max);
    }

    /// <summary>
    /// The data row whose grip is at (<paramref name="viewportX"/>, <paramref name="y"/>), y from the top of the grid
    /// without the grouping panel, when the rows start at <paramref name="dataTop"/>; -1 for none. A mouse or a pen finds
    /// it along the whole row, a finger only in the drag handle column: on cells it scrolls. Each half of a grip takes at
    /// most a third of its row.
    /// </summary>
    public static int GripRowAt(float viewportX, float y, float dataTop, ScrollState scroll, KumikoStyle style,
        KumikoSource source, KumikoPointerDeviceType device)
    {
        bool touch = device == KumikoPointerDeviceType.Touch;
        if (touch && !IsOnHandle(viewportX, scroll, style)) return -1;
        float half = (touch ? style.TouchRowResizeGripHeight : style.RowResizeGripHeight) / 2;
        if (!(half > 0) || y < dataTop) return -1;

        // Above its edge the pointer is on the row itself, below it on what follows
        var rows = source.RowLayout;
        int row = rows.GetRowAtY(y, dataTop, scroll, style);
        if (IsOnEdgeOf(row, y, half, dataTop, scroll, style, source)) return row;
        if (y - half < dataTop) return -1;
        int above = rows.GetRowAtY(y - half, dataTop, scroll, style);
        return above != row && IsOnEdgeOf(above, y, half, dataTop, scroll, style, source) ? above : -1;
    }

    private static bool IsOnEdgeOf(int row, float y, float half, float dataTop, ScrollState scroll, KumikoStyle style,
        KumikoSource source)
    {
        if (row < 0 || row >= source.RowCount || source.IsNonDataRow(row)) return false;
        if (source.IsVirtualActive) return false; // every row of a virtual source has the same height (#360)
        var rows = source.RowLayout;
        float height = rows.GetCellHeight(row, style);
        float edge = rows.GetRowY(row, dataTop, scroll, style) + height;
        return MathF.Abs(y - edge) <= Math.Min(half, height / 3);
    }

    private static bool IsOnHandle(float x, ScrollState scroll, KumikoStyle style) =>
        style.ShowRowDragHandle && (style.RowDragHandlePosition == DragHandlePosition.Left
            ? x < style.RowDragHandleWidth
            : x >= scroll.ViewportWidth - style.RowDragHandleWidth);
}
