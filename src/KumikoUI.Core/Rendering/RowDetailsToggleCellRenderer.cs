using KumikoUI.Core.Models;

namespace KumikoUI.Core.Rendering;

/// <summary>
/// Draws the cells of a <see cref="KumikoRowDetailsColumn"/>: a chevron that points at the row's details when they are
/// open and away when not, and nothing for a row without any. The grid sets <see cref="Source"/> before it draws the
/// rows. Allocation-free.
/// </summary>
internal sealed class RowDetailsToggleCellRenderer : ICellRenderer
{
    private const float IconSize = 16f;

    /// <summary>The source whose rows are drawn.</summary>
    internal KumikoSource? Source { get; set; }

    /// <inheritdoc />
    public void Render(IDrawingContext ctx, in CellRenderContext cell)
    {
        if (Source?.RowDetailsOrNull is not { IsEnabled: true } details) return;
        object item = Source.GetItem(cell.Row);
        if (!details.CanExpand(item)) return;

        var bounds = cell.Bounds;
        float size = Math.Min(IconSize * cell.Style.TextScale, bounds.Width);
        var icon = new KumikoRect(bounds.X + (bounds.Width - size) / 2, bounds.Y + (bounds.Height - size) / 2, size, size);
        if (cell.PointerPosition != null)
            ctx.FillRoundRect(icon.Inflate(4, 4), 4, cell.IsPointerPressed ? cell.Paints.PressedOverlay : cell.Paints.HoverOverlay);
        cell.Style.IconProvider.DrawIcon(ctx, details.IsExpanded(item) ? KumikoIcon.GroupExpanded : KumikoIcon.GroupCollapsed,
            icon, cell.TextPaint);
    }
}
