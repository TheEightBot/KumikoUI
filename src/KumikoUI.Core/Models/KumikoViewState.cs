using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;

namespace KumikoUI.Core.Models;

/// <summary>
/// How a grid shows its rows (the sort, the column filters, a filter predicate and the grouping) as an object a
/// view model can own. Bind it to the MAUI or Uno grid's <c>ViewState</c> property: the grid applies it, and writes
/// the user's sort, filter and grouping changes back into it, so the state survives the page being recreated and
/// one state can drive several grids.
/// </summary>
/// <remarks>
/// <para>
/// Columns are named by <see cref="KumikoColumn.Key"/>, else <see cref="KumikoColumn.PropertyName"/>, the rule
/// <see cref="KumikoLayoutState"/> uses. An entry for a name the grid has no column for is kept and ignored until
/// such a column appears.
/// </para>
/// <para>
/// Every change raises <see cref="Changed"/> and increments <see cref="Version"/>, and a grid applies each change as
/// one rebuild. Group several changes with <see cref="DeferChanges"/> so they raise one notification and cost one
/// rebuild:
/// <code>
/// using (state.DeferChanges())
/// {
///     state.Sorts.Clear();
///     state.Sorts.Add(new KumikoSortState("OrderDate", KumikoSortDirection.Descending));
///     state.Groups.Add(new GroupDescription("Region"));
/// }
/// </code>
/// </para>
/// <para>
/// Like <see cref="KumikoSource"/>, the state is used from the UI thread only. The grid does not watch the objects
/// inside the collections: replace an entry to change it. (A <see cref="GroupDescription"/> is shared with the
/// grid, which may change its <see cref="GroupDescription.GroupSortDirection"/> when the user reverses a grouping.)
/// </para>
/// </remarks>
public sealed class KumikoViewState : INotifyPropertyChanged
{
    private Func<object, bool>? _predicate;
    private int _version;
    private int _deferDepth;
    private bool _changedWhileDeferred;

    /// <summary>Creates an empty state: no sort, no filter and no grouping.</summary>
    public KumikoViewState()
    {
        Sorts.CollectionChanged += OnCollectionChanged;
        Filters.CollectionChanged += OnCollectionChanged;
        Groups.CollectionChanged += OnCollectionChanged;
    }

    /// <summary>
    /// The sorted columns in priority order: the first entry is the primary sort. The first entry for a column wins;
    /// later ones for the same column are ignored.
    /// </summary>
    public ObservableCollection<KumikoSortState> Sorts { get; } = new();

    /// <summary>
    /// The column filters, one per column (the first entry for a column wins). A column that does not allow
    /// filtering (<see cref="KumikoColumn.AllowFiltering"/>) ignores its entry.
    /// </summary>
    public ObservableCollection<KumikoColumnFilterState> Filters { get; } = new();

    /// <summary>The grouping, outermost level first (<see cref="KumikoSource.GroupDescriptions"/>).</summary>
    public ObservableCollection<GroupDescription> Groups { get; } = new();

    /// <summary>
    /// A filter predicate over the items, applied together with the column filters (<see cref="KumikoSource.SetFilter"/>),
    /// or null for none. It is not saved by <see cref="ToLayoutState"/>.
    /// </summary>
    public Func<object, bool>? Predicate
    {
        get => _predicate;
        set
        {
            if (Equals(_predicate, value)) return;
            _predicate = value;
            OnPropertyChanged(nameof(Predicate));
            NotifyChanged();
        }
    }

    /// <summary>
    /// Incremented once for every change (once per <see cref="DeferChanges"/> batch). Grids that share the state use
    /// it to tell a change they already show from a new one.
    /// </summary>
    public int Version => _version;

