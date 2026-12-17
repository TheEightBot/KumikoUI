using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

// The header band rows above the column headers (#346).
public sealed partial class KumikoHitTester
{
    /// <summary>
    /// The hit at <paramref name="y"/> (below the grouping panel) in the band rows: a band's cell or its right edge, or
    /// the header cell of a column that has no band in that row, which reaches up there. The sort, filter and menu
    /// glyphs of such a column stay in the column header row, so nothing here hits them.
    /// </summary>
    private static KumikoHitInfo HitTestBandRows(float viewportX, float y, float contentX, float contentY, ScrollState scroll,
        KumikoStyle style, KumikoSource source, KumikoPointerDeviceType device)
    {
        var empty = new KumikoHitInfo { Region = HitRegion.EmptyArea, ContentX = contentX, ContentY = contentY };
        if (!ColumnDragGeometry.PaneAt(viewportX, source.Columns, scroll, style, out var pane, out float x)) return empty;

        int depth = source.BandDepth;
        int level = Math.Clamp((int)(y / style.BandHeaderHeight), 0, depth - 1);
        var columns = source.DisplayColumnArray;

        // Cell by cell from the left of the pane; "previous" is the cell whose edge the next one starts at.
        int previous = -1;
        float previousWidth = 0f;
        for (int i = 0; i < columns.Length;)
        {
            if (columns[i].Pane != pane)
            {
                i++;
                continue;
            }

            var (first, last) = source.BandCell(i, level);
            float width = 0f;
            for (int c = first; c <= last; c++) width += columns[c].Width;

            if (viewportX < x + width)
            {
                if (previous >= 0 && viewportX <= x + InteractionGeometry.ResizeGripReach(width, style, device) &&
                    CanResizeCell(source, previous, level))
                    return CellHit(source, previous, level, depth, grip: true, contentX, contentY);

                bool grip = viewportX >= x + width - InteractionGeometry.ResizeGripReach(width, style, device) &&
                            CanResizeCell(source, first, level);
                return CellHit(source, first, level, depth, grip, contentX, contentY);
            }

            x += width;
            previous = first;
            previousWidth = width;
            i = last + 1;
        }

        // Just right of the last cell its edge can still be grabbed
        return previous >= 0 && viewportX <= x + InteractionGeometry.ResizeGripReach(previousWidth, style, device) &&
               CanResizeCell(source, previous, level)
            ? CellHit(source, previous, level, depth, grip: true, contentX, contentY)
            : empty;
    }

    private static KumikoHitInfo CellHit(KumikoSource source, int display, int level, int depth, bool grip, float contentX,
        float contentY)
    {
        var column = source.DisplayColumnArray[display];
        var band = source.BandAt(column, level);
        return new KumikoHitInfo
        {
            Region = band != null
                ? grip ? HitRegion.BandResizeGrip : HitRegion.BandHeader
                : grip ? HitRegion.HeaderResizeGrip : HitRegion.HeaderCell,
            ColumnIndex = source.ToColumnIndex(display),
            Column = band == null ? column : null,
            Band = band,
            HeaderLevel = band != null ? level : depth,
            ContentX = contentX,
            ContentY = contentY,
        };
    }

    /// <summary>Whether the right edge of the cell that starts at <paramref name="display"/> resizes anything.</summary>
    private static bool CanResizeCell(KumikoSource source, int display, int level)
    {
        var columns = source.DisplayColumnArray;
        if (source.BandAt(columns[display], level) is { AllowResize: false }) return false;
        var (first, last) = source.BandCell(display, level);
        for (int i = first; i <= last; i++)
            if (IsResizable(columns[i])) return true;
        return false;
    }
}
