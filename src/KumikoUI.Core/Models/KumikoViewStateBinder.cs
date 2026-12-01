namespace KumikoUI.Core.Models;

/// <summary>
/// Keeps a <see cref="KumikoSource"/> and a bound <see cref="KumikoViewState"/> in step (#393), for the MAUI and Uno
/// grids' <c>ViewState</c> property. The state is applied to the source as one batch (one rebuild) when it is bound,
/// when it changes and when the source's columns are replaced; a sort, filter or grouping change made in the grid
/// (by the user, or in code) is written back into the state once per rebuild.
/// </summary>
/// <remarks>
/// <para>
/// No loops: while the binder applies the state it ignores the source's notifications, and while it writes the
/// state it ignores the state's. <see cref="KumikoViewState.Version"/> records which change the source already shows,
/// so a state shared by several grids is applied by every other grid once and written by none of them in return.
/// </para>
/// <para>
/// A write-back compares what the source shows now with what it showed after the last apply or write
/// (<see cref="Snapshot"/>), so a change the source dropped (an unknown column, a column that does not allow
/// filtering, a canceled <see cref="KumikoSource.SortColumnsChanging"/>) is not written back as a user change; and
/// entries for columns the source does not have are kept.
/// </para>
/// </remarks>
internal sealed class KumikoViewStateBinder
{
    private readonly KumikoSource _source;
    private KumikoViewState? _state;
    private bool _connected = true;
    private bool _stateSubscribed;
    private bool _applying;
    private bool _writing;
    private int _appliedVersion = -1;
    private Snapshot? _last;

