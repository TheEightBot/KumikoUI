using KumikoUI.Core.Hierarchy;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Layout;

/// <summary>
/// Where a tree's expander column shows the level of a row and its chevron (#463), in one place for drawing, hit testing,
/// the editor, row measurement and auto-fit. A row of the expander column is, after the cell padding: the indentation of
/// its level, the chevron's square (kept empty for a row without children, so siblings line up), a gap, the cell's
/// content. Allocation-free.
/// </summary>
internal static class TreeExpander
{
    /// <summary>The space between the chevron and the content.</summary>
    private const float Gap = 6f;

    /// <summary>How far the pill behind the chevron reaches past it.</summary>
    private const float PillMargin = 4f;

    private static float Padding(KumikoColumn column, KumikoStyle style) => column.CellStyle?.Padding ?? style.CellPadding;

    private static float Indent(KumikoSource source, KumikoHierarchyNode node, KumikoStyle style) =>
        Math.Min(node.Level, source.TreeMaxIndentLevel) * Math.Max(0f, source.TreeIndentWidth ?? style.GroupIndentWidth);

    /// <summary>
    /// The indentation as drawn: kept so that the chevron stays inside the column however narrow it is, because a node
    /// that cannot be reached cannot be expanded.
    /// </summary>
    private static float FittedIndent(KumikoSource source, KumikoHierarchyNode node, KumikoColumn column, KumikoStyle style) =>
        Math.Clamp(Indent(source, node, style), 0f,
            Math.Max(0f, column.Width - 2 * Padding(column, style) - style.GroupChevronSize));

    /// <summary>What the measured width of a column depends on besides its text: default unless it is the expander column.</summary>
    public static TreeIndent IndentOf(KumikoSource source, KumikoColumn column, KumikoStyle style) =>
        source.IsTree && ReferenceEquals(column, source.TreeExpanderColumn)
            ? new TreeIndent(source.TreeIndentWidth ?? style.GroupIndentWidth, source.TreeMaxIndentLevel, style.GroupChevronSize)
            : default;

    /// <summary>The node behind a cell of the expander column; null for every other cell and for a flat source.</summary>
    public static KumikoHierarchyNode? NodeAt(KumikoSource? source, int row, KumikoColumn column) =>
        source is { IsTree: true } && ReferenceEquals(column, source.TreeExpanderColumn) ? source.GetTreeNode(row) : null;

    /// <summary>The width a cell gives up to the indentation and the chevron: 0 outside the expander column.</summary>
    public static float Inset(KumikoSource? source, int row, KumikoColumn column, KumikoStyle style) =>
        NodeAt(source, row, column) is { } node
            ? FittedIndent(source!, node, column, style) + style.GroupChevronSize + Gap
            : 0f;

    /// <summary>The width the indentation and the chevron need in a column as wide as its content (auto-fit).</summary>
    public static float FullInset(KumikoSource source, int row, KumikoColumn column, KumikoStyle style) =>
        NodeAt(source, row, column) is { } node ? Indent(source, node, style) + style.GroupChevronSize + Gap : 0f;

    /// <summary>The part of a cell that is left for its content, its editor and its controls.</summary>
    public static KumikoRect ContentBounds(KumikoRect cell, KumikoSource? source, int row, KumikoColumn column, KumikoStyle style)
    {
        float inset = Math.Min(Inset(source, row, column, style), Math.Max(0f, cell.Width));
        return inset == 0f ? cell : new KumikoRect(cell.X + inset, cell.Y, cell.Width - inset, cell.Height);
    }

    /// <summary>The chevron's square in a cell of the expander column.</summary>
    public static KumikoRect ChevronRect(KumikoRect cell, KumikoSource source, KumikoHierarchyNode node, KumikoColumn column,
        KumikoStyle style)
    {
        float size = style.GroupChevronSize;
        return new KumikoRect(cell.X + Padding(column, style) + FittedIndent(source, node, column, style),
            cell.Y + (cell.Height - size) / 2, size, size);
    }

    /// <summary>The pill behind the chevron while it is hovered or pressed.</summary>
    public static KumikoRect Pill(KumikoRect chevron) =>
        new(chevron.X - PillMargin, chevron.Y - 3f, chevron.Width + 2 * PillMargin, chevron.Height + 6f);

    /// <summary>
    /// Whether a point <paramref name="x"/> from the left edge of a cell is on the chevron of a row that has children:
    /// over the whole row height, with the margins of a group header's chevron.
    /// </summary>
    public static bool IsOnChevron(float x, KumikoSource? source, int row, KumikoColumn column, KumikoStyle style,
        KumikoPointerDeviceType device)
    {
        if (NodeAt(source, row, column) is not { HasChildren: true } node) return false;
        float left = Padding(column, style) + FittedIndent(source!, node, column, style);
        return InteractionGeometry.IsOnChevron(x, left, style, device);
    }
}

/// <summary>The sizes that decide how far the rows of an expander column are indented.</summary>
internal readonly record struct TreeIndent(float Width, int MaxLevel, float ChevronSize);
