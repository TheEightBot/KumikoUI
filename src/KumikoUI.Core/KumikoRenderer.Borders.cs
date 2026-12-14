using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core;

// Per-cell and per-row borders (#400). A border is appended to a reused buffer while the cells are drawn and flushed
// after the grid lines, so it sits above them; the current cell's border is drawn again over it. Each side is a filled
// strip inside the rectangle, so neighboring borders never overlap and a pane clip never cuts one in half.
public sealed partial class KumikoRenderer
{
    /// <summary>One border waiting to be drawn: a rectangle, its sides, its color and its width.</summary>
    private readonly record struct BorderOp(KumikoRect Rect, KumikoBorderSides Sides, KumikoColor Color, float Width);

    private readonly List<BorderOp> _borders = new();
    private readonly KumikoPaint _borderPaint = new() { IsAntiAlias = false };

    /// <summary>Queues the border a cell style asks for, around <paramref name="rect"/> (nothing when it sets none).</summary>
    private void QueueBorder(KumikoCellStyle? cellStyle, KumikoRect rect)
    {
        if (cellStyle is not { BorderColor: { } color }) return;
        QueueBorder(rect, cellStyle.BorderSides, color, cellStyle.BorderWidth);
    }

    /// <summary>Queues a border with the style's defaults applied: all sides, 1 pixel.</summary>
    private void QueueBorder(KumikoRect rect, KumikoBorderSides? sides, KumikoColor color, float? width)
    {
        var s = sides ?? KumikoBorderSides.All;
        float w = width ?? 1f;
        if (s == KumikoBorderSides.None || !(w > 0f) || rect.Width <= 0f || rect.Height <= 0f) return;
        _borders.Add(new BorderOp(rect, s, color, w));
    }

    /// <summary>
    /// Queues a row style's border around the cells of one pane: from the first column's left edge to the last column's
    /// right edge. The row's outer ends (left and right) belong to the grid's first and last pane only.
    /// </summary>
    private void QueueRowBorder(KumikoRowStyle? rowStyle, List<(KumikoColumn Column, float X, int OriginalIndex)> cols,
        ScrollState scroll, ColumnFreezeMode mode, float rowY, float rowHeight)
    {
        if (rowStyle is not { BorderColor: { } color } || cols.Count == 0) return;

        var first = cols[0];
        var last = cols[^1];
        float left = ColumnScreenX(first.X, scroll, first.Column.Pane);
        float right = ColumnScreenX(last.X, scroll, last.Column.Pane) + last.Column.Width;

        // The panes' column lists are filled before any row is drawn (the pane rectangles are set later in the frame)
        bool leftmost = mode == ColumnFreezeMode.Left || (mode == ColumnFreezeMode.None && _frozenCols.Count == 0) ||
                        (mode == ColumnFreezeMode.Right && _frozenCols.Count == 0 && _scrollableCols.Count == 0);
        bool rightmost = mode == ColumnFreezeMode.Right || (mode == ColumnFreezeMode.None && _rightFrozenCols.Count == 0) ||
                         (mode == ColumnFreezeMode.Left && _scrollableCols.Count == 0 && _rightFrozenCols.Count == 0);

        var sides = rowStyle.BorderSides ?? KumikoBorderSides.All;
        if (!leftmost) sides &= ~KumikoBorderSides.Left;
        if (!rightmost) sides &= ~KumikoBorderSides.Right;
        QueueBorder(new KumikoRect(left, rowY, right - left, rowHeight), sides, color, rowStyle.BorderWidth);
    }

    /// <summary>Draws the queued borders and empties the queue; true when any was drawn.</summary>
    private bool FlushBorders(IDrawingContext ctx)
    {
        if (_borders.Count == 0) return false;
        for (int i = 0; i < _borders.Count; i++)
            DrawBorder(ctx, _borders[i]);
        _borders.Clear();
        return true;
    }

    /// <summary>Draws a header cell's own border now: headers have no grid lines drawn over them.</summary>
    private void DrawHeaderBorder(IDrawingContext ctx, KumikoCellStyle? hStyle, KumikoRect rect)
    {
        if (hStyle is not { BorderColor: { } color }) return;
        var sides = hStyle.BorderSides ?? KumikoBorderSides.All;
        float w = hStyle.BorderWidth ?? 1f;
        if (sides == KumikoBorderSides.None || !(w > 0f)) return;
        DrawBorder(ctx, new BorderOp(rect, sides, color, w));
    }

    private void DrawBorder(IDrawingContext ctx, in BorderOp op)
    {
        var r = op.Rect;
        float w = Math.Min(op.Width, Math.Min(r.Width, r.Height) / 2f);
        if (!(w > 0f)) return;
        _borderPaint.Color = op.Color;

        bool top = (op.Sides & KumikoBorderSides.Top) != 0;
        bool bottom = (op.Sides & KumikoBorderSides.Bottom) != 0;
        if (top) ctx.FillRect(new KumikoRect(r.X, r.Y, r.Width, w), _borderPaint);
        if (bottom) ctx.FillRect(new KumikoRect(r.X, r.Bottom - w, r.Width, w), _borderPaint);

        // The side strips run between the top and bottom ones, so a translucent color is not drawn twice in a corner
        float sideY = top ? r.Y + w : r.Y;
        float sideHeight = r.Bottom - (bottom ? w : 0f) - sideY;
        if (sideHeight <= 0f) return;
        if ((op.Sides & KumikoBorderSides.Left) != 0)
            ctx.FillRect(new KumikoRect(r.X, sideY, w, sideHeight), _borderPaint);
        if ((op.Sides & KumikoBorderSides.Right) != 0)
            ctx.FillRect(new KumikoRect(r.Right - w, sideY, w, sideHeight), _borderPaint);
    }
}
