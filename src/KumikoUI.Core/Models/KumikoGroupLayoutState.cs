namespace KumikoUI.Core.Models;

/// <summary>One grouping level of a <see cref="KumikoLayoutState"/> (a <see cref="GroupDescription"/>).</summary>
public sealed class KumikoGroupLayoutState
{
    /// <summary>The <see cref="GroupDescription.PropertyName"/> the rows are grouped by.</summary>
    public string PropertyName { get; set; } = string.Empty;

    /// <summary>The <see cref="GroupDescription.Header"/>, or null for the column header.</summary>
    public string? Header { get; set; }

    /// <summary>The <see cref="GroupDescription.GroupSortDirection"/>. Default: ascending.</summary>
    public KumikoSortDirection SortDirection { get; set; } = KumikoSortDirection.Ascending;

    /// <summary>
    /// The <see cref="SummaryColumnDescription.PropertyName"/> of the <see cref="GroupDescription.SortBySummary"/>,
    /// or null when the groups sort by key. A saved <see cref="SummaryType.Custom"/> aggregate cannot be restored
    /// (its function is not saved), so a layout applied with one leaves the groups sorted by key.
    /// </summary>
    public string? SortSummaryPropertyName { get; set; }

    /// <summary>The <see cref="SummaryColumnDescription.SummaryType"/> of the <see cref="GroupDescription.SortBySummary"/>.</summary>
    public SummaryType? SortSummaryType { get; set; }
}
