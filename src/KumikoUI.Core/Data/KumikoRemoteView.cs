using KumikoUI.Core.Models;

namespace KumikoUI.Core.Data;

/// <summary>
/// The remote mode of a grid's <see cref="KumikoSource"/> (#359), reached through <see cref="KumikoSource.Remote"/>: while
/// an <see cref="IKumikoRemoteSource"/> is set the source shows the rows the server returns instead of its items, sends
/// a request whenever the sort, filter, grouping or row window changes, and loads the rows of a server group when it is
/// expanded.
/// </summary>
/// <remarks>
/// <para>
/// <b>Requests.</b> A query change (<see cref="KumikoSource.QueryChanged"/>) or a window change sends one request: changes
/// made in one <see cref="KumikoSource.BeginUpdate"/> batch, or in one turn of the UI thread, are coalesced into one.
/// One query is in flight at a time: a newer one cancels the older through its token and a result that still arrives
/// for it is ignored. A failure keeps the rows on screen, sets <see cref="State"/> to
/// <see cref="KumikoRemoteState.Failed"/> and raises <see cref="QueryFailed"/>; <see cref="ReloadAsync"/> retries.
/// </para>
/// <para>
/// <b>What runs where.</b> The query parts the source handles (<see cref="Capabilities"/>) are not applied again locally;
/// the others are applied to the loaded rows, so a source with no capability still gets sorted, filtered and grouped
/// rows, of the window only; a filter expression and a search that hides rows are never applied locally
/// (<see cref="KumikoRemoteCapabilities.FilterExpression"/>, <see cref="KumikoRemoteCapabilities.Search"/>). With <see cref="KumikoRemoteCapabilities.Summaries"/> the table, group and caption summaries
/// show the server's values; otherwise they aggregate the loaded rows. With <see cref="KumikoRemoteCapabilities.Group"/>
/// the group headers come from the server, and a group's rows (or child groups) are requested when it is first
/// expanded; a collapsed group loads nothing, so set <see cref="KumikoSource.DefaultGroupExpanded"/> to false for many
/// groups.
/// </para>
/// <para>
/// <b>Rows and selection.</b> The rows are the item instances the server returns. Selection and the current cell follow
/// items, so they survive a reload only when the source returns the same instances. An edit writes to the item and
/// requests nothing; call <see cref="ReloadAsync"/> to re-query. The grid does not remove rows
/// (<see cref="KumikoSource.RemoveItems"/>) or move them (<see cref="KumikoSource.ReorderRow"/>): they are the server's.
/// </para>
/// <para>
/// <b>Exclusive modes.</b> While a remote source is set the bound items are kept aside (and shown again when it is
/// cleared), and incremental loading (<see cref="KumikoSource.IncrementalLoading"/>) is inactive. Rows on demand with
/// placeholders for unloaded rows (data virtualization) build on this contract and are not part of it.
/// </para>
/// <para>Every member is used on the UI thread. Events are raised on it.</para>
/// </remarks>
public sealed class KumikoRemoteView
{
    /// <summary>The default <see cref="WindowSize"/>: 200 rows.</summary>
    public const int DefaultWindowSize = 200;

    private static readonly SendOrPostCallback s_runScheduled = static state => ((KumikoRemoteView)state!).RunScheduled();

    private readonly KumikoSource _owner;
    private IKumikoRemoteSource? _source;
    private int _windowStart;
    private int _windowSize = DefaultWindowSize;

    // The current query's requests: every new query (and a source change) bumps the generation and cancels the token
    // they share, so a late completion of an older request is ignored.
    private int _generation;
    private CancellationTokenSource? _cts;
    private int _inflight;
    private bool _scheduled;
    private KumikoRemoteRequestReason _scheduledReason;
    private bool _failed;
    private int _topInFlight = -1; // the generation of a top-level request without an answer
    private TaskCompletionSource? _idle;
    private KumikoRemoteState _reportedState;

    // The result on screen: the flat rows, or (server grouping) the group tree with the rows of the groups loaded so far.
    private IReadOnlyList<object> _items = Array.Empty<object>();
    private RemoteGroupTree? _groups;
    private bool _holdsAllRows; // the flat result on screen is the whole query, not a window of it
    private bool _loadingGroups;
    private bool _recheckGroups;
    private bool _disposed;

