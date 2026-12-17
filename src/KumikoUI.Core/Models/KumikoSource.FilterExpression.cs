namespace KumikoUI.Core.Models;

// Cross-column filter expression (#408): a tree of AND/OR groups of column conditions, ANDed with the column filters,
// the predicate and the search. The source keeps a read-only copy; each view build captures an immutable evaluation
// tree from it (FilterExpressionSpec), with one reader per referenced column, so a build on a worker never reads the
// live tree or the columns.
public partial class KumikoSource
{
    private KumikoFilterExpression? _filterExpression;

    // The column keys the expression's conditions name, for ItemPropertyImpact; empty without an expression.
    private HashSet<string> _filterExpressionKeys = new(StringComparer.Ordinal);

    /// <summary>
    /// The cross-column filter expression (#408), or null for none: a read-only copy of the tree last passed to
    /// <see cref="SetFilterExpression"/>. Change a <see cref="KumikoFilterExpression.Clone"/> of it and set that.
    /// </summary>
    public KumikoFilterExpression? FilterExpression => _filterExpression;

    /// <summary>
    /// Raised on the source's thread after <see cref="FilterExpression"/> changed: through
    /// <see cref="SetFilterExpression"/>, <see cref="ClearAllFilters"/> or <see cref="KumikoLayoutState.ApplyTo(KumikoSource)"/>.
    /// </summary>
    public event EventHandler<KumikoFilterExpressionChangedEventArgs>? FilterExpressionChanged;

    /// <summary>
    /// Set or clear (null) the cross-column filter expression: a row is shown only when it passes the expression,
    /// every column filter, the predicate set with <see cref="SetFilter"/> and, in filter mode, the search. The tree is
    /// copied (later changes to <paramref name="expression"/> do nothing until it is set again), the view is rebuilt
    /// once (in the background for a large source, see <see cref="BackgroundRebuildThreshold"/>) and
    /// <see cref="FilterExpressionChanged"/> is raised.
    /// </summary>
    /// <remarks>
    /// Column keys are matched against the current columns at every rebuild, so columns added later (for example
    /// generated from the items) are picked up; a condition whose key matches no column is inactive. Unlike the
    /// filter popup, the expression is not limited to columns that allow filtering. While it has conditions, a change
    /// of an item property that a referenced column reads rebuilds the view. It is saved in
    /// <see cref="KumikoLayoutState.FilterExpression"/>. With a <see cref="RemoteSource"/> or
    /// <see cref="VirtualSource"/> the server filters by it (<see cref="Data.KumikoQuery.FilterExpression"/>).
    /// </remarks>
    /// <param name="expression">The root of the tree, or null to clear it.</param>
    /// <exception cref="ArgumentException">The tree is deeper than <see cref="KumikoFilterExpression.MaxDepth"/>, or contains itself.</exception>
    /// <exception cref="InvalidOperationException">
    /// Called from a thread other than the source's, or a <see cref="RemoteSource"/> or <see cref="VirtualSource"/> is set
    /// whose server lacks <see cref="Data.KumikoRemoteCapabilities.FilterExpression"/>.
    /// </exception>
    public void SetFilterExpression(KumikoFilterExpression? expression)
    {
        VerifyAccess();
        if (expression == null && _filterExpression == null) return;
        if (expression != null) VerifyTakesFilterExpression();
        var copy = expression?.CloneReadOnly();
        var old = StoreFilterExpression(copy);
        _paging?.OnQueryChanging(serverQuery: true);
        RequestRebuild();
        FilterExpressionChanged?.Invoke(this, new KumikoFilterExpressionChangedEventArgs(old, copy));
        NoteQueryChanged(Data.KumikoQueryChanges.FilterExpression);
    }

    /// <exception cref="InvalidOperationException">The rows come from a server that takes no expression.</exception>
    internal void VerifyTakesFilterExpression()
    {
        if (!TakesFilterExpression) throw new InvalidOperationException(ExpressionRemoteMessage);
    }