    /// <summary>
    /// Raised after the state changed: once per change, or once when the outermost <see cref="DeferChanges"/> scope
    /// ends. <see cref="Version"/> is already incremented.
    /// </summary>
    public event EventHandler? Changed;

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Start a batch: the changes made until the returned scope is disposed raise one <see cref="Changed"/> (and a
    /// bound grid rebuilds once) when it ends. Batches nest.
    /// </summary>
    /// <returns>A scope that ends the batch when disposed. Dispose it once.</returns>
    public IDisposable DeferChanges()
    {
        _deferDepth++;
        return new DeferScope(this);
    }

    /// <summary>Remove the sort, the column filters, the predicate and the grouping, as one change.</summary>
    public void Clear()
    {
        using (DeferChanges())
        {
            Sorts.Clear();
            Filters.Clear();
            Groups.Clear();
            Predicate = null;
        }
    }

    /// <summary>
    /// The sort, the column filters and the grouping as a <see cref="KumikoLayoutState"/>, so they can be saved with
    /// <see cref="KumikoLayoutState.ToJson"/> and read back with <see cref="FromLayoutState"/>. The predicate and
    /// delegates such as <see cref="GroupDescription.KeySelector"/> are not saved.
    /// </summary>
    /// <remarks>
    /// The layout has one column entry per sorted or filtered column and only the sort and filter of each are
    /// meaningful. Read it back with <see cref="FromLayoutState"/> or <see cref="LoadLayoutState"/>; applying it to a
    /// grid with <see cref="KumikoLayoutState.ApplyTo(KumikoSource)"/> would also reset those columns' visibility, freeze mode and
    /// sizing to their defaults.
    /// </remarks>
    /// <returns>A new layout, independent of this state.</returns>
    public KumikoLayoutState ToLayoutState()
    {
        var layout = new KumikoLayoutState();
        var byKey = new Dictionary<string, KumikoColumnLayoutState>(StringComparer.Ordinal);

        KumikoColumnLayoutState Entry(string key)
        {
            if (!byKey.TryGetValue(key, out var entry))
            {
                entry = new KumikoColumnLayoutState { Key = key };
                byKey.Add(key, entry);
                layout.Columns!.Add(entry);
            }
            return entry;
        }

        int order = 1;
        foreach (var sort in Sorts)
        {
            if (sort is null || string.IsNullOrEmpty(sort.ColumnKey) || sort.Direction == KumikoSortDirection.None) continue;
            var entry = Entry(sort.ColumnKey);
            if (entry.SortDirection != KumikoSortDirection.None) continue; // the first entry for a column wins
            entry.SortDirection = sort.Direction;
            entry.SortOrder = order++;
        }
        foreach (var filter in Filters)
        {
            if (filter is null || string.IsNullOrEmpty(filter.ColumnKey)) continue;
            var entry = Entry(filter.ColumnKey);
            entry.Filter ??= Copy(filter.Filter);
        }
        foreach (var group in Groups)
        {
            if (group is null || string.IsNullOrEmpty(group.PropertyName)) continue;
            layout.Groups!.Add(new KumikoGroupLayoutState
            {
                PropertyName = group.PropertyName,
                Header = group.Header,
                SortDirection = group.GroupSortDirection,
                SortSummaryPropertyName = group.SortBySummary?.PropertyName, // #405
                SortSummaryType = group.SortBySummary?.SummaryType,
            });
        }
        return layout;
    }

    /// <summary>
    /// A new state with the sort, the column filters and the grouping of <paramref name="layout"/>: one saved by
    /// <see cref="ToLayoutState"/>, or a whole grid layout taken with <see cref="KumikoLayoutState.Capture(KumikoSource)"/>.
    /// </summary>
    /// <param name="layout">The layout to read.</param>
    /// <returns>The new state.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="layout"/> is null.</exception>
    public static KumikoViewState FromLayoutState(KumikoLayoutState layout)
    {
        var state = new KumikoViewState();
        state.LoadLayoutState(layout);
        return state;
    }

    /// <summary>
    /// Replace the sort, the column filters and the grouping with those of <paramref name="layout"/>, as one change.
    /// The predicate is kept. A part the layout leaves out (null <see cref="KumikoLayoutState.Columns"/> or
    /// <see cref="KumikoLayoutState.Groups"/>) is kept as it is.
    /// </summary>
    /// <param name="layout">The layout to read.</param>
    /// <exception cref="ArgumentNullException"><paramref name="layout"/> is null.</exception>
    public void LoadLayoutState(KumikoLayoutState layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        using (DeferChanges())
        {
            if (layout.Columns is { } columns)
            {
                var sorts = columns
                    .Where(c => c is not null && !string.IsNullOrEmpty(c.Key) && c.SortDirection != KumikoSortDirection.None)
                    .OrderBy(c => c.SortOrder <= 0 ? int.MaxValue : c.SortOrder)
                    .Select(c => new KumikoSortState(c.Key, c.SortDirection))
                    .ToList();
                var filters = columns
                    .Where(c => c is not null && !string.IsNullOrEmpty(c.Key) && c.Filter is not null)
                    .Select(c => new KumikoColumnFilterState(c.Key, Copy(c.Filter!)))
                    .ToList();
                Replace(Sorts, sorts);
                Replace(Filters, filters);
            }
            if (layout.Groups is { } groups)
            {
                // Version 1 did not save the summary groups sort by: one set in code stays (#405)
                var current = layout.Version < 2 ? Groups.Where(g => g is not null).ToList() : new List<GroupDescription>();
                Replace(Groups, groups
                    .Where(g => g is not null && !string.IsNullOrEmpty(g.PropertyName))
                    .Select(g => new GroupDescription(g.PropertyName)
                    {
                        Header = g.Header,
                        GroupSortDirection = g.SortDirection,
                        // #405; a Custom aggregate is code and is not restored, as in KumikoLayoutState.ApplyTo
                        SortBySummary = g.SortSummaryType is { } type && type != SummaryType.Custom
                            ? new SummaryColumnDescription(g.SortSummaryPropertyName ?? "", type)
                            : current.Find(c => c.PropertyName == g.PropertyName)?.SortBySummary,
                    })
                    .ToList());
            }
        }
    }

    /// <summary>Replace the contents of <paramref name="collection"/>; does nothing when they are the same items.</summary>
    internal static void Replace<T>(ObservableCollection<T> collection, IReadOnlyList<T> items)
    {
        if (collection.Count == items.Count)
        {
            bool same = true;
            for (int i = 0; i < items.Count && same; i++)
                same = EqualityComparer<T>.Default.Equals(collection[i], items[i]);
            if (same) return;
        }
        collection.Clear();
        foreach (var item in items) collection.Add(item);
    }

    private static KumikoFilterLayoutState Copy(KumikoFilterLayoutState filter) => new()
    {
        SelectedValues = filter.SelectedValues is { } values ? new List<string>(values) : null,
        Condition1 = Copy(filter.Condition1),
        Condition2 = Copy(filter.Condition2),
        Combination = filter.Combination,
        PredefinedFilters = filter.PredefinedFilters is { } names ? new List<string>(names) : null,
    };

    private static KumikoFilterConditionLayoutState? Copy(KumikoFilterConditionLayoutState? condition) =>
        condition is null ? null : new KumikoFilterConditionLayoutState
        {
            TextOperator = condition.TextOperator,
            NumericOperator = condition.NumericOperator,
            DateOperator = condition.DateOperator,
            Value = condition.Value,
            ValueKind = condition.ValueKind,
        };

    /// <summary>
    /// Inside a <see cref="DeferChanges"/> batch: report a change even if no collection or property changes, for a
    /// change made to a shared object (a <see cref="GroupDescription"/>'s direction).
    /// </summary>
    internal void MarkChanged()
    {
        if (_deferDepth > 0) _changedWhileDeferred = true;
        else NotifyChanged();
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => NotifyChanged();

    private void NotifyChanged()
    {
        if (_deferDepth > 0)
        {
            _changedWhileDeferred = true;
            return;
        }
        _version++;
        OnPropertyChanged(nameof(Version));
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void EndDefer()
    {
        if (_deferDepth == 0 || --_deferDepth > 0) return;
        if (!_changedWhileDeferred) return;
        _changedWhileDeferred = false;
        NotifyChanged();
    }

    private void OnPropertyChanged(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private sealed class DeferScope : IDisposable
    {
        private KumikoViewState? _owner;

        public DeferScope(KumikoViewState owner) => _owner = owner;

        public void Dispose()
        {
            var owner = _owner;
            _owner = null; // a second Dispose does nothing
            owner?.EndDefer();
        }
    }
}
