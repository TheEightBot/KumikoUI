using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core;

/// <summary>The rows a virtual source has not loaded yet (#360): a neutral bar per cell, and the report of each frame's rows.</summary>
public sealed partial class KumikoRenderer
{
    private readonly KumikoPaint _placeholderPaint = new() { IsAntiAlias = true }; // colored by BeginPlaceholderFrame
    private float _placeholderRadius;

    /// <summary>
    /// Draws one bar per cell instead of the row's values. No style resolver, value reader or cell renderer runs: the row
    /// has no item. Allocates nothing.
    /// </summary>
    private void DrawPlaceholderCells(IDrawingContext ctx, List<(KumikoColumn Column, float X, int OriginalIndex)> visibleCols,
        int row, float rowY, float rowHeight, ScrollState scroll, KumikoStyle style)
    {
        float height = Math.Min(style.CellFont.Size * 0.8f, rowHeight * 0.5f);
        float y = rowY + (rowHeight - height) / 2;
        foreach (var (column, columnX, index) in visibleCols)
        {
            if (column.ColumnType == KumikoColumnType.Selection) continue;
            var bar = PlaceholderBar(column, index, row, ColumnScreenX(columnX, scroll, column.Pane), y, height, style);
            if (bar.Width <= 0) continue;
            if (_placeholderRadius > 0) ctx.FillRoundRect(bar, _placeholderRadius, _placeholderPaint);
            else ctx.FillRect(bar, _placeholderPaint);
            if (_skeletonAnimates) IsSkeletonAnimating = true;
        }
    }

    /// <summary>
    /// The bar of a cell: 40 to 90 % of the space between the paddings, from a hash of the row and the column, so it is the
    /// same in every frame, and on the side the column's text is aligned to.
    /// </summary>
    private static KumikoRect PlaceholderBar(KumikoColumn column, int columnIndex, int row, float cellX, float y, float height,
        KumikoStyle style)
    {
        float padding = column.CellStyle?.Padding ?? style.CellPadding;
        float space = column.Width - 2 * padding;
        if (space <= 0) return default;
        uint hash = unchecked((uint)row * 2654435761u ^ (uint)(columnIndex + 1) * 2246822519u);
        hash ^= hash >> 15;
        float width = space * (0.4f + hash % 51 / 100f);
        float x = cellX + padding + (column.CellStyle?.TextAlignment ?? column.TextAlignment) switch
        {
            KumikoTextAlignment.Right => space - width,
            KumikoTextAlignment.Center => (space - width) / 2,
            _ => 0,
        };
        return new KumikoRect(x, y, width, height);
    }

    /// <summary>Tell the virtual source which rows this frame showed; it loads the missing ones after the frame.</summary>
    private void ObserveVirtualRows(KumikoSource source)
    {
        if (source.VirtualRowsOrNull is { } rows)
            rows.ObserveFrame(_lastFirstRow, _lastLastRow, source.EffectiveFrozenRowCount);
    }
}
