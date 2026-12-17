using KumikoUI.Core.Models;

namespace KumikoUI.Core.Data;

/// <summary>
/// The paging state of a <see cref="KumikoSource"/> (<see cref="KumikoSource.Paging"/>, #345): the page size, the page
/// shown and the number of pages. Set <see cref="PageSize"/> to turn paging on.
/// <para>
/// Without a <see cref="KumikoSource.RemoteSource"/> the grid pages the items in memory (<see cref="KumikoPagingMode.Client"/>):
/// it filters and sorts all of them, shows one page of the result and groups that page. With one, every page is a request
/// for <see cref="PageSize"/> rows (<see cref="KumikoPagingMode.Server"/>): <see cref="KumikoRemoteRequest.Skip"/> and
/// <see cref="KumikoRemoteRequest.Take"/> name the page, a newer request cancels the one in flight, and the rows of the
/// old page stay until the new ones arrive.
/// </para>
/// <para>
/// A change of the sort or the filter goes back to the first page (<see cref="ResetPageOnQueryChange"/>). Paging and
/// incremental loading (<see cref="KumikoSource.IncrementalSource"/>) exclude each other.
/// </para>
/// </summary>
/// <remarks>Use it from the source's thread, like the source. Events are raised there too.</remarks>
public sealed class KumikoPager
{
    internal const string ExclusiveMessage =
        "Paging and incremental loading are exclusive; clear IncrementalSource first.";

    internal const string ExclusiveIncrementalMessage =
        "Paging and incremental loading are exclusive; set Paging.PageSize to 0 first.";

    private static readonly int[] s_defaultOptions = { 10, 25, 50, 100 };

    /// <summary>What <see cref="PageSizeOptions"/> starts with.</summary>
    internal static IReadOnlyList<int> DefaultPageSizeOptions => s_defaultOptions;

    private readonly KumikoSource _owner;
    private int _pageSize;
    private int _pageIndex;
    private bool _indexPending;       // the index was set before there were rows: kept until some arrive
    private IReadOnlyList<int> _options = s_defaultOptions;
    private KumikoPagerPosition _position = KumikoPagerPosition.Bottom;
    private bool _changing;           // inside PageChanging

    // Server paging: the page on screen, which is the requested one unless a load is running or failed.
    private int _loadedIndex;
    private int _loadedSize;
    private int _loadedCount = -1;    // -1: nothing loaded yet

    private Snapshot _reported;       // what StateChanged last told
    private KumikoPageChangeReason _changeReason; // why _pageIndex changed last
    private int _shownIndex;          // the page PageChanged last told

    private readonly record struct Snapshot(KumikoPagingMode Mode, int PageSize, int PageIndex, int PageCount, int Total,
        int First, int Last, KumikoPagerState State, string? ErrorText);

    internal KumikoPager(KumikoSource owner)
    {
        _owner = owner;
        _reported = Capture();
    }

    // ── Events ──────────────────────────────────────────────────────

    /// <summary>
    /// Raised before the page changes; set <see cref="KumikoPageChangingEventArgs.Cancel"/> to stay. An open cell edit
    /// is committed here, and cancels the change when its value is refused. Not raised when the rows left no such page
    /// (the grid then shows the last one), nor when the items are replaced.
    /// </summary>
    public event EventHandler<KumikoPageChangingEventArgs>? PageChanging;

    /// <summary>
    /// Raised after another page is shown: with server paging, when its rows arrived. A page that was superseded by a
    /// newer request raises nothing.
    /// </summary>
    public event EventHandler<KumikoPageChangedEventArgs>? PageChanged;

    /// <summary>Raised when a page could not be loaded (server paging). <see cref="Reload"/> asks for it again.</summary>
    public event EventHandler<KumikoPageLoadFailedEventArgs>? PageLoadFailed;

    /// <summary>Raised when any property of the pager changed value.</summary>
    public event EventHandler? StateChanged;

    // ── Settings ────────────────────────────────────────────────────

    /// <summary>Whether paging is on, and where the pages come from.</summary>
    public KumikoPagingMode Mode =>
        _pageSize <= 0 ? KumikoPagingMode.None : _owner.IsRemoteActive ? KumikoPagingMode.Server : KumikoPagingMode.Client;

