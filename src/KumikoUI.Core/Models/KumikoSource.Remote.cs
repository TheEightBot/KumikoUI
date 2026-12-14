using System.Collections;
using KumikoUI.Core.Data;

namespace KumikoUI.Core.Models;

/// <summary>The query snapshot and the remote view contract (#359): <see cref="GetQuery"/>, <see cref="QueryChanged"/>, <see cref="RemoteSource"/>.</summary>
public partial class KumikoSource
{
    /// <summary>The message of the exception for a filter predicate under a remote source that filters.</summary>
    internal const string PredicateRemoteMessage =
        "A filter predicate cannot be sent to a remote source that filters on the server: use column filters " +
        "(SetColumnFilter), or a remote source without the Filter capability.";

    /// <summary>The message of the exception for a group key selector under a remote source that groups.</summary>
    internal const string KeySelectorRemoteMessage =
        "A group description with a KeySelector cannot be sent to a remote source that groups on the server: group by " +
        "a property the server can group by, or use a remote source without the Group capability.";

    /// <summary>The message of the exception for a filter expression under a remote or virtual source that does not take one.</summary>
    internal const string ExpressionRemoteMessage =
        "A filter expression cannot be sent to this remote or virtual source, and applying it to the loaded rows only would " +
        "hide the wrong rows: use column filters (SetColumnFilter), or a remote source with the FilterExpression capability.";

    /// <summary>The server summaries shown before a remote source's first result: none, so the values are empty.</summary>
    private static readonly IReadOnlyDictionary<string, object?> EmptySummaries = new Dictionary<string, object?>();

    private KumikoRemoteView? _remote;
    private IEnumerable? _itemsArgument;   // what SetItems was last given (the collection to observe again)
    private IEnumerable? _localItems;      // the bound items kept aside while a remote source is set
    private KumikoQueryChanges _pendingQueryChanges;

    /// <summary>
    /// Raised once after a sort, filter, filter expression, row-hiding search or grouping change: after
    /// <see cref="SortColumnsChanged"/> or <see cref="FilterChanged"/>, never while a <c>*Changing</c> handler can still cancel, and once for all the changes
    /// made in one <see cref="BeginUpdate"/> batch (at <see cref="EndUpdate"/>). Its <see cref="KumikoQuery"/> is what
    /// a server would need to run the same query. A remote source (<see cref="RemoteSource"/>) re-queries on it; without
    /// one, an app that loads its own data can handle it to re-query.
    /// </summary>
    public event EventHandler<KumikoQueryChangedEventArgs>? QueryChanged;

    /// <summary>
    /// A snapshot of the current sort (the sorted columns in priority order), the active column filters, the filter
    /// expression, the search when it hides rows, and the group descriptions. Taken on each call.
    /// </summary>
    /// <returns>The query.</returns>
    public KumikoQuery GetQuery()
    {
        var sorts = new List<KumikoSortDescriptor>();
        foreach (var column in ActiveSortColumns)
            sorts.Add(new KumikoSortDescriptor(KumikoQuery.PropertyNameOf(column), column.SortDirection));
        Dictionary<string, string>? names = null;
        foreach (var column in _columns)
        {
            if (!string.IsNullOrEmpty(column.Key) && !string.IsNullOrEmpty(column.PropertyName) && column.Key != column.PropertyName)
                (names ??= new(StringComparer.Ordinal)).TryAdd(column.Key, column.PropertyName);
        }
        return new KumikoQuery(sorts, ActiveFilters, _groupDescriptions)
        {
            FilterExpression = _filterExpression,
            SearchText = _searchFiltersRows && _searchText.Length > 0 ? _searchText : null,
            PropertyNames = names,
        };
    }

    /// <summary>The query as the remote or virtual source gets it: without the parts it does not take.</summary>
    internal KumikoQuery GetServerQuery()
    {
        var query = GetQuery();
        var caps = ServerCapabilities ?? KumikoRemoteCapabilities.None;
        bool expression = caps.HasFlag(KumikoRemoteCapabilities.FilterExpression), search = caps.HasFlag(KumikoRemoteCapabilities.Search);
        if ((expression || query.FilterExpression == null) && (search || query.SearchText == null)) return query;
        return new KumikoQuery(query.Sorts, query.Filters, query.Groups)
        {
            FilterExpression = expression ? query.FilterExpression : null,
            SearchText = search ? query.SearchText : null,
            PropertyNames = query.PropertyNames,
        };
    }

    /// <summary>
    /// What the server behind the rows does, or null when the rows are the bound items: a remote source, the one of a
    /// <see cref="KumikoRemoteVirtualSource"/>, or none of it for another virtual source.
    /// </summary>
    internal KumikoRemoteCapabilities? ServerCapabilities =>
        IsRemoteActive ? _remote!.Capabilities : IsVirtualActive ? CapabilitiesOf(_virtual!.Source!) : null;

    private static KumikoRemoteCapabilities CapabilitiesOf(IKumikoVirtualSource source) =>
        source is KumikoRemoteVirtualSource remote ? remote.Source.Capabilities : KumikoRemoteCapabilities.None;

    /// <summary>Whether a filter expression can be set: the rows are local, or their server takes it.</summary>
    internal bool TakesFilterExpression => ServerCapabilities is not { } caps || caps.HasFlag(KumikoRemoteCapabilities.FilterExpression);

