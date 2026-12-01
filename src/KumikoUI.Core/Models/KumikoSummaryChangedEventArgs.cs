namespace KumikoUI.Core.Models;

/// <summary>
/// Data for <see cref="KumikoSource.SummaryChanged"/>: one aggregate of one column was added to or removed from
/// the editable summary row at runtime (#407).
/// </summary>
public sealed class KumikoSummaryChangedEventArgs : EventArgs
{
    /// <summary>Creates the data for a change.</summary>
    /// <param name="column">The column whose aggregate changed.</param>
    /// <param name="type">The aggregate.</param>
    /// <param name="enabled">Whether it was added (true) or removed (false).</param>
    /// <param name="row">The summary row that was changed.</param>
    /// <param name="rowCreated">Whether the source created <paramref name="row"/> for this change.</param>
    /// <param name="rowRemoved">Whether the source removed <paramref name="row"/> because this change emptied it.</param>
    public KumikoSummaryChangedEventArgs(KumikoColumn column, SummaryType type, bool enabled,
        TableSummaryRow row, bool rowCreated = false, bool rowRemoved = false)
    {
        Column = column;
        Type = type;
        Enabled = enabled;
        Row = row;
        RowCreated = rowCreated;
        RowRemoved = rowRemoved;
    }

    /// <summary>The column whose aggregate changed.</summary>
    public KumikoColumn Column { get; }

    /// <summary>The aggregate that was added or removed.</summary>
    public SummaryType Type { get; }

    /// <summary>True when the aggregate was added, false when it was removed.</summary>
    public bool Enabled { get; }

    /// <summary>The table summary row that was changed.</summary>
    public TableSummaryRow Row { get; }

    /// <summary>The name of <see cref="Row"/> (<see cref="TableSummaryRow.Name"/>).</summary>
    public string RowName => Row.Name;

    /// <summary>
    /// Whether the source created <see cref="Row"/> for this change, so a host that keeps its own collection of rows
    /// should add it.
    /// </summary>
    public bool RowCreated { get; }

    /// <summary>
    /// Whether the source removed <see cref="Row"/> because this change left it with no aggregate (only a row the
    /// source created is removed), so a host that keeps its own collection of rows should remove it.
    /// </summary>
    public bool RowRemoved { get; }
}