    /// <summary>
    /// The number of rows per page; 0 (the default) turns paging off. Changing it keeps the first row of the current
    /// page visible.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Set below 0.</exception>
    /// <exception cref="InvalidOperationException">
    /// Paging is turned on while <see cref="KumikoSource.IncrementalSource"/> or <see cref="KumikoSource.VirtualSource"/> is set.
    /// </exception>
    public int PageSize
    {
        get => _pageSize;
        set
        {
            if (value > 0 && _pageSize == 0 && _owner.IncrementalLoaderOrNull?.ExplicitSource != null)
                throw new InvalidOperationException(ExclusiveMessage);
            SetPageSize(value);
        }
    }

    /// <summary>
    /// The page sizes the drawn pager offers. Default 10, 25, 50 and 100. The pager hides the picker when there are
    /// fewer than two. The current size need not be one of them.
    /// </summary>
    /// <exception cref="ArgumentNullException">Set to null.</exception>
    /// <exception cref="ArgumentException">A size is below 1.</exception>
    public IReadOnlyList<int> PageSizeOptions
    {
        get => _options;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (value.Any(size => size < 1)) throw new ArgumentException("A page size must be at least 1.", nameof(value));
            _options = value.ToArray();
            StateChanged?.Invoke(this, EventArgs.Empty);
            _owner.RaiseLoaderRedraw();
        }
    }

    /// <summary>Where the grid draws the pager while paging is on. Default <see cref="KumikoPagerPosition.Bottom"/>.</summary>
    public KumikoPagerPosition Position
    {
        get => _position;
        set
        {
            if (_position == value) return;
            _position = value;
            StateChanged?.Invoke(this, EventArgs.Empty);
            _owner.RaiseLoaderRedraw();
        }
    }

    /// <summary>
    /// Whether a change of the sort or the filter goes back to the first page. Default true. Grouping never moves the
    /// page: it applies to the rows of the page.
    /// </summary>
    public bool ResetPageOnQueryChange { get; set; } = true;

    // ── State ───────────────────────────────────────────────────────

    /// <summary>
    /// The zero-based page. Setting it goes to that page like <see cref="GoToPage"/>: a value outside the pages is
    /// clamped, and the change can be canceled. Set before there are rows, it is applied when the first ones arrive.
    /// With server paging it is the page asked for, from the moment it is asked for.
    /// </summary>
    public int PageIndex
    {
        get => _pageIndex;
        set => GoTo(value, KumikoPageChangeReason.Programmatic);
    }

    /// <summary>
    /// The number of pages; 0 without rows, -1 while it is not known (server paging before the first load, or a source
    /// that returns no <see cref="KumikoRemoteResult.TotalCount"/>). 1 while paging is off and there are rows.
    /// </summary>
    public int PageCount
    {
        get
        {
            int total = TotalItemCount;
            if (total <= 0) return total;
            return _pageSize <= 0 ? 1 : (int)(((long)total + _pageSize - 1) / _pageSize);
        }
    }

    /// <summary>
    /// The number of rows on all pages: the items that pass the filters, or the server's total. -1 while the server's
    /// total is not known.
    /// </summary>
    public int TotalItemCount => Mode == KumikoPagingMode.Server ? _owner.Remote.TotalCount ?? -1 : _owner.PagedItemCount;

    /// <summary>The one-based number of the first row on the page shown, over all pages; 0 when the page is empty.</summary>
    public int FirstRowNumber => RowsOnPage <= 0 ? 0 : Mode switch
    {
        KumikoPagingMode.Server => _loadedIndex * _loadedSize + 1,
        KumikoPagingMode.Client => _owner.ViewPageStart + 1,
        _ => 1,
    };

    /// <summary>The one-based number of the last row on the page shown, over all pages; 0 when the page is empty.</summary>
    public int LastRowNumber => RowsOnPage <= 0 ? 0 : FirstRowNumber + RowsOnPage - 1;

    /// <summary>Whether the page is loading, loaded or failed to load. Always idle with client paging.</summary>
    public KumikoPagerState State => Mode != KumikoPagingMode.Server ? KumikoPagerState.Idle : _owner.Remote.State switch
    {
        KumikoRemoteState.Loading => KumikoPagerState.Loading,
        KumikoRemoteState.Failed => KumikoPagerState.Failed,
        _ => KumikoPagerState.Idle,
    };

    /// <summary>Whether a page is loading (<see cref="State"/>).</summary>
    public bool IsLoading => State == KumikoPagerState.Loading;

    /// <summary>What the last load threw, until a load succeeds.</summary>
    public Exception? LastError => Mode == KumikoPagingMode.Server ? _owner.Remote.LastError : null;

    /// <summary>The message a <see cref="PageLoadFailed"/> handler gave for the last failure, or null.</summary>
    public string? ErrorText => Mode == KumikoPagingMode.Server ? _owner.Remote.ErrorText : null;

    /// <summary>Whether <see cref="GoToFirst"/> would change the page.</summary>
    public bool CanGoFirst => CanGoPrevious;

    /// <summary>Whether there is a page before the current one.</summary>
    public bool CanGoPrevious => Mode != KumikoPagingMode.None && _pageIndex > 0;

    /// <summary>
    /// Whether there is a page after the current one. Without a total it is assumed while the last page loaded came
    /// back full.
    /// </summary>
    public bool CanGoNext
    {
        get
        {
            if (Mode == KumikoPagingMode.None) return false;
            int count = PageCount;
            if (count >= 0) return _pageIndex < count - 1;
            return _loadedCount >= 0 && (_pageIndex < _loadedIndex || _pageIndex == _loadedIndex && _loadedCount >= _loadedSize);
        }
    }

    /// <summary>Whether <see cref="GoToLast"/> would change the page; false while the number of pages is not known.</summary>
    public bool CanGoLast => PageCount >= 0 && CanGoNext;

    // ── Navigation ──────────────────────────────────────────────────

    /// <summary>Goes to a page, clamped to the pages there are.</summary>
    /// <param name="pageIndex">The zero-based page.</param>
    /// <returns>
    /// True when the page changed (with server paging: is being loaded). False when it is the current page, paging is
    /// off, there are no rows yet or the change was canceled.
    /// </returns>
    public bool GoToPage(int pageIndex) => GoTo(pageIndex, KumikoPageChangeReason.Programmatic);

    /// <summary>Goes to the first page.</summary>
    /// <returns>Whether the page changed, see <see cref="GoToPage"/>.</returns>
    public bool GoToFirst() => GoTo(0, KumikoPageChangeReason.Programmatic);

    /// <summary>Goes to the previous page.</summary>
    /// <returns>Whether the page changed, see <see cref="GoToPage"/>.</returns>
    public bool GoToPrevious() => Step(-1, KumikoPageChangeReason.Programmatic);

    /// <summary>Goes to the next page.</summary>
    /// <returns>Whether the page changed, see <see cref="GoToPage"/>.</returns>
    public bool GoToNext() => Step(1, KumikoPageChangeReason.Programmatic);

    /// <summary>Goes to the last page. Does nothing while the number of pages is not known.</summary>
    /// <returns>Whether the page changed, see <see cref="GoToPage"/>.</returns>
    public bool GoToLast() => Last(KumikoPageChangeReason.Programmatic);

    /// <summary>
    /// The page <paramref name="item"/> is on with the current sort and filter, or -1 when a filter hides it, it is not
    /// in the source or the pages come from a server. Scans the rows.
    /// </summary>
    /// <param name="item">The item to find, matched like the selection does.</param>
    /// <returns>The zero-based page, or -1.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    public int PageOf(object item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (Mode != KumikoPagingMode.Client) return -1;
        int position = _owner.PositionOfItem(item);
        return position < 0 ? -1 : position / _pageSize;
    }

    /// <summary>
    /// Loads the page again: with server paging the request is sent again (also the retry after a failure), with client
    /// paging the view is rebuilt.
    /// </summary>
    public void Reload()
    {
        if (Mode == KumikoPagingMode.Server) _ = _owner.Remote.ReloadAsync();
        else _owner.Refresh();
    }

    internal bool Step(int delta, KumikoPageChangeReason reason) =>
        (delta > 0 ? CanGoNext : CanGoPrevious) && GoTo(_pageIndex + delta, reason);

    internal bool Last(KumikoPageChangeReason reason) => CanGoLast && GoTo(PageCount - 1, reason);

    /// <summary>The one way the page changes: clamps, asks <see cref="PageChanging"/>, then slices or requests.</summary>
    internal bool GoTo(int pageIndex, KumikoPageChangeReason reason)
    {
        _owner.VerifyOwnerThread();
        var mode = Mode;
        int count = PageCount;
        if (mode == KumikoPagingMode.None || mode == KumikoPagingMode.Client && count == 0 && reason == KumikoPageChangeReason.Programmatic)
        {
            // No rows to page yet: keep the value (a bound view model sets it before the items arrive).
            int wanted = Math.Max(0, pageIndex);
            if (wanted == _pageIndex) return false;
            SetPageIndex(wanted, reason);
            _indexPending = wanted > 0;
            Notify(allowPageChanged: false);
            return false;
        }
        int target = Math.Max(0, count >= 0 ? Math.Min(pageIndex, count - 1) : pageIndex);
        if (target == _pageIndex || !Confirm(target, reason)) return false;
        SetPageIndex(target, reason);
        _indexPending = false;
        if (mode == KumikoPagingMode.Server)
        {
            _owner.Remote.OnPageChanged();
            Notify(allowPageChanged: false);
        }
        else
        {
            _owner.Repage();
        }
        return true;
    }

    private void SetPageIndex(int pageIndex, KumikoPageChangeReason reason)
    {
        if (pageIndex == _pageIndex) return;
        _pageIndex = pageIndex;
        _changeReason = reason;
    }

    /// <summary>Raise <see cref="PageChanging"/>; false when canceled, or when a handler already moved the page.</summary>
    private bool Confirm(int target, KumikoPageChangeReason reason)
    {
        if (_changing) return false;
        if (PageChanging is not { } handler) return true;
        int from = _pageIndex, size = _pageSize;
        var args = new KumikoPageChangingEventArgs(from, target, reason);
        _changing = true;
        try { handler(this, args); }
        finally { _changing = false; }
        // Committing an edit may have filtered rows away or changed the page: the target is then no longer right.
        return !args.Cancel && _pageIndex == from && _pageSize == size;
    }

    /// <summary>Set the page size without the exclusivity check (a host's property may arrive in any order).</summary>
    internal void SetPageSize(int value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value, nameof(PageSize));
        _owner.VerifyOwnerThread();
        if (value == _pageSize) return;
        if (value > 0 && _owner.IsVirtualActive) throw new InvalidOperationException(KumikoSource.ExclusiveVirtualMessage); // #360
        if (value > 0 && _owner.IsTree) throw new InvalidOperationException(KumikoSource.TreePagingMessage); // #461
        int oldSize = _pageSize;
        int target = _pageIndex;
        if (!_indexPending)
            target = oldSize > 0 && value > 0 ? (int)Math.Min(int.MaxValue, (long)_pageIndex * oldSize / value) : 0;
        if (value > 0 && target != _pageIndex && !Confirm(target, KumikoPageChangeReason.PageSizeChanged)) return;

        _pageSize = value;
        SetPageIndex(target, KumikoPageChangeReason.PageSizeChanged);
        if (value > 0) WarnIfIncremental();
        if (_owner.IsRemoteActive)
        {
            _owner.Remote.OnPageChanged();
            Notify(allowPageChanged: false);
        }
        else if (oldSize > 0 && value > 0)
        {
            _owner.Repage();
        }
        else
        {
            _owner.RequestPagingRebuild();
            Notify(allowPageChanged: false);
        }
    }

    private bool _warned;

    /// <summary>
    /// Paging wins over a load-more source it could not refuse (items that load themselves, host properties set in any
    /// order): the loader is inactive while paging is on, and one trace warning says so.
    /// </summary>
    internal void WarnIfIncremental()
    {
        if (_owner.IncrementalLoaderOrNull is not { Source: not null } loader) return;
        loader.OnItemsReset(); // cancels a batch in flight
        if (_warned) return;
        _warned = true;
        System.Diagnostics.Trace.TraceWarning(
            "KumikoUI: paging is on, so the items' incremental loading (load more) is inactive. Use one or the other.");
    }

    // ── The drawn bar ───────────────────────────────────────────────

    private Components.DrawnPager? _component;

    /// <summary>The bar the grid draws and routes input to: one per pager, shared by the renderer and the controller.</summary>
    internal Components.DrawnPager Component => _component ??= new Components.DrawnPager(this);

    internal KumikoStrings Strings => _owner.Strings;

    internal System.Globalization.CultureInfo Culture => _owner.CultureOrCurrent;

    // ── Hooks for KumikoSource and KumikoRemoteView ─────────────────

    internal bool IsActive => _pageSize > 0;

    /// <summary>The page the published view should show (client paging).</summary>
    internal int RequestedIndex => _pageIndex;

    /// <summary>
    /// The sort or the filter is about to be applied: go back to the first page, so the rebuild or the request that
    /// follows already asks for it. <paramref name="serverQuery"/> is false for a change the server does not see.
    /// </summary>
    internal void OnQueryChanging(bool serverQuery)
    {
        if (!ResetPageOnQueryChange || _pageSize <= 0 || _pageIndex == 0 || _indexPending) return;
        if (!serverQuery && _owner.IsRemoteActive) return;
        if (Confirm(0, KumikoPageChangeReason.QueryChanged)) SetPageIndex(0, KumikoPageChangeReason.QueryChanged);
    }

    /// <summary>The items were replaced or reset: start at the first page, unless one was asked for before any rows came.</summary>
    internal void OnItemsReset()
    {
        _loadedCount = -1;
        _loadedIndex = 0;
        if (!_indexPending) SetPageIndex(0, KumikoPageChangeReason.RowsChanged);
    }

    /// <summary>The published view shows <paramref name="viewPageIndex"/> (clamped) of <paramref name="total"/> rows.</summary>
    internal void OnViewPublished(int viewPageIndex, int total)
    {
        if (Mode != KumikoPagingMode.Client || total == 0 && _indexPending) return;
        SetPageIndex(viewPageIndex, KumikoPageChangeReason.RowsChanged);
        _indexPending = false;
    }

    /// <summary>
    /// A page arrived (server paging). False when the rows ended before it: the last page is requested instead and this
    /// result is not shown.
    /// </summary>
    internal bool OnPageLoaded(int skip, int take, int count, int? total)
    {
        int index = take > 0 ? skip / take : 0;
        if (_pageSize > 0 && count == 0 && index > 0 && total is { } rows)
        {
            int last = Math.Max(0, (rows - 1) / _pageSize);
            if (last < index)
            {
                SetPageIndex(last, KumikoPageChangeReason.RowsChanged);
                return false;
            }
        }
        _loadedIndex = index;
        _loadedSize = take;
        _loadedCount = count;
        _indexPending = false;
        return true;
    }

    /// <summary>A page failed to load; returns the message to show.</summary>
    internal string? OnPageFailed(Exception error, string? errorText)
    {
        if (Mode != KumikoPagingMode.Server || PageLoadFailed is not { } handler) return errorText;
        var args = new KumikoPageLoadFailedEventArgs(_pageIndex, error, errorText);
        handler(this, args);
        return args.ErrorText;
    }

    internal void OnDisposed()
    {
        PageChanging = null;
        PageChanged = null;
        PageLoadFailed = null;
        StateChanged = null;
    }

    /// <summary>
    /// The view or the remote state settled: tell the listeners what changed since the last time. Called after the
    /// source raised its own view notification, so a handler sees the new rows.
    /// </summary>
    internal void Notify(bool allowPageChanged = true)
    {
        var now = Capture();
        bool changed = now != _reported;
        _reported = now;
        // A page is shown once its rows are: not while it loads, failed to load or is still being built.
        bool pageChanged = false;
        int oldIndex = _shownIndex;
        if (now.Mode == KumikoPagingMode.None) _shownIndex = 0;
        else if (allowPageChanged && now.PageIndex != _shownIndex && now.State == KumikoPagerState.Idle &&
                 !_owner.IsViewUpdatePending)
        {
            pageChanged = true;
            _shownIndex = now.PageIndex;
        }
        if (changed) StateChanged?.Invoke(this, EventArgs.Empty);
        if (pageChanged)
            PageChanged?.Invoke(this, new KumikoPageChangedEventArgs(now.PageIndex, now.PageCount, RowsOnPage, oldIndex, _changeReason));
    }

    private int RowsOnPage => Mode == KumikoPagingMode.Server ? Math.Max(0, _loadedCount) : _owner.PageItemCount;

    private Snapshot Capture() =>
        new(Mode, _pageSize, _pageIndex, PageCount, TotalItemCount, FirstRowNumber, LastRowNumber, State, ErrorText);
}