    internal KumikoRemoteView(KumikoSource owner) => _owner = owner;

    /// <summary>Raised on the UI thread when <see cref="State"/> or <see cref="Source"/> changes.</summary>
    public event EventHandler? StateChanged;

    /// <summary>
    /// Raised on the UI thread when a request failed: the rows on screen stay. A handler can set
    /// <see cref="KumikoRemoteQueryFailedEventArgs.ErrorText"/>. A request canceled by a newer one raises nothing.
    /// </summary>
    public event EventHandler<KumikoRemoteQueryFailedEventArgs>? QueryFailed;

    /// <summary>Raised on the UI thread after a result was applied to the view (the top level or one group).</summary>
    public event EventHandler? ResultApplied;

    /// <summary>The remote source; null (the default) when the grid shows its own items. Set it through <see cref="KumikoSource.RemoteSource"/>.</summary>
    public IKumikoRemoteSource? Source => _source;

    /// <summary>Whether a remote source is set.</summary>
    public bool IsActive => _source != null;

    /// <summary>What the source does on the server; <see cref="KumikoRemoteCapabilities.None"/> without a source.</summary>
    public KumikoRemoteCapabilities Capabilities => _source?.Capabilities ?? KumikoRemoteCapabilities.None;

    /// <summary>The loading state.</summary>
    public KumikoRemoteState State => !IsActive
        ? KumikoRemoteState.Idle
        : _scheduled || _inflight > 0 ? KumikoRemoteState.Loading : _failed ? KumikoRemoteState.Failed : KumikoRemoteState.Idle;

    /// <summary>Whether a request is scheduled or in flight.</summary>
    public bool IsLoading => State == KumikoRemoteState.Loading;

    /// <summary>The exception of the last failed request, or null; cleared when a request succeeds.</summary>
    public Exception? LastError { get; private set; }

    /// <summary>The user-facing message of the last failure (see <see cref="KumikoRemoteQueryFailedEventArgs.ErrorText"/>), or null.</summary>
    public string? ErrorText { get; private set; }

    /// <summary>
    /// The number of rows the current query matches on the server (<see cref="KumikoRemoteResult.TotalCount"/>), or null
    /// when the source did not say. Feeds paging and scroll extents built on this contract.
    /// </summary>
    public int? TotalCount { get; private set; }

    /// <summary>The server's table summaries of the current result, keyed by <see cref="KumikoRemoteResult.SummaryKey(string, SummaryType)"/>, or null.</summary>
    public IReadOnlyDictionary<string, object?>? Summaries { get; private set; }

    /// <summary>The last top-level request sent, or null.</summary>
    public KumikoRemoteRequest? LastRequest { get; private set; }

    /// <summary>
    /// The first row of the window the grid asks for (<see cref="KumikoRemoteRequest.Skip"/>). A query change resets it to
    /// 0. Change it with <see cref="SetWindow"/>.
    /// </summary>
    public int WindowStart => _windowStart;

    /// <summary>
    /// The number of rows the grid asks for (<see cref="KumikoRemoteRequest.Take"/>), for the top level and for each
    /// expanded server group. Default <see cref="DefaultWindowSize"/>. Setting it sends a new request when it changes.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Set below 1.</exception>
    public int WindowSize
    {
        get => _windowSize;
        set => SetWindow(_windowStart, value);
    }

