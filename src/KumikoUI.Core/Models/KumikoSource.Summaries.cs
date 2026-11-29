namespace KumikoUI.Core.Models;

// Runtime summary editing (#407): add, remove or replace one column's aggregates in the editable table summary row,
// as a user's choice from a menu does. A change mutates the row's Columns list (which the source does not observe),
// so it requests one rebuild, then raises SummaryChanged for each aggregate that changed.
public sealed partial class KumikoSource
{
    /// <summary>The name given to a row the source creates when <see cref="EditableSummaryRowName"/> is not set.</summary>
    public const string DefaultEditableSummaryRowName = "Summaries";

    private string? _editableSummaryRowName;
    private readonly HashSet<TableSummaryRow> _autoCreatedSummaryRows = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Raised on the source's thread after <see cref="SetColumnSummary"/>, <see cref="ReplaceColumnSummaries"/> or
    /// <see cref="ClearColumnSummaries"/> added or removed an aggregate, once per aggregate, after the rebuild was
    /// requested.
    /// </summary>
    public event EventHandler<KumikoSummaryChangedEventArgs>? SummaryChanged;

    /// <summary>
    /// The <see cref="TableSummaryRow.Name"/> of the table summary row that runtime summary editing writes to. When
    /// it names no row, the row is created (at the bottom) on the first aggregate added. Null (the default) uses the
    /// first bottom row, and creates one named <see cref="DefaultEditableSummaryRowName"/> when there is none.
    /// </summary>
    public string? EditableSummaryRowName
    {
        get => _editableSummaryRowName;
        set { VerifyAccess(); _editableSummaryRowName = string.IsNullOrEmpty(value) ? null : value; }
    }

    /// <summary>
    /// Whether <paramref name="column"/> has <paramref name="type"/> in the editable summary row.
    /// </summary>
    /// <param name="column">The column.</param>
    /// <param name="type">The aggregate.</param>
    /// <returns>True when the row exists and holds that aggregate for the column's property.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="column"/> is null.</exception>
    public bool HasColumnSummary(KumikoColumn column, SummaryType type)
    {
        ArgumentNullException.ThrowIfNull(column);
        var row = FindEditableSummaryRow();
        return row != null && IndexOfColumnSummary(row, column, type) >= 0;
    }

    /// <summary>The built-in aggregates <paramref name="column"/> has in the editable summary row, in the row's order.</summary>
    /// <param name="column">The column.</param>
    /// <returns>A new list; empty when there are none.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="column"/> is null.</exception>
    public IReadOnlyList<SummaryType> GetColumnSummaries(KumikoColumn column)
    {
        ArgumentNullException.ThrowIfNull(column);
        var result = new List<SummaryType>();
        var row = FindEditableSummaryRow();
        if (row == null || string.IsNullOrEmpty(column.PropertyName)) return result;
        foreach (var description in row.Columns)
        {
            if (description.SummaryType != SummaryType.Custom
                && string.Equals(description.PropertyName, column.PropertyName, StringComparison.OrdinalIgnoreCase))
                result.Add(description.SummaryType);
        }
        return result;
    }

    /// <summary>
    /// Adds or removes one aggregate of <paramref name="column"/> in the editable summary row (see
    /// <see cref="EditableSummaryRowName"/>), creating the row when it is needed, and requests one rebuild. An added
    /// aggregate has no label (the <see cref="KumikoStrings"/> default applies) and takes the column's
    /// <see cref="KumikoColumn.Format"/> for the types whose result is in the column's unit. It goes after the
    /// column's other aggregates. Removing the last aggregate of a row the source created removes that row.
    /// </summary>
    /// <param name="column">The column to summarize; it needs a <see cref="KumikoColumn.PropertyName"/>.</param>
    /// <param name="type">A built-in aggregate; <see cref="SummaryType.Custom"/> is not supported here.</param>
    /// <param name="enabled">True to add the aggregate, false to remove it.</param>
    /// <returns>
    /// True when the row changed. False for no change: the aggregate was already in that state, the column has no
    /// property name, <paramref name="type"/> is Custom, or (when adding) <see cref="KumikoColumn.EffectiveAllowedSummaries"/>
    /// does not include it.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="column"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Called from a thread other than the source's.</exception>
    public bool SetColumnSummary(KumikoColumn column, SummaryType type, bool enabled)
    {
        ArgumentNullException.ThrowIfNull(column);
        VerifyAccess();
        return ApplyColumnSummaries(column, enabled ? new[] { type } : Array.Empty<SummaryType>(),
            enabled ? Array.Empty<SummaryType>() : new[] { type });
    }

