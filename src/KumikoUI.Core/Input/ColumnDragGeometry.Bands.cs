using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

// Header drags in a grid with header bands (#346): a column stays in its band, a band in its parent.
internal static partial class ColumnDragGeometry
{
    /// <summary>
    /// The pane at viewport <paramref name="x"/> and where its first column starts; false over a drag handle.
    /// </summary>
    public static bool PaneAt(float x, IReadOnlyList<KumikoColumn> columns, ScrollState scroll, KumikoStyle style,
        out ColumnFreezeMode pane, out float firstColumnLeft)
    {
        pane = ColumnFreezeMode.Left;
        PaneBounds(pane, columns, scroll, style, out float left, out float right, out firstColumnLeft);
        if (x >= left && x < right) return true;

        // Before the scrolling pane: in a viewport too narrow for both, the right-frozen pane is drawn on top
        pane = ColumnFreezeMode.Right;
        PaneBounds(pane, columns, scroll, style, out left, out right, out firstColumnLeft);
        if (x >= left && x < right) return true;

        pane = ColumnFreezeMode.None;
        PaneBounds(pane, columns, scroll, style, out left, out right, out firstColumnLeft);
        return x >= left && x < right;
    }

    /// <summary>
    /// The move a drop at viewport <paramref name="pointerX"/> makes when <c>Columns[columnIndex]</c> is dragged, or the
    /// cell of <paramref name="band"/> over it: null when everything stays where it is. The dragged cell moves among the
    /// cells next to it in its own header row (the columns and bands of its parent band, or of the pane at the top), as a
    /// whole and past whole cells, so a drop never splits a band or takes a column out of one.
    /// </summary>
    public static KumikoColumnReorderedEventArgs? DropAmongBands(KumikoSource source, int columnIndex, KumikoColumnBand? band,
        float pointerX, ScrollState scroll, KumikoStyle style)
    {
        int display = source.ToDisplayIndex(columnIndex);
        if (display < 0) return null;

        var columns = source.DisplayColumnArray;
        var dragged = columns[display];
        int level = source.BandLevelOf(dragged);
        if (band != null)
        {
            level = Array.IndexOf(source.BandNodeOf(dragged)?.Path ?? [], band);
            if (level < 0) return null; // the bands changed during the drag
        }

        var (blockFirst, blockLast) = source.BandCell(display, level);
        PaneBounds(dragged.Pane, source.Columns, scroll, style, out float paneLeft, out float paneRight, out float x);
        float pointer = Math.Clamp(pointerX, paneLeft, Math.Max(paneLeft, paneRight));

        // The cells the dragged one may move among
        int rangeFirst = display, rangeLast = display;
        if (level > 0)
        {
            (rangeFirst, rangeLast) = source.BandCell(display, level - 1);
        }
        else
        {
            while (rangeFirst > 0 && columns[rangeFirst - 1].Pane == dragged.Pane) rangeFirst--;
            while (rangeLast < columns.Length - 1 && columns[rangeLast + 1].Pane == dragged.Pane) rangeLast++;
        }
        for (int i = 0; i < rangeFirst; i++)
            if (columns[i].Pane == dragged.Pane) x += columns[i].Width;

        // Before the first of the other cells whose middle is right of the pointer, else after the last one
        int before = -1, after = -1;
        for (int i = rangeFirst; i <= rangeLast;)
        {
            var (first, last) = source.BandCell(i, level);
            float left = x;
            for (int c = first; c <= last; c++) x += columns[c].Width;
            i = last + 1;
            if (first == blockFirst) continue;

            if (pointer < (left + x) / 2)
            {
                before = first;
                break;
            }
            after = last;
        }
        if (before < 0 && after < 0 || before == blockLast + 1 || before < 0 && after == blockFirst - 1) return null;

        // Hidden columns of a band move and stay with it, so showing one later does not split the band.
        var all = source.Columns;
        bool InCell(int index, KumikoColumnBand? cell) =>
            cell != null && index >= 0 && index < all.Count && !all[index].IsVisible && source.BandAt(all[index], level) == cell;

        int oldFirst = source.ToColumnIndex(blockFirst), oldLast = source.ToColumnIndex(blockLast);
        while (InCell(oldFirst - 1, band)) oldFirst--;
        while (InCell(oldLast + 1, band)) oldLast++;
        var block = new List<KumikoColumn>(oldLast - oldFirst + 1);
        for (int i = oldFirst; i <= oldLast; i++)
        {
            int shown = source.ToDisplayIndex(i);
            if (shown >= blockFirst && shown <= blockLast || InCell(i, band)) block.Add(all[i]);
        }

        int insertAt;
        if (before >= 0)
        {
            insertAt = source.ToColumnIndex(before);
            var cell = source.BandAt(columns[before], level);
            while (InCell(insertAt - 1, cell)) insertAt--;
        }
        else
        {
            insertAt = source.ToColumnIndex(after) + 1;
            var cell = source.BandAt(columns[after], level);
            while (InCell(insertAt, cell)) insertAt++;
        }

        int newIndex = insertAt;
        for (int i = 0; i < insertAt; i++)
            if (block.Contains(all[i])) newIndex--;

        return new KumikoColumnReorderedEventArgs(oldFirst, newIndex, block[0])
        {
            Band = band, ColumnCount = block.Count, Block = block.ToArray(),
        };
    }
}
