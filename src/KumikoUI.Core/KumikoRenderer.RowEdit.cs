using KumikoUI.Core.Editing;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core;

// The row being edited as a whole (#351): a bar at its leading edge, and the message of a refused row at its cell.
public sealed partial class KumikoRenderer
{
    private const float EditingRowIndicatorWidth = 3f;
    private readonly PaintMemo _rowEditPaints = new();

    /// <summary>
    /// Draws the bar of the row edit's row over the part of it between <paramref name="scrollingRowsTop"/> (its own top
    /// for a frozen row) and <paramref name="dataAreaBottom"/>. Coordinates are absolute except the two tops, which do
    /// not include <paramref name="groupPanelOffset"/>. Allocates nothing.
    /// </summary>
    private void DrawEditingRowIndicator(IDrawingContext ctx, EditSession editSession, KumikoRowLayout rows, ScrollState scroll,
        KumikoStyle style, float groupPanelOffset, float dataAreaTop, int frozenRowCount, float scrollingRowsTop, float dataAreaBottom)
    {
        int row = editSession.RowEditIndex;
        var color = style.EditingRowIndicatorColor ?? style.AccentColor;
        if (color.A == 0) return;
        if (editSession.IsNewItemPending && _newRowBand.Height > 0) // the item being added (#348)
        {
            float clipTop = Math.Max(_newRowBand.Y, style.HeaderHeight), clipBottom = Math.Min(_newRowBand.Bottom, dataAreaBottom);
            if (clipBottom > clipTop)
                ctx.FillRect(new KumikoRect(0, clipTop + groupPanelOffset, EditingRowIndicatorWidth, clipBottom - clipTop), _rowEditPaints.Get(color: color));
        }
        if (row < 0) return;

        float y = rows.GetRowY(row, dataAreaTop, scroll.OffsetY, style);
        float bottom = Math.Min(y + rows.GetRowHeight(row, style), dataAreaBottom);
        if (row >= frozenRowCount) y = Math.Max(y, scrollingRowsTop);
        if (bottom <= y) return;

        ctx.FillRect(new KumikoRect(0, y + groupPanelOffset, EditingRowIndicatorWidth, bottom - y), _rowEditPaints.Get(color: color));
    }
}
