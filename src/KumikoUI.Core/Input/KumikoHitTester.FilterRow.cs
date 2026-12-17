using KumikoUI.Core.Components;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Input;

// The filter row (#343).
public sealed partial class KumikoHitTester
{
    /// <summary>
    /// The part of a filter row cell at <paramref name="viewportX"/>, for the column <paramref name="column"/> found
    /// there: its operator, its clear button, or the cell itself (also for a blank cell); the empty area elsewhere.
    /// </summary>
    private KumikoHitInfo HitTestFilterRow(KumikoHitInfo column, float viewportX, KumikoStyle style, ScrollState scroll,
        IReadOnlyList<KumikoColumn> columns)
    {
        if (column.Column is not { } col)
            return new KumikoHitInfo { Region = HitRegion.EmptyArea, ContentX = column.ContentX, ContentY = column.ContentY };

        var kind = FilterRowCells.KindOf(col, AllowFiltering);
        var region = HitRegion.FilterRowCell;
        if (kind != FilterRowCellKind.None)
        {
            var cell = new KumikoRect(KumikoScroller.GetColumnX(columns, style, scroll, column.ColumnIndex), 0, col.Width, 1);
            var clear = FilterRowCells.ClearRect(cell, FilterRowCells.ActiveFilter(col) != null, style);
            if (viewportX < FilterRowCells.OperatorRect(cell, kind, style).Right && FilterRowCells.HasOperator(kind))
                region = HitRegion.FilterRowOperator;
            else if (clear.Width > 0 && viewportX >= clear.X)
                region = HitRegion.FilterRowClear;
        }
        return new KumikoHitInfo
        {
            Region = region, ColumnIndex = column.ColumnIndex, Column = col,
            ContentX = column.ContentX, ContentY = column.ContentY,
        };
    }
}
