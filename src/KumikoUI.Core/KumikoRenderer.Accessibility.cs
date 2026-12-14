using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core;

/// <summary>
/// The texts custom renderers give the accessibility tree (#456), asked with the context they draw with. Null without a custom
/// renderer, or when it has no text of its own.
/// </summary>
public partial class KumikoRenderer
{
    /// <summary>What a custom header renderer says for a column.</summary>
    internal string? AccessibleHeaderText(KumikoColumn column, int columnIndex, KumikoStyle style, in KumikoRect bounds)
    {
        var renderer = ResolveHeaderCellRenderer(column, _headerCellRenderer);
        if (ReferenceEquals(renderer, DefaultHeaderCellRenderer)) return null;
        _paintCache.Update(style);
        var context = new HeaderCellRenderContext(
            bounds, bounds, column, columnIndex, column.SortDirection, column.SortOrder, column.ActiveFilter != null,
            style, column.HeaderCellStyle, _paintCache, _paintCache.HeaderText,
            column.HeaderCellStyle?.TextAlignment ?? KumikoTextAlignment.Left);
        return renderer.GetAccessibleText(in context);
    }

    /// <summary>What a custom group header renderer says for a group.</summary>
    internal string? AccessibleGroupText(KumikoSource source, GroupHeaderInfo group, int row, bool isPinned, KumikoStyle style, in KumikoRect bounds)
    {
        var description = DescriptionFor(source, group.Level);
        if ((description.CustomHeaderRenderer ?? GroupHeaderRenderer) is not { } renderer || renderer is TextGroupHeaderRenderer) return null;
        _paintCache.Update(style);
        var context = new GroupHeaderRenderContext(
            bounds, bounds, row, isPinned, group, description,
            group.GetTitle(), group.GetCountText(), KumikoSource.GetCaptionSummaryText(group), style, _paintCache);
        return renderer.GetAccessibleText(in context);
    }

    /// <summary>What a custom summary renderer says for a summary value.</summary>
    internal string? AccessibleSummaryText(ComputedSummaryRow summary, GroupHeaderInfo? group, KumikoColumn column, string displayText,
        KumikoSummaryRowKind kind, KumikoStyle style, in KumikoRect bounds)
    {
        if (ResolveSummaryRenderer(summary, column.PropertyName) is not { } renderer) return null;
        _paintCache.Update(style);
        summary.RawValues.TryGetValue(column.PropertyName, out object? rawValue);
        var context = new SummaryCellRenderContext(
            bounds, bounds, kind, summary, group, column, displayText, rawValue, style, _paintCache,
            group is null ? _paintCache.SummaryText : _paintCache.GroupSummaryText, column.TextAlignment);
        return renderer.GetAccessibleText(in context);
    }
}
