using KumikoUI.Core.Components;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core;

/// <summary>The filter row under the column headers (#343), drawn pane by pane with the header band.</summary>
public sealed partial class KumikoRenderer
{
    private const float FilterRowClearSize = 8f;
    private const float FilterRowTextPadding = 6f;

    /// <summary>
    /// Draws one pane's part of the filter row: its background, each column's cell (operator, value or placeholder,
    /// clear button) and the line under the row. Allocation-free: a cell's text is cached on its column.
    /// </summary>
    private void DrawFilterRow(IDrawingContext ctx, GridFrame f, ColumnFreezeMode pane,
        List<(KumikoColumn Column, float X, int OriginalIndex)> cols, KumikoSource dataSource, ScrollState scroll,
        KumikoStyle style)
    {
        var (left, width) = pane switch
        {
            ColumnFreezeMode.Left => (f.HandleOffset, f.FrozenWidth),
            ColumnFreezeMode.Right => (f.RightFrozenLeft, f.RightFrozenWidth),
            _ => (f.ScrollClipLeft, f.ScrollClipWidth),
        };
        float top = f.Bands.ColumnHeaderBottom, height = f.Bands.FilterRowHeight, bottom = top + height;
        ctx.FillRect(new KumikoRect(left, top, width, height), _paintCache.FilterRowBackground);
        ctx.DrawLine(left, top, left + width, top, _paintCache.HeaderBorder); // the headers' border, under this background

        foreach (var (col, colX, columnIndex) in cols)
        {
            var cell = new KumikoRect(ColumnScreenX(colX, scroll, col.Pane), top, col.Width, height);
            if (style.ShowVerticalGridLines)
                ctx.DrawLine(cell.Right, top, cell.Right, bottom, _paintCache.GridLine);
            var kind = FilterRowCells.KindOf(col, AllowFiltering);
            if (kind == FilterRowCellKind.None) continue;
            DrawFilterCell(ctx, col, columnIndex, kind, cell, dataSource, style);
            if (ReferenceEquals(_inputController?.FilterRowColumn, col))
                ctx.DrawRect(cell.Inflate(-1, -1), _paintCache.CurrentCellBorder);
        }

        ctx.DrawLine(left, bottom, left + width, bottom, _paintCache.HeaderBorder);
    }

    private void DrawFilterCell(IDrawingContext ctx, KumikoColumn col, int columnIndex, FilterRowCellKind kind,
        KumikoRect cell, KumikoSource dataSource, KumikoStyle style)
    {
        var filter = FilterRowCells.ActiveFilter(col);
        bool filtered = filter != null;
        var operatorRect = FilterRowCells.OperatorRect(cell, kind, style);
        var clearRect = FilterRowCells.ClearRect(cell, filtered, style);

        if (operatorRect.Width > 0)
        {
            if (OverlayFor(HitRegion.FilterRowOperator, -1, columnIndex, -1) is { } overlay) ctx.FillRect(operatorRect, overlay);
            if (filter == null || FilterRowCells.IsEditable(filter)) // a summarized filter has no one operator
                ctx.DrawTextInRect(FilterRowCells.Symbol(FilterRowCells.CurrentOperator(col)), operatorRect,
                    _paintCache.FilterRowPlaceholder, KumikoTextAlignment.Center);
        }

        float textLeft = operatorRect.Width > 0 ? operatorRect.Right + 2 : cell.X + FilterRowTextPadding;
        var textRect = new KumikoRect(textLeft, cell.Y, Math.Max(0, clearRect.X - textLeft - 2), cell.Height);
        if (kind == FilterRowCellKind.Boolean)
            DrawFilterCheckBox(ctx, col, cell, textRect, filtered, dataSource, style);
        else if (filtered)
            ctx.DrawTextInRect(FilterRowCells.DisplayText(col, dataSource), textRect, _paintCache.FilterRowText);
        else
            ctx.DrawTextInRect(dataSource.Strings.FilterRowPlaceholder, textRect, _paintCache.FilterRowPlaceholder);

        if (clearRect.Width > 0)
        {
            if (OverlayFor(HitRegion.FilterRowClear, -1, columnIndex, -1) is { } overlay) ctx.FillRect(clearRect, overlay);
            float size = FilterRowClearSize * style.TextScale;
            style.IconProvider.DrawIcon(ctx, KumikoIcon.Remove,
                new KumikoRect(clearRect.X + (clearRect.Width - size) / 2, clearRect.Y + (clearRect.Height - size) / 2, size, size),
                _paintCache.FilterIcon);
        }
    }

    /// <summary>A Boolean column's cell: a box that is checked, empty, or (no filter) holds a dash.</summary>
    private void DrawFilterCheckBox(IDrawingContext ctx, KumikoColumn col, KumikoRect cell, KumikoRect textRect,
        bool filtered, KumikoSource dataSource, KumikoStyle style)
    {
        bool? keeps = filtered ? (col.FilterRowState ??= new FilterRowCellState()).Checked(col, dataSource) : null;
        if (filtered && keeps == null)
        {
            ctx.DrawTextInRect(FilterRowCells.DisplayText(col, dataSource), textRect, _paintCache.FilterRowText);
            return;
        }

        var box = CheckBoxGlyph.BoxBounds(cell);
        var state = !keeps.HasValue ? DrawnCheckState.Indeterminate
            : keeps.Value ? DrawnCheckState.Checked
            : DrawnCheckState.Unchecked;
        CheckBoxGlyph.Draw(ctx, box, state, style, _paintCache);
    }
}
