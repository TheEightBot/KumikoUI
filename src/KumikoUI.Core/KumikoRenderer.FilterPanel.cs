using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core;

// The filter panel (#374): the active filters in words, and a button that clears them, at the bottom of the viewport.
public sealed partial class KumikoRenderer
{
    /// <summary>Draws the panel in viewport coordinates and publishes its button for the hit tester.</summary>
    private void DrawFilterPanel(IDrawingContext ctx, KumikoSource dataSource, ScrollState scroll, KumikoStyle style, float height)
    {
        _hitRegions.FilterPanelClear = default;
        if (height <= 0) return;

        float width = scroll.ViewportWidth, top = scroll.ViewportHeight - height, padding = style.CellPadding;
        ctx.FillRect(new KumikoRect(0, top, width, height), _paintCache.FilterPanelBackground);
        ctx.DrawLine(0, top, width, top, _paintCache.GridLine);

        var strings = dataSource.Strings;
        bool filtered = dataSource.IsFiltered;
        float textRight = width - padding;
        if (filtered && AllowFiltering)
        {
            float buttonWidth = Math.Min(ctx.MeasureText(strings.FilterPanelClearAll, _paintCache.FilterPanelButton).Width + 2 * padding, width / 2);
            var button = new KumikoRect(width - buttonWidth, top, buttonWidth, height);
            _hitRegions.FilterPanelClear = button;
            if (OverlayFor(HitRegion.FilterPanelClearAll, -1, -1, -1) is { } overlay) ctx.FillRect(button, overlay);
            ctx.DrawTextInRect(strings.FilterPanelClearAll,
                new KumikoRect(button.X + padding, top, Math.Max(0, buttonWidth - 2 * padding), height), _paintCache.FilterPanelButton);
            textRight = button.X;
        }

        if (textRight > padding)
            ctx.DrawTextInRect(filtered ? dataSource.GetFilterSummary() : strings.FilterPanelNoFilters,
                new KumikoRect(padding, top, textRight - padding, height), _paintCache.FilterPanelText);
    }
}