    /// <summary>
    /// Moves the row window (a page, or the next range of rows) and sends a request when it changed.
    /// </summary>
    /// <param name="start">The first row (at least 0).</param>
    /// <param name="size">The number of rows (at least 1).</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="start"/> is negative or <paramref name="size"/> is below 1.</exception>
    public void SetWindow(int start, int size)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfLessThan(size, 1);
        if (start == _windowStart && size == _windowSize) return;
        _windowStart = start;
        _windowSize = size;
        if (IsActive && !_owner.IsPagingActive) Schedule(KumikoRemoteRequestReason.WindowChanged);
    }

    /// <summary>The pager's page or page size changed (server paging, #345): request that page.</summary>
    internal void OnPageChanged()
    {
        if (IsActive && !_disposed) Schedule(KumikoRemoteRequestReason.WindowChanged);
    }

    /// <summary>
    /// Sends the current query again (after a failure, or after the data changed on the server) and returns when its
    /// result is applied or it failed. Expanded server groups reload after it. Completes at once without a source.
    /// </summary>
    /// <param name="cancellationToken">
    /// Ends the wait and cancels the request; the rows on screen stay. A request that also brings a change of the query or
    /// the window is not canceled, because the grid needs its answer: then only the wait ends.
    /// </param>
    /// <returns>A task that completes when no request is in flight.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public Task ReloadAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
        if (!IsActive || _disposed) return Task.CompletedTask;
        bool needed = IsLoading; // a request this one replaces
        StartTop(KumikoRemoteRequestReason.Load);
        var idle = WhenIdleAsync();
        return needed || idle.IsCompleted || !cancellationToken.CanBeCanceled
            ? idle.WaitAsync(cancellationToken)
            : WaitForReloadAsync(idle, _generation, cancellationToken);
    }

    private async Task WaitForReloadAsync(Task idle, int generation, CancellationToken cancellationToken)
    {
        try { await idle.WaitAsync(cancellationToken); }
        catch (OperationCanceledException)
        {
            Complete(() =>
            {
                if (generation != _topInFlight || generation != _generation || _disposed) return;
                CancelRequests();
                NotifyIfSettled();
            });
            throw;
        }
    }

    /// <summary>
    /// A task that completes when no request is scheduled or in flight: at once when none is, otherwise when the last one
    /// was applied, failed or was abandoned (the source cleared or the grid disposed). It never faults.
    /// </summary>
    /// <param name="cancellationToken">Ends the wait; the requests go on.</param>
    /// <returns>The task; its continuations run asynchronously.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public Task WhenIdleAsync(CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested) return Task.FromCanceled(cancellationToken);
        if (!IsLoading) return Task.CompletedTask;
        return (_idle ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)).Task
            .WaitAsync(cancellationToken);
    }

    /// <summary>
    /// The distinct values of <paramref name="column"/> for a filter's value list: the server's, under the current
    /// query without the column's own filter, when the source implements <see cref="IKumikoDistinctValuesSource"/> and
    /// says <see cref="KumikoRemoteCapabilities.DistinctValues"/>; otherwise the values of the loaded rows
    /// (<see cref="KumikoSource.GetUniqueColumnValues"/>).
    /// </summary>
    /// <param name="column">The column.</param>
    /// <param name="cancellationToken">Cancels the server call.</param>
    /// <returns>The values, each with the text the grid shows for it.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="column"/> is null.</exception>
    public async Task<KumikoDistinctValuesResult> GetDistinctValuesAsync(KumikoColumn column, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(column);
        if (_source is IKumikoDistinctValuesSource values && Capabilities.HasFlag(KumikoRemoteCapabilities.DistinctValues))
        {
            return _owner.WithTexts(column, await values.GetDistinctValuesAsync(KumikoQuery.PropertyNameOf(column),
                _owner.GetServerQuery().WithoutFilterOf(column), cancellationToken));
        }
        return new KumikoDistinctValuesResult(_owner.GetUniqueColumnValues(column).Select(v => new KumikoDistinctValue(v, v)).ToArray())
        {
            IsTruncated = IsActive && !HasAllRows,
        };
    }

    /// <summary>
    /// Replaces how a scheduled request is run after the change that asked for it. Null (the default) posts it to the
    /// source's <see cref="SynchronizationContext"/>, so the changes of one turn send one request, or runs it at once
    /// when there is none. Tests use it to run requests deterministically.
    /// </summary>
    internal Action<SendOrPostCallback, object?>? Scheduler { get; set; }

    /// <summary>Whether the server sorts (so the view keeps the order of the rows).</summary>
    internal bool ServerSorts => IsActive && Capabilities.HasFlag(KumikoRemoteCapabilities.Sort);

    /// <summary>Whether the server filters (so the view shows every row it returns).</summary>
    internal bool ServerFilters => IsActive && Capabilities.HasFlag(KumikoRemoteCapabilities.Filter);

    /// <summary>Whether the result on screen holds every row the query matches, so a count over the loaded rows is the whole count.</summary>
    internal bool HasAllRows => _groups == null && _holdsAllRows;

    /// <summary>Whether the server groups (so the group headers come from it).</summary>
    internal bool ServerGroups => CanGroupOnServer && !_owner.IsPagingActive;

    /// <summary>Whether the source groups, also while paging keeps it from doing so (a page is grouped locally, #345).</summary>
    internal bool CanGroupOnServer => IsActive && Capabilities.HasFlag(KumikoRemoteCapabilities.Group);

    /// <summary>Whether the server computes the summaries.</summary>
    internal bool ServerSummaries => IsActive && Capabilities.HasFlag(KumikoRemoteCapabilities.Summaries);

    /// <summary>The server group tree on screen, or null when the rows are not grouped by the server.</summary>
    internal RemoteGroupTree? Groups => _groups;

    // ── Lifecycle (called by KumikoSource) ──────────────────────────

    /// <summary>Set or clear the source (<see cref="KumikoSource.RemoteSource"/>): cancel, reset and load.</summary>
    internal void SetSource(IKumikoRemoteSource? source)
    {
        if (_disposed || ReferenceEquals(source, _source)) return;
        CancelRequests();
        _scheduled = false;
        _failed = false;
        LastError = null;
        ErrorText = null;
        TotalCount = null;
        Summaries = null;
        LastRequest = null;
        _items = Array.Empty<object>();
        _holdsAllRows = false;
        _groups = null;
        _windowStart = 0;
        bool wasActive = _source != null;
        _source = source;
        _owner.PagingOrNull?.OnItemsReset(); // the first page of the new source (#345)

        if (source == null)
        {
            if (wasActive) _owner.ExitRemoteMode();
            CompleteIdle();
            ReportState(force: true);
            return;
        }

        if (!wasActive) _owner.EnterRemoteMode();
        else _owner.ApplyRemoteItems(new List<object>());
        Schedule(KumikoRemoteRequestReason.Load);
        ReportState(force: true);
    }

    /// <summary>The sort, filter or grouping changed (once per batch): back to the first window, and re-query.</summary>
    internal void OnQueryChanged()
    {
        if (!IsActive || _disposed) return;
        _windowStart = 0;
        Schedule(KumikoRemoteRequestReason.QueryChanged);
    }

    /// <summary>
    /// The view was rebuilt: request the rows of server groups that are expanded and not loaded yet. Guarded against a
    /// source that completes synchronously, whose result rebuilds the view again from inside this call.
    /// </summary>
    internal void OnViewRebuilt()
    {
        // A scheduled query replaces the groups anyway; their rows load after its result.
        if (_groups == null || _disposed || !IsActive || _scheduled || !ServerGroups) return;
        if (_loadingGroups)
        {
            _recheckGroups = true;
            return;
        }
        _loadingGroups = true;
        try
        {
            do
            {
                _recheckGroups = false;
                var pending = new List<RemoteGroupNode>();
                CollectUnloadedExpanded(_groups.Roots, pending);
                foreach (var node in pending)
                {
                    if (_groups == null || node.Tree != _groups) break; // a newer result replaced the tree
                    StartGroup(node);
                }
            }
            while (_recheckGroups && _groups != null);
        }
        finally
        {
            _loadingGroups = false;
        }
    }

    /// <summary>The source was disposed: cancel and go inert.</summary>
    internal void OnDisposed()
    {
        CancelRequests();
        _scheduled = false;
        _disposed = true;
        _source = null;
        _groups = null;
        _items = Array.Empty<object>();
        CompleteIdle();
        StateChanged = null;
        QueryFailed = null;
        ResultApplied = null;
    }

    /// <summary>The source was detached: cancel what is in flight (a later <see cref="KumikoSource.Attach"/> reloads).</summary>
    internal void OnDetached()
    {
        if (!IsActive) return;
        CancelRequests();
        _scheduled = false;
        NotifyIfSettled();
    }

    /// <summary>The source was attached again: reload what the detach may have canceled.</summary>
    internal void OnAttached()
    {
        if (IsActive) Schedule(KumikoRemoteRequestReason.Load);
    }

    // ── Requests ────────────────────────────────────────────────────

    /// <summary>Schedule one top-level request: posted once per turn of the UI thread, or sent at once without a context.</summary>
    private void Schedule(KumikoRemoteRequestReason reason)
    {
        if (_scheduled)
        {
            if (reason == KumikoRemoteRequestReason.QueryChanged) _scheduledReason = reason;
            return;
        }
        _scheduled = true;
        _scheduledReason = reason;
        ReportState();
        if (Scheduler is { } scheduler) scheduler(s_runScheduled, this);
        else if (_owner.OwnerContext is { } context && !_owner.IsDetachedOrDisposed) context.Post(s_runScheduled, this);
        else RunScheduled();
    }

    private void RunScheduled()
    {
        if (!_scheduled) return;
        _scheduled = false;
        if (_disposed || !IsActive || _owner.IsDetachedOrDisposed)
        {
            NotifyIfSettled();
            return;
        }
        StartTop(_scheduledReason);
    }

    /// <summary>Send the top-level request of the current query, canceling everything the previous one started.</summary>
    private void StartTop(KumikoRemoteRequestReason reason)
    {
        if (_source is not { } source) return;
        _scheduled = false;
        CancelRequests();
        var caps = source.Capabilities;
        var query = _owner.GetServerQuery();
        var pager = _owner.IsPagingActive ? _owner.Paging : null; // the pager decides the window (#345)
        bool grouped = ServerGroups && query.Groups.Count > 0;
        var request = new KumikoRemoteRequest(
            query,
            grouped ? 0 : pager != null ? PageStart(pager) : _windowStart,
            pager?.PageSize ?? _windowSize)
        {
            Summaries = caps.HasFlag(KumikoRemoteCapabilities.Summaries)
                ? _owner.RemoteSummaryDescriptions(table: true, groups: grouped)
                : Array.Empty<SummaryColumnDescription>(),
            IncludeTotalCount = caps.HasFlag(KumikoRemoteCapabilities.TotalCount),
            Reason = reason,
            ReturnsGroups = grouped,
        };
        LastRequest = request;
        _topInFlight = _generation;
        _ = RunAsync(source, request, _generation, node: null);
        ReportState();
    }

    /// <summary>The first row of the pager's page (a page number past the range of rows asks for the last possible row).</summary>
    private static int PageStart(KumikoPager pager) =>
        (int)Math.Min(int.MaxValue - pager.PageSize, (long)pager.PageIndex * pager.PageSize);

    /// <summary>Send the request for one expanded server group's rows or child groups.</summary>
    private void StartGroup(RemoteGroupNode node)
    {
        if (_source is not { } source || node.State is RemoteLoadState.Loading or RemoteLoadState.Loaded) return;
        var tree = node.Tree;
        var caps = source.Capabilities;
        bool returnsGroups = node.Level + 1 < tree.Descriptions.Length;
        var request = new KumikoRemoteRequest(
            tree.Query,
            0,
            _windowSize)
        {
            GroupPath = node.KeyChain(),
            Summaries = caps.HasFlag(KumikoRemoteCapabilities.Summaries) && returnsGroups
                ? _owner.RemoteSummaryDescriptions(table: false, groups: true)
                : Array.Empty<SummaryColumnDescription>(),
            IncludeTotalCount = caps.HasFlag(KumikoRemoteCapabilities.TotalCount),
            Reason = KumikoRemoteRequestReason.GroupExpanded,
            ReturnsGroups = returnsGroups,
        };
        node.State = RemoteLoadState.Loading;
        _ = RunAsync(source, request, _generation, node);
        ReportState();
    }

    private async Task RunAsync(IKumikoRemoteSource source, KumikoRemoteRequest request, int generation, RemoteGroupNode? node)
    {
        _cts ??= new CancellationTokenSource();
        var token = _cts.Token;
        _inflight++;
        KumikoRemoteResult result;
        try
        {
            // Resume on the UI thread (no ConfigureAwait(false)) when there is a context; see Complete for the rest.
            result = await source.QueryAsync(request, token)
                     ?? throw new InvalidOperationException("The remote source returned no result.");
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            Complete(() => Fail(request, ex, generation, node));
            return;
        }
        Complete(() => Apply(request, result, generation, node));
    }

    /// <summary>Run a completion on the source's thread: here when it is, otherwise posted to its context.</summary>
    private void Complete(Action action)
    {
        if (_owner.OnOwnerThread || _owner.OwnerContext is not { } context) action();
        else context.Post(static state => ((Action)state!)(), action);
    }

    private void Apply(KumikoRemoteRequest request, KumikoRemoteResult result, int generation, RemoteGroupNode? node)
    {
        if (generation != _generation || _disposed || !IsActive) return; // superseded: ignored
        _inflight--;
        if (node == null) _topInFlight = -1;
        _failed = false;
        LastError = null;
        ErrorText = null;

        if (node == null)
        {
            if (_owner.IsPagingActive &&
                !_owner.Paging.OnPageLoaded(request.Skip, request.Take, result.Items.Count, result.TotalCount))
            {
                // The query has fewer rows than when the page was asked for: load its last page instead (#345).
                TotalCount = result.TotalCount;
                Schedule(KumikoRemoteRequestReason.WindowChanged);
                return;
            }
            TotalCount = result.TotalCount;
            Summaries = ServerSummaries ? result.Summaries : null;
            if (request.ReturnsGroups && result.Groups != null)
            {
                var descriptions = request.Query.Groups.ToArray();
                var tree = new RemoteGroupTree(request.Query, descriptions);
                tree.Roots = tree.CreateNodes(result.Groups, level: 0, parent: null);
                _groups = tree;
                _items = Array.Empty<object>();
            }
            else
            {
                _groups = null;
                _items = result.Items;
                _holdsAllRows = request.Skip == 0 &&
                                (result.TotalCount is { } total ? total <= _items.Count : _items.Count < request.Take);
            }
        }
        else
        {
            if (_groups == null || node.Tree != _groups)
            {
                NotifyIfSettled(); // a group of groups a newer result replaced
                return;
            }
            node.State = RemoteLoadState.Loaded;
            node.TotalCount = result.TotalCount;
            if (request.ReturnsGroups && result.Groups != null)
                node.Children = node.Tree.CreateNodes(result.Groups, node.Level + 1, node);
            else
                node.Items = result.Items;
        }

        _owner.ApplyRemoteItems(CombinedItems());
        ResultApplied?.Invoke(this, EventArgs.Empty);
        NotifyIfSettled();
    }

    private void Fail(KumikoRemoteRequest request, Exception error, int generation, RemoteGroupNode? node)
    {
        if (generation != _generation || _disposed || !IsActive) return; // canceled by a newer request: ignored
        _inflight--;
        if (node != null) node.State = RemoteLoadState.Failed; // expanding it again retries
        else _topInFlight = -1;
        _failed = true;
        LastError = error;
        var args = new KumikoRemoteQueryFailedEventArgs(request, error);
        QueryFailed?.Invoke(this, args);
        if (generation != _generation) return;
        ErrorText = args.ErrorText;
        if (node == null && _owner.PagingOrNull is { } pager)
        {
            ErrorText = pager.OnPageFailed(error, ErrorText);
            if (generation != _generation) return;
        }
        NotifyIfSettled();
    }

    /// <summary>The loaded rows the source shows: the flat rows, or every loaded group's rows in tree order.</summary>
    private List<object> CombinedItems()
    {
        if (_groups == null)
        {
            var list = new List<object>(_items.Count);
            foreach (var item in _items)
                if (item != null) list.Add(item);
            return list;
        }
        var combined = new List<object>();
        Combine(_groups.Roots, combined);
        return combined;
    }

    private static void Combine(List<RemoteGroupNode> nodes, List<object> combined)
    {
        foreach (var node in nodes)
        {
            if (node.Children != null)
            {
                Combine(node.Children, combined);
                continue;
            }
            node.ItemStart = combined.Count;
            int count = 0;
            if (node.Items != null)
            {
                foreach (var item in node.Items)
                {
                    if (item == null) continue;
                    combined.Add(item);
                    count++;
                }
            }
            node.LoadedCount = count;
        }
    }

    private void CollectUnloadedExpanded(List<RemoteGroupNode> nodes, List<RemoteGroupNode> pending)
    {
        foreach (var node in nodes)
        {
            if (!_owner.IsGroupExpanded(node.KeyPath))
            {
                if (node.State == RemoteLoadState.Failed) node.State = RemoteLoadState.NotLoaded; // expanding retries
                continue;
            }
            if (node.State == RemoteLoadState.NotLoaded) pending.Add(node);
            else if (node.Children != null) CollectUnloadedExpanded(node.Children, pending);
        }
    }

    private void CancelRequests()
    {
        _generation++;
        var cts = _cts;
        _cts = null;
        // Not disposed: the source may still hold its token. A canceled source is never reused.
        cts?.Cancel();
        _inflight = 0;
        if (_groups != null) ResetLoading(_groups.Roots);
    }

    /// <summary>Groups whose request was canceled are not loading any more: expanding (or the next rebuild) asks again.</summary>
    private static void ResetLoading(List<RemoteGroupNode> nodes)
    {
        foreach (var node in nodes)
        {
            if (node.State == RemoteLoadState.Loading) node.State = RemoteLoadState.NotLoaded;
            if (node.Children != null) ResetLoading(node.Children);
        }
    }

    /// <summary>Complete the idle task when nothing is loading any more, and report a changed <see cref="State"/>.</summary>
    private void NotifyIfSettled()
    {
        if (!IsLoading) CompleteIdle();
        ReportState();
    }

    /// <summary>Raise <see cref="StateChanged"/> when <see cref="State"/> differs from the last report (or always, <paramref name="force"/>).</summary>
    private void ReportState(bool force = false)
    {
        var state = State;
        if (!force && state == _reportedState) return;
        _reportedState = state;
        StateChanged?.Invoke(this, EventArgs.Empty);
        _owner.PagingOrNull?.Notify();
    }

    private void CompleteIdle()
    {
        var idle = _idle;
        _idle = null;
        idle?.TrySetResult();
    }
}