    /// <summary>Store a read-only tree (or null) and the keys it names; returns the tree it replaced.</summary>
    private KumikoFilterExpression? StoreFilterExpression(KumikoFilterExpression? expression)
    {
        var old = _filterExpression;
        _filterExpression = expression;
        var keys = new HashSet<string>(StringComparer.Ordinal);
        if (expression != null) CollectKeys(expression, keys);
        _filterExpressionKeys = keys;
        InvalidateFilterSummary();
        return old;
    }

    private static void CollectKeys(KumikoFilterExpression node, HashSet<string> keys)
    {
        if (!node.IsGroup)
        {
            if (!string.IsNullOrEmpty(node.ColumnKey)) keys.Add(node.ColumnKey);
            return;
        }
        foreach (var child in node.Children)
            CollectKeys(child, keys);
    }

    /// <summary>Whether the expression has a condition on a current column (so it can hide rows). Allocates nothing.</summary>
    private bool IsFilterExpressionActive
    {
        get
        {
            if (_filterExpressionKeys.Count == 0) return false;
            for (int i = 0; i < _columns.Count; i++)
                if (_filterExpressionKeys.Contains(_columns[i].LayoutKey)) return true;
            return false;
        }
    }

    /// <summary>Whether <paramref name="column"/> is named by a condition of the expression.</summary>
    private bool FilterExpressionReads(KumikoColumn column) =>
        _filterExpressionKeys.Count > 0 && _filterExpressionKeys.Contains(column.LayoutKey);

    /// <summary>Whether a change of <paramref name="propName"/> on an item hides or shows rows through the expression.</summary>
    private bool FilterExpressionReadsProperty(string propName)
    {
        if (_filterExpressionKeys.Count == 0 || ServerCapabilities != null) return false; // a server's rows stay until it is asked again
        foreach (var col in _columns)
        {
            if (!_filterExpressionKeys.Contains(col.LayoutKey)) continue;
            // A value accessor, a computer or the item itself (empty path) may depend on any property; an expression
            // column on the properties it reads; unbound storage on its own name (#378).
            if (col.ValueDependsOn(propName))
                return true;
        }
        return false;
    }

    /// <summary>Whether a change of a column setting changes which rows the expression keeps.</summary>
    private bool FilterExpressionAffectedBy(KumikoColumn column, string? columnProperty)
    {
        if (_filterExpressionKeys.Count == 0) return false;
        return columnProperty switch
        {
            // The key the column is matched by may have changed, to or from a referenced one.
            nameof(KumikoColumn.Key) or nameof(KumikoColumn.PropertyName) => true,
            nameof(KumikoColumn.ValueAccessor) or nameof(KumikoColumn.ColumnType)
                or nameof(KumikoColumn.ValueComputer) or nameof(KumikoColumn.Expression) or nameof(KumikoColumn.IsUnbound) // #378
                or nameof(KumikoColumn.FilterCompareOptions) => FilterExpressionReads(column), // #373
            _ => false,
        };
    }

    /// <summary>
    /// The expression as an evaluation tree for one pass over the items, or null when it has no active condition.
    /// For a build on a worker (<paramref name="forWorker"/>) the conditions are copies.
    /// </summary>
    private FilterExpressionSpec? CaptureFilterExpression(KumikoComparer comparer, bool forWorker = false)
    {
        if (_filterExpression == null || ServerCapabilities != null || !IsFilterExpressionActive) return null; // else the server filters
        var byKey = new Dictionary<string, KumikoColumn>(StringComparer.Ordinal);
        foreach (var column in _columns)
        {
            string key = column.LayoutKey;
            if (!string.IsNullOrEmpty(key)) byKey.TryAdd(key, column);
        }
        var readers = new Dictionary<KumikoColumn, ItemReader>();
        return FilterExpressionSpec.Capture(_filterExpression, byKey, readers, comparer, forWorker);
    }
}