    /// <summary>Creates the binder over <paramref name="source"/>; no state is bound yet.</summary>
    public KumikoViewStateBinder(KumikoSource source)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _source.ViewChanged += OnSourceViewChanged;
        _source.ColumnsReplaced += OnSourceColumnsReplaced;
    }

    /// <summary>The bound state, or null.</summary>
    public KumikoViewState? State => _state;

    /// <summary>
    /// Bind <paramref name="state"/> (or unbind with null) and apply it to the source. Unbinding leaves the source's
    /// sort, filters and grouping as they are.
    /// </summary>
    public void SetState(KumikoViewState? state)
    {
        if (ReferenceEquals(state, _state)) return;
        UnsubscribeState();
        _state = state;
        _last = null;
        _appliedVersion = -1;
        if (state == null) return;
        if (_connected)
        {
            SubscribeState();
            Apply();
        }
    }

    /// <summary>
    /// Stop listening to the state, so a view model that outlives the grid does not keep it alive. The source is
    /// owned by the grid and stays subscribed.
    /// </summary>
    public void Disconnect()
    {
        _connected = false;
        UnsubscribeState();
    }

    /// <summary>
    /// Listen to the state again and apply it: it may have changed while disconnected, and the source may have been
    /// given new columns. Only the parts that differ are applied, so an unchanged state costs no rebuild.
    /// </summary>
    public void Reconnect()
    {
        _connected = true;
        if (_state == null) return;
        SubscribeState();
        Apply();
    }

    private void SubscribeState()
    {
        if (_stateSubscribed || _state == null) return;
        _state.Changed += OnStateChanged;
        _stateSubscribed = true;
    }

    private void UnsubscribeState()
    {
        if (!_stateSubscribed || _state == null) return;
        _state.Changed -= OnStateChanged;
        _stateSubscribed = false;
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        var state = _state;
        if (state == null || !ReferenceEquals(sender, state)) return;
        if (_writing)
        {
            _appliedVersion = state.Version; // our own write: the source already shows it
            return;
        }
        if (state.Version == _appliedVersion) return;
        Apply();
    }

    private void OnSourceColumnsReplaced(object? sender, EventArgs e)
    {
        // New column objects carry no sort or filter: the state wins, inside SetColumns' batch.
        if (_state != null && _connected) Apply();
    }

    private void OnSourceViewChanged(object? sender, KumikoViewChangedEventArgs e)
    {
        if (_state == null || !_connected || _applying || _writing || e.Kind != KumikoViewChangeKind.Rebuild) return;
        var now = Snapshot.Capture(_source);
        if (_last != null && now.SameAs(_last)) return;
        WriteBack(now);
    }

    /// <summary>Apply the whole state to the source as one batch, changing only the parts that differ.</summary>
    internal void Apply()
    {
        var state = _state;
        if (state == null) return;
        _applying = true;
        try
        {
            using (_source.BeginUpdate())
            {
                var byKey = ColumnsByKey(_source);
                ApplySorts(state, byKey);
                ApplyFilters(state, byKey);
                if (!Equals(_source.FilterPredicate, state.Predicate))
                    _source.SetFilter(state.Predicate);
                ApplyGroups(state);
            }
        }
        finally
        {
            _applying = false;
        }
        _last = Snapshot.Capture(_source);
        _appliedVersion = state.Version;
    }

    private void ApplySorts(KumikoViewState state, Dictionary<string, KumikoColumn> byKey)
    {
        var desired = new List<(KumikoColumn Column, KumikoSortDirection Direction)>();
        var seen = new HashSet<KumikoColumn>();
        foreach (var sort in state.Sorts)
        {
            if (sort is null || sort.Direction == KumikoSortDirection.None || string.IsNullOrEmpty(sort.ColumnKey)) continue;
            if (!byKey.TryGetValue(sort.ColumnKey, out var column) || !seen.Add(column)) continue;
            desired.Add((column, sort.Direction));
        }

        var current = _source.ActiveSortColumns;
        bool same = current.Count == desired.Count;
        for (int i = 0; same && i < desired.Count; i++)
            same = ReferenceEquals(current[i], desired[i].Column) && current[i].SortDirection == desired[i].Direction;
        if (same) return;

        _source.ClearSort();
        int order = 1;
        foreach (var (column, direction) in desired)
            _source.SetSort(column, direction, order++);
    }

    private void ApplyFilters(KumikoViewState state, Dictionary<string, KumikoColumn> byKey)
    {
        var desired = new Dictionary<KumikoColumn, KumikoFilterLayoutState>();
        foreach (var filter in state.Filters)
        {
            if (filter is null || string.IsNullOrEmpty(filter.ColumnKey)) continue;
            if (byKey.TryGetValue(filter.ColumnKey, out var column)) desired.TryAdd(column, filter.Filter);
        }

        foreach (var column in _source.Columns)
        {
            desired.TryGetValue(column, out var wanted);
            var current = KumikoFilterLayoutState.From(column.ActiveFilter);
            if (KumikoFilterLayoutState.ValueEquals(wanted, current)) continue;
            _source.SetColumnFilter(column, wanted?.ToFilterDescription(column)); // skipped when !AllowFiltering
        }
    }

    private void ApplyGroups(KumikoViewState state)
    {
        var desired = state.Groups.Where(g => g is not null && !string.IsNullOrEmpty(g.PropertyName)).ToList();
        var current = _source.GroupDescriptions;
        bool same = current.Count == desired.Count;
        for (int i = 0; same && i < desired.Count; i++)
        {
            same = ReferenceEquals(current[i], desired[i]);
            // A shared description reversed by another grid: same object, new direction, so this view is stale.
            if (same && _last != null && i < _last.Groups.Count && ReferenceEquals(_last.Groups[i].Group, desired[i]))
                same = _last.Groups[i].Direction == desired[i].GroupSortDirection;
        }
        if (!same) _source.SetGroupDescriptions(desired);
    }

    /// <summary>Write what the source shows into the state, as one change, keeping entries for unknown columns.</summary>
    private void WriteBack(Snapshot now)
    {
        var state = _state!;
        var byKey = ColumnsByKey(_source);
        _writing = true;
        try
        {
            using (state.DeferChanges())
            {
                state.MarkChanged(); // a group reversed in place changes no collection, but other grids must follow

                var sorts = new List<KumikoSortState>();
                foreach (var (column, direction) in now.Sorts)
                {
                    string key = column.LayoutKey;
                    if (!string.IsNullOrEmpty(key)) sorts.Add(new KumikoSortState(key, direction));
                }
                foreach (var sort in state.Sorts)
                {
                    if (sort is not null && !string.IsNullOrEmpty(sort.ColumnKey) && !byKey.ContainsKey(sort.ColumnKey))
                        sorts.Add(sort); // a column the grid does not have (yet)
                }
                KumikoViewState.Replace(state.Sorts, sorts);

                var filters = new List<KumikoColumnFilterState>();
                var written = new HashSet<string>(StringComparer.Ordinal);
                foreach (var (column, filter) in now.Filters)
                {
                    string key = column.LayoutKey;
                    if (string.IsNullOrEmpty(key) || !written.Add(key)) continue;
                    var existing = state.Filters.FirstOrDefault(f => f is not null && f.ColumnKey == key);
                    filters.Add(existing != null && KumikoFilterLayoutState.ValueEquals(existing.Filter, filter)
                        ? existing
                        : new KumikoColumnFilterState(key, filter));
                }
                foreach (var filter in state.Filters)
                {
                    if (filter is null || string.IsNullOrEmpty(filter.ColumnKey) || written.Contains(filter.ColumnKey)) continue;
                    // Kept: a column the grid does not have, or one that does not allow filtering (the user could
                    // not have removed its filter).
                    if (!byKey.TryGetValue(filter.ColumnKey, out var column) || !column.AllowFiltering)
                    {
                        written.Add(filter.ColumnKey);
                        filters.Add(filter);
                    }
                }
                KumikoViewState.Replace(state.Filters, filters);

                KumikoViewState.Replace(state.Groups, now.Groups.Select(g => g.Group).ToList());
                state.Predicate = now.Predicate;
            }
        }
        finally
        {
            _writing = false;
        }
        _last = now;
        _appliedVersion = state.Version;
    }

    private static Dictionary<string, KumikoColumn> ColumnsByKey(KumikoSource source)
    {
        var byKey = new Dictionary<string, KumikoColumn>(StringComparer.Ordinal);
        foreach (var column in source.Columns)
        {
            string key = column.LayoutKey;
            if (!string.IsNullOrEmpty(key)) byKey.TryAdd(key, column); // with duplicate names the first one wins
        }
        return byKey;
    }

    /// <summary>What the source shows: its sort chain, active column filters, grouping and predicate.</summary>
    internal sealed class Snapshot
    {
        public List<(KumikoColumn Column, KumikoSortDirection Direction)> Sorts { get; } = new();
        public List<(KumikoColumn Column, KumikoFilterLayoutState Filter)> Filters { get; } = new();
        public List<(GroupDescription Group, KumikoSortDirection Direction)> Groups { get; } = new();
        public Func<object, bool>? Predicate { get; private set; }

        public static Snapshot Capture(KumikoSource source)
        {
            var snapshot = new Snapshot { Predicate = source.FilterPredicate };
            foreach (var column in source.ActiveSortColumns)
                snapshot.Sorts.Add((column, column.SortDirection));
            foreach (var column in source.Columns)
            {
                if (KumikoFilterLayoutState.From(column.ActiveFilter) is { } filter)
                    snapshot.Filters.Add((column, filter));
            }
            foreach (var group in source.GroupDescriptions)
                snapshot.Groups.Add((group, group.GroupSortDirection));
            return snapshot;
        }

        public bool SameAs(Snapshot other)
        {
            if (!Equals(Predicate, other.Predicate)) return false;
            if (Sorts.Count != other.Sorts.Count || Filters.Count != other.Filters.Count ||
                Groups.Count != other.Groups.Count) return false;
            for (int i = 0; i < Sorts.Count; i++)
            {
                if (!ReferenceEquals(Sorts[i].Column, other.Sorts[i].Column) ||
                    Sorts[i].Direction != other.Sorts[i].Direction) return false;
            }
            for (int i = 0; i < Filters.Count; i++)
            {
                if (!ReferenceEquals(Filters[i].Column, other.Filters[i].Column) ||
                    !KumikoFilterLayoutState.ValueEquals(Filters[i].Filter, other.Filters[i].Filter)) return false;
            }
            for (int i = 0; i < Groups.Count; i++)
            {
                if (!ReferenceEquals(Groups[i].Group, other.Groups[i].Group) ||
                    Groups[i].Direction != other.Groups[i].Direction) return false;
            }
            return true;
        }
    }
}