/// <summary>The load state of a server group's rows or child groups.</summary>
internal enum RemoteLoadState
{
    NotLoaded,
    Loading,
    Loaded,
    Failed,
}

/// <summary>The server groups of one result: the query they were returned for and the top-level groups.</summary>
internal sealed class RemoteGroupTree(KumikoQuery query, GroupDescription[] descriptions)
{
    /// <summary>The query the groups were returned for (group rows are requested with it).</summary>
    public KumikoQuery Query { get; } = query;

    /// <summary>The group levels the groups were returned for; the view keeps drawing them until a newer result arrives.</summary>
    public GroupDescription[] Descriptions { get; } = descriptions;

    /// <summary>The top-level groups.</summary>
    public List<RemoteGroupNode> Roots { get; set; } = new();

    /// <summary>Nodes for the groups a result returned at <paramref name="level"/>.</summary>
    public List<RemoteGroupNode> CreateNodes(IReadOnlyList<KumikoRemoteGroup> groups, int level, RemoteGroupNode? parent)
    {
        var nodes = new List<RemoteGroupNode>(groups.Count);
        string property = Descriptions[level].PropertyName;
        foreach (var group in groups)
        {
            if (group == null) continue;
            nodes.Add(new RemoteGroupNode
            {
                Tree = this,
                Key = group.Key,
                ItemCount = Math.Max(0, group.ItemCount),
                Summaries = group.Summaries,
                Level = level,
                Parent = parent,
                KeyPath = new GroupKeyPath(parent?.KeyPath, property, group.Key),
            });
        }
        return nodes;
    }
}