/// <summary>
/// A filter expression captured for one view build: an immutable tree of groups and conditions whose columns are
/// resolved, each with its reader (shared by the conditions on one column), type and comparer. Inactive nodes are
/// left out, so an empty group never reaches it.
/// </summary>
internal sealed class FilterExpressionSpec
{
    private readonly bool _isOr;
    private readonly bool _negated;
    private readonly FilterExpressionSpec[]? _children;
    private readonly ItemReader? _reader;
    private readonly FilterCondition? _condition;
    private readonly KumikoColumnType _columnType;
    private readonly KumikoComparer? _comparer;

    private FilterExpressionSpec(bool isOr, bool negated, FilterExpressionSpec[] children)
    {
        _isOr = isOr;
        _negated = negated;
        _children = children;
    }

    private FilterExpressionSpec(bool negated, ItemReader reader, FilterCondition condition, KumikoColumnType type,
        KumikoComparer comparer)
    {
        _negated = negated;
        _reader = reader;
        _condition = condition;
        _columnType = type;
        _comparer = comparer;
    }

    /// <summary>The evaluation tree of <paramref name="node"/>, or null when it has no active condition.</summary>
    public static FilterExpressionSpec? Capture(KumikoFilterExpression node, Dictionary<string, KumikoColumn> columns,
        Dictionary<KumikoColumn, ItemReader> readers, KumikoComparer comparer, bool forWorker)
    {
        if (!node.IsGroup)
        {
            if (string.IsNullOrEmpty(node.ColumnKey) || !columns.TryGetValue(node.ColumnKey, out var column))
                return null; // an unknown column: the condition is inactive
            if (!readers.TryGetValue(column, out var reader))
                readers[column] = reader = new ItemReader(column);
            var condition = forWorker ? node.Condition!.Clone() : node.Condition!;
            return new FilterExpressionSpec(node.IsNegated, reader, condition, column.ColumnType,
                ConditionComparer(column, comparer));
        }

        List<FilterExpressionSpec>? children = null;
        foreach (var child in node.Children)
        {
            if (Capture(child, columns, readers, comparer, forWorker) is { } spec)
                (children ??= new()).Add(spec);
        }
        return children == null
            ? null // an empty group passes every row, so it is left out of its parent
            : new FilterExpressionSpec(node.Combination == FilterCombination.Or, node.IsNegated, children.ToArray());
    }

    /// <summary>
    /// The comparer a condition on <paramref name="column"/> uses: the column's filter comparer
    /// (<see cref="KumikoColumn.FilterCompareOptions"/>, #373), else the build's, so the expression compares as the
    /// column's own filter does.
    /// </summary>
    private static KumikoComparer ConditionComparer(KumikoColumn column, KumikoComparer comparer) =>
        column.ResolveFilterComparer(comparer);

    /// <summary>Whether <paramref name="item"/> passes this node.</summary>
    public bool Evaluate(object item)
    {
        bool result;
        if (_children == null)
        {
            var value = _reader!.Read(item);
            result = _columnType == KumikoColumnType.Boolean
                ? EvaluateBoolean(value, _condition!.Value, _comparer!)
                : _condition!.Evaluate(value, _columnType, _comparer!);
        }
        else if (_isOr)
        {
            result = false;
            foreach (var child in _children)
            {
                if (child.Evaluate(item)) { result = true; break; }
            }
        }
        else
        {
            result = true;
            foreach (var child in _children)
            {
                if (!child.Evaluate(item)) { result = false; break; }
            }
        }
        return result != _negated;
    }

    /// <summary>A Boolean column: the cell equals the condition's value (a bool, or text that reads as one); no value matches every row.</summary>
    private static bool EvaluateBoolean(object? cellValue, object? filterValue, KumikoComparer comparer)
    {
        if (!TryGetBoolean(filterValue, comparer, out bool wanted)) return filterValue == null;
        return TryGetBoolean(cellValue, comparer, out bool cell) && cell == wanted;
    }

    private static bool TryGetBoolean(object? value, KumikoComparer comparer, out bool result)
    {
        switch (value)
        {
            case null: result = false; return false;
            case bool b: result = b; return true;
            default: return bool.TryParse(comparer.Format(value).Trim(), out result);
        }
    }
}
