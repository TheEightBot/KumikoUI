using System.Diagnostics;

namespace KumikoUI.Core.Models;

// Computed and unbound columns (#378): the request event, the column wiring, and the name lookups group and
// summary descriptions use to find a column without a property.
public partial class KumikoSource
{
    /// <summary>
    /// Raised when a computed or unbound column needs a value the grid cannot produce: an
    /// <see cref="KumikoColumn.IsUnbound"/> column has no stored value for an item yet, an
    /// <see cref="KumikoColumn.Expression"/> failed to evaluate for an item, or a <see cref="KumikoColumn.ValueComputer"/>
    /// threw. Set <see cref="KumikoUnboundValueEventArgs.Value"/> to supply the value; otherwise the cell reads as null.
    /// </summary>
    /// <remarks>
    /// It is raised while the grid reads values: when a cell is drawn, and during sorting, filtering, grouping,
    /// summaries, search and export. During a background view build (<see cref="BackgroundRebuildThreshold"/>) it is
    /// raised on the worker thread, so a handler must be quick, thread-safe, and must not change the grid or its items.
    /// A value supplied for an unbound column is stored in the column, so the event is raised once per item.
    /// </remarks>
    public event EventHandler<KumikoUnboundValueEventArgs>? UnboundValueRequested;

    /// <summary>
    /// Raises <see cref="UnboundValueRequested"/> for <paramref name="column"/> and <paramref name="item"/>. True, with the
    /// value, when a handler supplied one. A handler that throws counts as no value.
    /// </summary>
    internal bool RequestUnboundValue(KumikoColumn column, object item, string? error, out object? value)
    {
        value = null;
        var handler = UnboundValueRequested;
        if (handler == null)
        {
            if (error != null) ReportComputedError(column, error);
            return false;
        }
        var args = new KumikoUnboundValueEventArgs(column, item, error);
        try
        {
            handler(this, args);
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or InsufficientExecutionStackException))
        {
            Trace.TraceWarning($"KumikoUI: an UnboundValueRequested handler threw: {ex.Message}");
            return false;
        }
        if (!args.HasValue) return false;
        value = args.Value;
        return true;
    }

    private readonly HashSet<(KumikoColumn, string)> _reportedComputedErrors = new();

    /// <summary>Traces an evaluation error nobody handles, once per column and message.</summary>
    private void ReportComputedError(KumikoColumn column, string error)
    {
        lock (_reportedComputedErrors) // a background build reports from its worker
        {
            if (_reportedComputedErrors.Count > 256 || !_reportedComputedErrors.Add((column, error))) return;
        }
        Trace.TraceWarning($"KumikoUI: column '{column.Header}' could not compute a value: {error}");
    }

    /// <summary>Connects <paramref name="column"/> to this source for its unbound value requests and changes.</summary>
    private void AttachComputedColumn(KumikoColumn column)
    {
        column.Owner = this;
        column.UnboundValueChanged += OnColumnUnboundValueChanged;
        column.UnboundValuesCleared += OnColumnUnboundValuesCleared;
        if (column.IsUnbound && string.IsNullOrEmpty(column.PropertyName) && string.IsNullOrEmpty(column.Key))
            Trace.TraceWarning($"KumikoUI: unbound column '{column.Header}' has no Key; give it one so saved layouts, " +
                               "grouping and summaries can name it.");
    }

    private void DetachComputedColumn(KumikoColumn column)
    {
        if (ReferenceEquals(column.Owner, this)) column.Owner = null;
        column.UnboundValueChanged -= OnColumnUnboundValueChanged;
        column.UnboundValuesCleared -= OnColumnUnboundValuesCleared;
    }

    /// <summary>
    /// An unbound value was set (from code or by an edit): handled like the item raising <c>PropertyChanged</c> for the
    /// column's name, so its cells refresh and a sort, filter, grouping or summary that reads the column follows.
    /// </summary>
    private void OnColumnUnboundValueChanged(KumikoColumn column, object item)
    {
        if (_disposed || _detached) return;
        VerifyAccess();
        OnItemValueChanged(item, column.ValueName);
    }

    private void OnColumnUnboundValuesCleared(KumikoColumn column)
    {
        if (_disposed || _detached) return;
        VerifyAccess();
        InvalidateCellText();
        _rowLayout?.InvalidateAll();
        if (ColumnShapesView(column)) RequestRebuild();
        else NotifyRedraw();
    }

    /// <summary>Whether the view's rows, groups or summaries read <paramref name="column"/>.</summary>
    private bool ColumnShapesView(KumikoColumn column)
    {
        if (column.SortDirection != KumikoSortDirection.None || column.ActiveFilter is { IsActive: true }) return true;
        if (_searchFiltersRows && _searchText.Length > 0 && column.IsSearchable) return true;
        string name = column.ValueName;
        if (name.Length == 0) return _groupDescriptions.Count > 0 || _tableSummaryRows.Count > 0;
        foreach (var group in _groupDescriptions)
            if (string.Equals(group.PropertyName, name, StringComparison.OrdinalIgnoreCase)) return true;
        foreach (var row in _tableSummaryRows)
            if (row.Columns.Any(c => string.Equals(c.PropertyName, name, StringComparison.OrdinalIgnoreCase))) return true;
        foreach (var row in _groupSummaryRows)
            if (row.Columns.Any(c => string.Equals(c.PropertyName, name, StringComparison.OrdinalIgnoreCase))) return true;
        return _captionSummary?.Columns.Any(c => string.Equals(c.PropertyName, name, StringComparison.OrdinalIgnoreCase)) == true;
    }

    /// <summary>
    /// The column a group or summary description named <paramref name="name"/> reads: the first whose
    /// <see cref="KumikoColumn.PropertyName"/> matches (ignoring case), else the first without a property whose
    /// <see cref="KumikoColumn.Key"/> matches; null when none does.
    /// </summary>
    private KumikoColumn? FindColumnByValueName(string name)
    {
        KumikoColumn? byKey = null;
        foreach (var column in _columns)
        {
            if (string.Equals(column.PropertyName, name, StringComparison.OrdinalIgnoreCase)) return column;
            if (byKey == null && column.HasValueName(name)) byKey = column;
        }
        return byKey;
    }

    /// <summary>
    /// Whether a change of the item property <paramref name="changed"/> affects the value a group or summary description
    /// named <paramref name="name"/> reads: through the computed column of that name when there is one (an expression's
    /// referenced properties, an unbound column's own name), otherwise the property path itself.
    /// </summary>
    private bool NameAffected(string name, string changed)
    {
        var column = FindColumnByValueName(name);
        if (column != null && (column.ActiveExpression != null || column.ReadsUnboundStorage))
            return column.OrderDependsOn(changed);
        return PropertyPathAffected(name, changed);
    }
}
