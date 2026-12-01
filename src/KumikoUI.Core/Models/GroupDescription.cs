using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

/// <summary>
/// Describes how to group rows by a column value.
/// Multiple GroupDescriptions create multi-level (nested) grouping.
/// </summary>
public sealed class GroupDescription
{
    /// <summary>The column property name to group by.</summary>
    public string PropertyName { get; set; } = "";

    /// <summary>Optional display header override (defaults to column header).</summary>
    public string? Header { get; set; }

    /// <summary>
    /// Optional custom key selector. Given a raw cell value, returns the grouping key.
    /// Useful for bucketing (e.g., date ranges, numeric bands).
    /// If null, the raw cell value is used as the key.
    /// </summary>
    public Func<object?, object?>? KeySelector { get; set; }

    /// <summary>
    /// Optional custom display text formatter. Given the group key, returns display text.
    /// If null, ToString() is used.
    /// </summary>
    public Func<object?, string>? DisplayTextSelector { get; set; }

    /// <summary>
    /// Sort direction for groups. Default is ascending.
    /// </summary>
    public KumikoSortDirection GroupSortDirection { get; set; } = KumikoSortDirection.Ascending;

    /// <summary>
    /// Sorts this level's groups by an aggregate over each group's rows (the largest group's total first, the groups
    /// with the most rows first) instead of by key (#405). Null (the default) sorts by key. Only
    /// <see cref="SummaryColumnDescription.PropertyName"/>, <see cref="SummaryColumnDescription.SummaryType"/> and,
    /// for <see cref="SummaryType.Custom"/>, <see cref="SummaryColumnDescription.CustomAggregate"/> are used;
    /// <see cref="SummaryColumnDescription.Format"/> and <see cref="SummaryColumnDescription.Label"/> are ignored.
    /// <see cref="SummaryType.Count"/> counts the group's rows and ignores the property.
    /// </summary>
    /// <remarks>
    /// The aggregate is computed like a visible summary (numbers numerically, dates chronologically, null values
    /// skipped) over the rows left after filtering, and compared in <see cref="GroupSortDirection"/>: tapping the
    /// level's grouping-panel chip flips that direction, so it turns "largest first" into "smallest first" too.
    /// Groups with equal values fall back to key order (in the same direction), then to first appearance. A custom
    /// aggregate runs on a worker thread for a large source and must only read. Changing the sort property of an
    /// item reorders the groups.
    /// </remarks>
    public SummaryColumnDescription? SortBySummary { get; set; }

    /// <summary>
    /// Draws the content of the header of this level's groups (right of the chevron), instead of
    /// <see cref="KumikoUI.Core.KumikoRenderer.GroupHeaderRenderer"/> or the built-in text. Null (the default) uses those.
    /// </summary>
    public IGroupHeaderRenderer? CustomHeaderRenderer { get; set; }

    /// <summary>Creates an empty description; set <see cref="PropertyName"/> before use.</summary>
    public GroupDescription() { }

    /// <summary>Creates a description that groups by a column property.</summary>
    /// <param name="propertyName">The column property name to group by.</param>
    public GroupDescription(string propertyName)
    {
        PropertyName = propertyName;
    }

    /// <summary>Creates a description that groups by a column property with a custom header.</summary>
    /// <param name="propertyName">The column property name to group by.</param>
    /// <param name="header">Display header override for the group.</param>
    public GroupDescription(string propertyName, string header)
    {
        PropertyName = propertyName;
        Header = header;
    }
}
