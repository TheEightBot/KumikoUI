using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core;

// The always-visible grouping panel (#347): its hint while empty, and the drag of a header or a chip over it.
public sealed partial class KumikoRenderer
{
    private const float GroupDropMarkerWidth = 3f;

    /// <summary>Draws the hint of a panel that shows no chip, while a header can be dropped on it.</summary>
    private void DrawGroupPanelHint(IDrawingContext ctx, KumikoSource dataSource, ScrollState scroll, KumikoStyle style, float panelHeight)
    {
        if (_inputController is { AllowGroupingByDrag: false }) return;
        float x = style.CellPadding + 2;
        ctx.DrawTextInRect(dataSource.Strings.GroupPanelHint,
            new KumikoRect(x, 0, Math.Max(0f, scroll.ViewportWidth - 2 * x), panelHeight), _paintCache.GroupPanelLabel,
            KumikoTextAlignment.Left, KumikoVerticalAlignment.Center);
    }

    /// <summary>
    /// Draws what is dragged over the grouping panel: a marker in the gap it would drop in, and a chip under the
    /// pointer. <paramref name="top"/> is the panel's top in the current drawing space. Returns whether it drew the
    /// dragged header, which then has no ghost in the header row.
    /// </summary>
    private bool DrawGroupDrag(IDrawingContext ctx, KumikoSource dataSource, IReadOnlyList<KumikoColumn> columns,
        int dragColumnIndex, KumikoStyle style, float top)
    {
        if (_inputController is not { } input) return false;
        string text;
        if (input.DragChip is { } chip) text = KumikoHitTester.ChipText(chip, columns);
        else if (dragColumnIndex >= 0 && dragColumnIndex < columns.Count && input.GroupDropSlot >= 0) text = columns[dragColumnIndex].Header;
        else return false;

        var chips = _hitRegions.Chips;
        if (input.GroupDropSlot is >= 0 and var slot)
        {
            float gap = (InteractionGeometry.ChipGap * 2 + InteractionGeometry.ChipSeparatorWidth) / 2;
            float x = chips.Count == 0 ? style.CellPadding
                : slot < chips.Count ? chips[slot].Bounds.X - (slot == 0 ? InteractionGeometry.ChipGap + 1 : gap)
                : chips[^1].Bounds.Right + InteractionGeometry.ChipGap;
            ctx.FillRect(new KumikoRect(x - GroupDropMarkerWidth / 2, top + InteractionGeometry.ChipY(_hitRegions.PanelHeight) - 2,
                GroupDropMarkerWidth, InteractionGeometry.ChipHeight + 4), _paintCache.GroupChipAccent);
        }

        var paint = _paintCache.GroupChipText;
        float width = ctx.MeasureText(text, paint).Width + 2 * InteractionGeometry.ChipPadding;
        var ghost = new KumikoRect(input.GroupDragPoint.X - width / 2,
            top + input.GroupDragPoint.Y - InteractionGeometry.ChipHeight / 2, width, InteractionGeometry.ChipHeight);
        ctx.FillRoundRect(ghost, InteractionGeometry.ChipCornerRadius, _paintCache.GroupChipBackground);
        ctx.DrawRoundRect(ghost, InteractionGeometry.ChipCornerRadius, _paintCache.GroupChipBorder);
        ctx.DrawTextInRect(text, ghost, paint, KumikoTextAlignment.Center, KumikoVerticalAlignment.Center);
        return input.DragChip == null;
    }
}
