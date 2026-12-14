using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core;

// The new-item row (#348): a placeholder across every pane, or the cells of the item being added.
public sealed partial class KumikoRenderer
{
    // Set just before each draw from the style, so the row allocates nothing per frame
    private readonly KumikoPaint _newRowBackground = new();
    private readonly KumikoPaint _newRowText = new() { IsAntiAlias = true };

    /// <summary>Where the last frame drew the new-item row, below the group panel; empty when it is hidden or off screen.</summary>
    private KumikoRect _newRowBand;

    /// <summary>
    /// Draws the new-item row inside the area its position belongs to: the fixed bands under the header (top), or the data
    /// area (bottom). Called after the rows and before the bands drawn over them.
    /// </summary>
    private void DrawNewRow(IDrawingContext ctx, GridFrame f, KumikoSource dataSource, ScrollState scroll,
        KumikoSelectionModel selection, KumikoStyle style, EditSession? editSession)
    {
        _newRowBand = default;
        if (!dataSource.IsNewRowShown) return;

        bool atTop = dataSource.NewRowPosition == KumikoNewRowPosition.Top;
        float top = NewRowLayout.GetTop(dataSource, style, f.DataAreaTop, scroll.OffsetY) + (atTop ? 0 : RowShift(dataSource.RowCount));
        var row = new KumikoRect(0, top, scroll.ViewportWidth, style.RowHeight);
        float clipTop = atTop ? f.Bands.TopSummaryBottom : f.ScrollingRowsTop;
        if (row.Y >= f.DataClipBottom || row.Bottom <= clipTop) return;
        _newRowBand = row;

        using (KumikoPaneClip.Begin(ctx, new KumikoRect(0, clipTop, scroll.ViewportWidth, Math.Max(0, f.DataClipBottom - clipTop))))
        {
            _newRowBackground.Color = style.NewRowBackgroundColor ?? style.BackgroundColor;
            ctx.FillRect(row, _newRowBackground);

            if (editSession?.PendingNewItem is { } item)
            {
                var rowStyle = style.RowStyleResolver?.Invoke(item);
                DrawNewRowPane(ctx, f.ScrollableCols, f.ScrollClipLeft, f.ScrollClipWidth, row, item, rowStyle, dataSource, scroll, selection, style, editSession);
                DrawNewRowPane(ctx, f.FrozenCols, f.HandleOffset, f.FrozenWidth, row, item, rowStyle, dataSource, scroll, selection, style, editSession);
                DrawNewRowPane(ctx, f.RightFrozenCols, f.RightFrozenLeft, f.RightFrozenWidth, row, item, rowStyle, dataSource, scroll, selection, style, editSession);
                using (KumikoPaneClip.Begin(ctx, row)) // the dividers of the panes, which the background covered
                {
                    if (f.FrozenWidth > 0) DrawFrozenColumnDivider(ctx, f.HandleOffset + f.FrozenWidth, scroll, style);
                    if (f.RightFrozenWidth > 0) DrawRightFrozenColumnDivider(ctx, f.RightFrozenLeft, scroll, style);
                }
            }
            else
            {
                if (OverlayFor(HitRegion.NewItemRow, -1, -1, -1) is { } overlay) ctx.FillRect(row, overlay);
                _newRowText.Color = style.NewRowTextColor ?? style.EmptyViewTextColor;
                _newRowText.Font = style.CellFont;
                float left = f.HandleOffset + style.CellPadding;
                ctx.DrawTextInRect(dataSource.Strings.NewRowPlaceholder,
                    new KumikoRect(left, top, Math.Max(0, scroll.ViewportWidth - f.RightHandleWidth - style.CellPadding - left), row.Height),
                    _newRowText, KumikoTextAlignment.Left, KumikoVerticalAlignment.Center, true);
                if (selection.IsNewRowCurrent)
                    ctx.DrawRect(new KumikoRect(row.X + 1, row.Y + 1, row.Width - 2, row.Height - 2), _paintCache.CurrentCellBorder);
            }
            ctx.DrawLine(0, row.Y, scroll.ViewportWidth, row.Y, _paintCache.GridLine);
            ctx.DrawLine(0, row.Bottom, scroll.ViewportWidth, row.Bottom, _paintCache.GridLine);
        }
    }

    /// <summary>The cells of the item being added in one pane, with its vertical grid lines and the current cell's border.</summary>
    private void DrawNewRowPane(IDrawingContext ctx, List<(KumikoColumn Column, float X, int OriginalIndex)> cols, float left,
        float width, KumikoRect row, object item, KumikoRowStyle? rowStyle, KumikoSource dataSource, ScrollState scroll,
        KumikoSelectionModel selection, KumikoStyle style, EditSession editSession)
    {
        if (width <= 0) return;
        using (KumikoPaneClip.Begin(ctx, new KumikoRect(left, row.Y, width, row.Height)))
        {
            DrawRowCells(ctx, dataSource, cols, NewRowLayout.RowIndex, row.Y, row.Height, item, rowStyle, scroll, style,
                isSelected: false, editSession);
            foreach (var (column, x, index) in cols)
            {
                float screenX = ColumnScreenX(x, scroll, column.Pane);
                ctx.DrawLine(screenX + column.Width, row.Y, screenX + column.Width, row.Bottom, _paintCache.GridLine);
                if (index == selection.NewRowColumn && selection.IsNewRowCurrent)
                    ctx.DrawRect(new KumikoRect(screenX, row.Y, column.Width, row.Height), _paintCache.CurrentCellBorder);
            }
        }
    }

    /// <summary>Whether a column's cell is drawn for the item being added: not a selection box or an action, which need a row.</summary>
    private static bool ShowsInNewRow(KumikoColumn column) =>
        column.ColumnType != KumikoColumnType.Selection && column.CustomCellRenderer is not IInteractiveCellRenderer;
}