    /// <summary>
    /// The server that runs the grid's query (#359), or null (the default) to show the bound items. While one is set the
    /// source shows the rows it returns instead of the items given to <see cref="SetItems"/> (kept aside and shown again
    /// when it is cleared), sends a request whenever the sort, filter, grouping or row window changes, and does locally
    /// only what the source's <see cref="IKumikoRemoteSource.Capabilities"/> lack. Incremental loading is inactive meanwhile.
    /// See <see cref="Remote"/> for the state, the window, the totals and the events.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The source filters on the server and a filter predicate (<see cref="SetFilter"/>) is set, a filter expression
    /// (<see cref="SetFilterExpression"/>) is set and the source does not take one, or it groups on the server
    /// and a group description has a <see cref="GroupDescription.KeySelector"/>: they cannot be sent. Or a
    /// <see cref="VirtualSource"/> is set.
    /// </exception>
    public IKumikoRemoteSource? RemoteSource
    {
        get => _remote?.Source;
        set
        {
            VerifyAccess();
            if (value == null && _remote == null) return;
            if (value != null)
            {
                if (_tree != null) throw new InvalidOperationException(TreeRemoteMessage);
                if (IsVirtualActive) throw new InvalidOperationException(ExclusiveVirtualMessage);
                var caps = value.Capabilities;
                if (caps.HasFlag(KumikoRemoteCapabilities.Filter) && _filterPredicate != null)
                    throw new InvalidOperationException(PredicateRemoteMessage);
                if (_filterExpression != null && !caps.HasFlag(KumikoRemoteCapabilities.FilterExpression))
                    throw new InvalidOperationException(ExpressionRemoteMessage);
                if (caps.HasFlag(KumikoRemoteCapabilities.Group) && _groupDescriptions.Any(g => g.KeySelector != null))
                    throw new InvalidOperationException(KeySelectorRemoteMessage);
            }
            Remote.SetSource(value);
        }
    }

    /// <summary>
    /// The remote mode (#359): its source, loading state, row window, server totals and summaries, and its events.
    /// Never null; inactive while <see cref="RemoteSource"/> is null.
    /// </summary>
    public KumikoRemoteView Remote => _remote ??= new KumikoRemoteView(this);

    /// <summary>Whether a remote source is set.</summary>
    internal bool IsRemoteActive => _remote?.IsActive == true;

    /// <summary>The source's synchronization context (where results are applied), or null.</summary>
    internal SynchronizationContext? OwnerContext => _ownerContext;

    /// <summary>Whether the calling code runs on the source's thread (or it has none yet).</summary>
    internal bool OnOwnerThread => CheckAccess();

    /// <summary>Whether the group at <paramref name="path"/> is expanded (its stored state, or the default).</summary>
    internal bool IsGroupExpanded(GroupKeyPath path) =>
        _groupExpandedState.TryGetValue(path, out bool expanded) ? expanded : _defaultGroupExpanded;

    /// <summary>A remote source was set: keep the bound items aside and show no rows until the first result.</summary>
    internal void EnterRemoteMode()
    {
        _localItems = _itemsArgument;
        ApplyRemoteItems(new List<object>());
    }

    /// <summary>The remote source was cleared: show the bound items again.</summary>
    internal void ExitRemoteMode()
    {
        var local = _localItems ?? Array.Empty<object>();
        _localItems = null;
        _itemsArgument = local;
        SetItemsCore(local);
    }

    /// <summary>A remote result arrived: show its rows (on the source's thread).</summary>
    internal void ApplyRemoteItems(List<object> items)
    {
        if (_disposed) return;
        SetItemsCore(items);
        _sourceItemsAreCopy = true; // the grid's own list: rows are not removed from or reordered in it
    }

    /// <summary>
    /// The summaries a remote request asks for: the table summaries and/or the group and caption summaries, each
    /// property and type once.
    /// </summary>
    internal IReadOnlyList<SummaryColumnDescription> RemoteSummaryDescriptions(bool table, bool groups)
    {
        var result = new List<SummaryColumnDescription>();
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(IEnumerable<SummaryColumnDescription> columns)
        {
            foreach (var column in columns)
                if (keys.Add(KumikoRemoteResult.SummaryKey(column))) result.Add(column);
        }
        if (table)
            foreach (var row in _tableSummaryRows) Add(row.Columns);
        if (groups)
        {
            foreach (var row in _groupSummaryRows) Add(row.Columns);
            if (_captionSummary != null) Add(_captionSummary.Columns);
        }
        return result;
    }

    /// <summary>A sort, filter or group change: raise <see cref="QueryChanged"/> now, or once at the end of the batch.</summary>
    private void NoteQueryChanged(KumikoQueryChanges changes)
    {
        if (_updateDepth > 0)
        {
            _pendingQueryChanges |= changes;
            return;
        }
        RaiseQueryChanged(changes);
    }

    private void RaiseQueryChanged(KumikoQueryChanges changes)
    {
        if (changes == KumikoQueryChanges.None || _disposed) return;
        QueryChanged?.Invoke(this, new KumikoQueryChangedEventArgs(GetQuery(), changes));
        if (ServerCapabilities is { } caps)
        {
            // A change the server does not take changes none of its rows
            if (!caps.HasFlag(KumikoRemoteCapabilities.FilterExpression)) changes &= ~KumikoQueryChanges.FilterExpression;
            if (!caps.HasFlag(KumikoRemoteCapabilities.Search)) changes &= ~KumikoQueryChanges.Search;
        }
        if (changes == KumikoQueryChanges.None) return;
        _remote?.OnQueryChanged();
        if ((changes & ~KumikoQueryChanges.Group) != 0) _virtual?.OnQueryChanged(); // #360
    }
}