/// <summary>One server group: its key, count and summaries, and its rows or child groups once loaded.</summary>
internal sealed class RemoteGroupNode
{
    public required RemoteGroupTree Tree { get; init; }
    public object? Key { get; init; }
    public int ItemCount { get; init; }
    public IReadOnlyDictionary<string, object?>? Summaries { get; init; }
    public int Level { get; init; }
    public RemoteGroupNode? Parent { get; init; }
    public required GroupKeyPath KeyPath { get; init; }

    public RemoteLoadState State { get; set; }

    /// <summary>The child groups, when the group is not innermost and they are loaded.</summary>
    public List<RemoteGroupNode>? Children { get; set; }

    /// <summary>The rows, when the group is innermost and they are loaded.</summary>
    public IReadOnlyList<object>? Items { get; set; }

    /// <summary>The group's row count from its own request, or null.</summary>
    public int? TotalCount { get; set; }

    /// <summary>Where the group's (non-null) rows start in the source's combined items, and how many there are.</summary>
    public int ItemStart { get; set; }

    public int LoadedCount { get; set; }

    /// <summary>The keys from the outermost group to this one.</summary>
    public IReadOnlyList<object?> KeyChain()
    {
        var keys = new object?[Level + 1];
        for (var node = this; node != null; node = node.Parent)
            keys[node.Level] = node.Key;
        return keys;
    }
}