    /// <summary>
    /// Makes the editable summary row hold exactly <paramref name="types"/> for <paramref name="column"/>: removes the
    /// column's other built-in aggregates and adds the missing ones (those the column does not allow are skipped), as
    /// one change with one rebuild. Aggregates already there keep their place and settings; a Custom aggregate of the
    /// column is left alone.
    /// </summary>
    /// <param name="column">The column; it needs a <see cref="KumikoColumn.PropertyName"/>.</param>
    /// <param name="types">The aggregates the column should have; empty removes them all.</param>
    /// <returns>True when the row changed.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    /// <exception cref="InvalidOperationException">Called from a thread other than the source's.</exception>
    public bool ReplaceColumnSummaries(KumikoColumn column, IEnumerable<SummaryType> types)
    {
        ArgumentNullException.ThrowIfNull(column);
        ArgumentNullException.ThrowIfNull(types);
        VerifyAccess();
        var wanted = new List<SummaryType>();
        foreach (var type in types)
            if (type != SummaryType.Custom && !wanted.Contains(type)) wanted.Add(type);
        var toRemove = new List<SummaryType>();
        foreach (var existing in GetColumnSummaries(column))
            if (!wanted.Contains(existing)) toRemove.Add(existing);
        return ApplyColumnSummaries(column, wanted, toRemove);
    }

    /// <summary>Removes every built-in aggregate of <paramref name="column"/> from the editable summary row.</summary>
    /// <param name="column">The column.</param>
    /// <returns>True when at least one aggregate was removed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="column"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Called from a thread other than the source's.</exception>
    public bool ClearColumnSummaries(KumikoColumn column) => ReplaceColumnSummaries(column, Array.Empty<SummaryType>());

    private bool ApplyColumnSummaries(KumikoColumn column, IReadOnlyList<SummaryType> toAdd, IReadOnlyList<SummaryType> toRemove)
    {
        if (string.IsNullOrEmpty(column.PropertyName)) return false;

        var row = FindEditableSummaryRow();
        var changes = new List<(SummaryType Type, bool Enabled)>();
        bool created = false;

        foreach (var type in toRemove)
        {
            if (row == null) break;
            int index = IndexOfColumnSummary(row, column, type);
            if (index < 0) continue;
            row.Columns.RemoveAt(index);
            changes.Add((type, false));
        }

        var allowed = column.EffectiveAllowedSummaries;
        foreach (var type in toAdd)
        {
            if (type == SummaryType.Custom || (allowed & type.ToFlag()) == 0) continue;
            if (row != null && IndexOfColumnSummary(row, column, type) >= 0) continue;
            if (row == null)
            {
                row = new TableSummaryRow(_editableSummaryRowName ?? DefaultEditableSummaryRowName, SummaryPosition.Bottom);
                _tableSummaryRows.Add(row);
                _autoCreatedSummaryRows.Add(row);
                created = true;
            }
            var description = new SummaryColumnDescription(column.PropertyName, type);
            if (UsesColumnUnit(type)) description.Format = column.Format;
            row.Columns.Add(description);
            changes.Add((type, true));
        }

        if (changes.Count == 0 || row == null) return false;

        bool removed = false;
        if (row.Columns.Count == 0 && _autoCreatedSummaryRows.Remove(row))
        {
            _tableSummaryRows.Remove(row);
            removed = true;
        }

        RequestRebuild();
        var handler = SummaryChanged;
        if (handler != null)
        {
            for (int i = 0; i < changes.Count; i++)
            {
                handler(this, new KumikoSummaryChangedEventArgs(column, changes[i].Type, changes[i].Enabled, row,
                    rowCreated: created && i == 0, rowRemoved: removed && i == changes.Count - 1));
            }
        }
        return true;
    }

    // The aggregates whose result is a value of the column (a variance or a count is not)
    private static bool UsesColumnUnit(SummaryType type) => type is SummaryType.Sum or SummaryType.Average
        or SummaryType.Min or SummaryType.Max or SummaryType.StdDev or SummaryType.StdDevPop;

    private TableSummaryRow? FindEditableSummaryRow()
    {
        foreach (var row in _tableSummaryRows)
        {
            if (_editableSummaryRowName != null
                ? row.Name == _editableSummaryRowName
                : row.Position == SummaryPosition.Bottom)
                return row;
        }
        return null;
    }

    private static int IndexOfColumnSummary(TableSummaryRow row, KumikoColumn column, SummaryType type)
    {
        if (string.IsNullOrEmpty(column.PropertyName)) return -1;
        for (int i = 0; i < row.Columns.Count; i++)
        {
            var description = row.Columns[i];
            if (description.SummaryType == type
                && string.Equals(description.PropertyName, column.PropertyName, StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return -1;
    }
}
