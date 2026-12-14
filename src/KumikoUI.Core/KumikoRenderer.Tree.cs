using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core;

/// <summary>The expander column of a tree (#463): the chevron of a row and the room its level takes from the cell.</summary>
public partial class KumikoRenderer
{
    private readonly KumikoPaint _treeChevron = new() { IsAntiAlias = true };

    /// <summary>
    /// Draws the chevron of a row that has children in its expander cell <paramref name="cell"/>, and returns the part of
    /// <paramref name="content"/> (the padded cell) that is left for the value. The hit tester uses the same geometry.
    /// </summary>
    private KumikoRect DrawTreeExpander(IDrawingContext ctx, KumikoSource source, int row, int columnIndex, KumikoColumn column,
        KumikoRect content, KumikoRect cell, KumikoCellStyle? cellStyle, KumikoStyle style, bool isSelected)
    {
        if (TreeExpander.NodeAt(source, row, column) is not { } node) return content;

        if (node.HasChildren)
        {
            var chevron = TreeExpander.ChevronRect(cell, source, node, column, style);
            if (OverlayFor(KumikoHitTester.TreeExpanderRegion, row, columnIndex, -1) is { } overlay)
                ctx.FillRoundRect(TreeExpander.Pill(chevron), 4f, overlay);

            // The color of the text beside it, so it is as readable on a selected or styled row
            _treeChevron.Color = _paintCache.CellTextPaint(cellStyle, style, isSelected).Color;
            style.IconProvider.DrawIcon(ctx, node.IsExpanded ? KumikoIcon.GroupExpanded : KumikoIcon.GroupCollapsed, chevron,
                _treeChevron);
        }

        float inset = Math.Min(TreeExpander.Inset(source, row, column, style), Math.Max(0f, content.Width));
        return new KumikoRect(content.X + inset, content.Y, content.Width - inset, content.Height);
    }

    private readonly KumikoPaint _treeContextText = new() { IsAntiAlias = true };

    /// <summary>
    /// Whether a row is only there because a descendant matches the filter (#466).
    /// </summary>
    private static bool IsTreeContextRow(KumikoSource source, int row) => source.GetTreeNode(row) is { IsMatch: false };

    /// <summary>
    /// The text of a context row: muted and italic, so a match stands out without relying on color alone (the high
    /// contrast theme has one text color). A selected row keeps the color that is readable on the selection.
    /// </summary>
    private KumikoPaint TreeContextPaint(KumikoCellStyle? cellStyle, KumikoStyle style, bool isSelected)
    {
        var text = _paintCache.CellTextPaint(cellStyle, style, isSelected);
        _treeContextText.Color = isSelected ? text.Color : style.EmptyViewTextColor;
        _treeContextText.Font = (text.Font ?? style.CellFont) with { IsItalic = true };
        return _treeContextText;
    }
}
