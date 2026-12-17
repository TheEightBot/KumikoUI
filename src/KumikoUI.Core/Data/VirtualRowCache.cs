using KumikoUI.Core.Models;

namespace KumikoUI.Core.Data;

/// <summary>
/// The rows of a <see cref="KumikoSource"/> with an <see cref="IKumikoVirtualSource"/> (#360): the row count, the pages of
/// rows loaded so far (least recently shown ones leave first) and the requests for the pages the last frame showed. The
/// renderer reports each frame to <see cref="ObserveFrame"/>, which allocates nothing while the pages on screen stay the
/// same; requests start after the frame, on the source's thread.
/// </summary>
internal sealed class VirtualRowCache
{
    /// <summary>One page of rows: loaded, being loaded, failed, or loaded and being loaded again.</summary>
    private sealed class Page(int index)
    {
        public readonly int Index = index;
        public object?[]? Items;
        public CancellationTokenSource? Request; // the request in flight; another one's result is ignored
        public bool Failed;
        public bool Stale;
        public long LastUsed;
    }

    private static readonly SendOrPostCallback s_runUpdate = static state => ((VirtualRowCache)state!).RunUpdate();
    private static readonly SendOrPostCallback s_runCount = static state => ((VirtualRowCache)state!).RunCount();
    private static readonly SendOrPostCallback s_onTimer = static state => ((VirtualRowCache)state!).OnTimer();

    private readonly KumikoSource _owner;
    private readonly Dictionary<int, Page> _pages = new();
    private readonly Dictionary<object, int> _rowOf = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<object, int> _held = new(ReferenceEqualityComparer.Instance); // edited items, counted
    private Page? _lastPage; // the page the last lookup hit
    private KumikoQuery _query = KumikoQuery.Empty;
    private object[]? _loadedItems;

    private bool _countPending;
    private bool _countScheduled;
    private bool _countFailed;
    private bool _countKnown; // Count belongs to the current query
    private KumikoRemoteRequestReason _countReason;
    private CancellationTokenSource? _countRequest;

    // The pages the last frame showed: the scrolled rows' and the last one of the frozen rows (-1: none)
    private int _firstPage = -1;
    private int _lastPageShown = -1;
    private int _frozenPage = -1;
    private int _bottomPage = -1; // the first page of the rows frozen at the bottom (#356)
    private int _direction = 1;
    private bool _dirty = true;
    private DateTimeOffset _lastChange;
    private bool _updateScheduled;
    private bool _timerArmed;
    private long _tick;
    private int _pageSize;
    private bool _disposed;

    public VirtualRowCache(KumikoSource owner, KumikoVirtualizationOptions options)
    {
        _owner = owner;
        Options = options;
        _pageSize = options.PageSize;
        options.Changed += OnOptionsChanged;
    }

    public KumikoVirtualizationOptions Options { get; }

    public IKumikoVirtualSource? Source { get; private set; }

    /// <summary>The rows the query has, as last read.</summary>
    public int Count { get; private set; }

    /// <summary>Changes when the query does: rows then no longer mean what they did.</summary>
    public int Generation { get; private set; }

    /// <summary>The server's table summaries; null when it gave none.</summary>
    public IReadOnlyDictionary<string, object?>? Summaries { get; private set; }

    /// <summary>The number of pages whose rows are loaded.</summary>
    public int LoadedPageCount
    {
        get
        {
            int count = 0;
            foreach (var page in _pages.Values)
                if (page.Items != null) count++;
            return count;
        }
    }

    /// <summary>Whether the count or a page is being loaded.</summary>
    public bool IsLoading
    {
        get
        {
            if (_countPending) return true;
            foreach (var page in _pages.Values)
                if (page.Request != null) return true;
            return false;
        }
    }

    /// <summary>Whether the row count of the current query is still to come.</summary>
    public bool IsCountPending => _countPending;

    /// <summary>Test hook: how callbacks reach the source's thread; null posts to its context (or runs them at once without one).</summary>
    internal Action<SendOrPostCallback, object?>? Scheduler { get; set; }

    /// <summary>Test hook: the clock of the scroll debounce.</summary>
    internal TimeProvider TimeProvider { get; set; } = TimeProvider.System;

    // ── Reads ───────────────────────────────────────────────────────

    /// <summary>The item of <paramref name="row"/>, or null while it is not loaded.</summary>
    public object? ItemAt(int row)
    {
        int index = row / _pageSize;
        var page = _lastPage;
        if (page == null || page.Index != index)
        {
            if (!_pages.TryGetValue(index, out page)) return null;
            _lastPage = page;
        }
        int offset = row - index * _pageSize;
        return page.Items is { } items && offset < items.Length ? items[offset] : null;
    }

    public object KeyOf(int row) => ItemAt(row) ?? new VirtualRowKey(row, Generation);

    /// <summary>The row of a loaded item or of a <see cref="VirtualRowKey"/>, or -1.</summary>
    public int IndexOf(object key)
    {
        if (key is VirtualRowKey position)
            return position.Generation == Generation && position.Row < Count ? position.Row : -1;
        return _rowOf.TryGetValue(key, out int row) && row < Count ? row : -1;
    }

    /// <summary>The first row at or after <paramref name="row"/> that can be loaded: skips pages that are not there.</summary>
    public int NextLoadedRow(int row)
    {
        int index = row / _pageSize;
        if (_pages.TryGetValue(index, out var page) && page.Items != null) return row;
        int next = int.MaxValue;
        foreach (var candidate in _pages.Values)
            if (candidate.Index > index && candidate.Index < next && candidate.Items != null) next = candidate.Index;
        return next == int.MaxValue ? int.MaxValue : next * _pageSize;
    }

    /// <summary>The loaded items in row order.</summary>
    public object[] LoadedItems()
    {
        if (_loadedItems != null) return _loadedItems;
        var items = new List<object>();
        foreach (var page in _pages.Values.Where(p => p.Items != null).OrderBy(p => p.Index))
            items.AddRange(page.Items!.OfType<object>());
        return _loadedItems = items.ToArray();
    }

    // ── Edits ───────────────────────────────────────────────────────

    /// <summary>
    /// An edit of <paramref name="item"/> began: its page is neither dropped nor loaded again until <see cref="Let"/> is
    /// called as often, so the edit does not go to an object that is no longer a row.
    /// </summary>
    public void Hold(object item) => _held[item] = _held.GetValueOrDefault(item) + 1;

    /// <summary>An edit of <paramref name="item"/> ended: a reload that waited for it is done now.</summary>
    public void Let(object item)
    {
        if (!_held.TryGetValue(item, out int count)) return;
        if (count > 1)
        {
            _held[item] = count - 1;
            return;
        }
        _held.Remove(item);
        if (Source == null || _disposed || !_rowOf.TryGetValue(item, out int row)) return;
        if (_pages.TryGetValue(row / _pageSize, out var page) && (page.Stale || !IsShown(page.Index))) ScheduleUpdate();
    }

    /// <summary>The row of a loaded item, or -1: also while its page still has items from before there were fewer rows.</summary>
    public int RowOf(object item) => _rowOf.TryGetValue(item, out int row) && row < Count ? row : -1;

    private bool IsHeld(Page page)
    {
        foreach (var item in _held.Keys)
            if (RowOf(item) is >= 0 and var row && row / _pageSize == page.Index) return true;
        return false;
    }

    /// <summary>Ends the edits of rows from <paramref name="firstRow"/> on, which are about to go, while the rows are there.</summary>
    private void EndEdits(int firstRow = 0)
    {
        foreach (var item in _held.Keys)
        {
            if (!_rowOf.TryGetValue(item, out int row) || row < firstRow) continue;
            _owner.OnVirtualRowsDropping(firstRow);
            return;
        }
    }

    // ── Lifecycle (called by KumikoSource) ──────────────────────────

    public void SetSource(IKumikoVirtualSource? source)
    {
        EndEdits();
        Reset();
        Count = 0;
        Source = source;
        _firstPage = _lastPageShown = _frozenPage = _bottomPage = -1;
    }

    /// <summary>The sort or the filter changed: forget the rows and read the count of the new query.</summary>
    public void OnQueryChanged()
    {
        if (Source == null || _disposed) return;
        EndEdits();
        Reset();
        RequestCount(KumikoRemoteRequestReason.QueryChanged);
        _owner.OnVirtualViewChanged(rowsKept: false);
    }

    /// <summary>Read the count and the rows on screen again; what is loaded stays until then.</summary>
    public void Reload()
    {
        if (Source == null || _disposed) return;
        Invalidate(0, int.MaxValue);
        RequestCount();
    }

    /// <summary>Load the pages that hold the rows again: at once where they are on screen, when shown next elsewhere.</summary>
    public void InvalidateRange(int start, int count)
    {
        if (Source == null || _disposed) return;
        Invalidate(start, count);
        if (_countFailed) RequestCount();
        else ScheduleUpdate();
        _owner.OnVirtualRowsChanged();
    }

    private void Invalidate(int start, int count)
    {
        if (count <= 0) return;
        int first = start / _pageSize;
        int last = (int)((Math.Min(int.MaxValue, (long)start + count) - 1) / _pageSize);
        foreach (var page in _pages.Values.Where(p => p.Index >= first && p.Index <= last).ToArray())
        {
            Cancel(page);
            page.Failed = false;
            page.Stale = true;
            if (!IsShown(page.Index) && !IsHeld(page)) Remove(page);
        }
        _dirty = true;
    }

    public void OnDetached()
    {
        if (Source == null) return;
        _countRequest?.Cancel();
        _countRequest = null;
        _countScheduled = false;
        foreach (var page in _pages.Values.ToArray())
        {
            Cancel(page);
            if (page.Items == null) Remove(page);
        }
        _dirty = true;
    }

    public void OnAttached()
    {
        if (Source == null) return;
        foreach (var item in LoadedItems()) _owner.TrackVirtualItem(item, true);
        if (_countPending) RequestCount(); // the detach canceled it
    }

    public void OnDisposed()
    {
        Reset();
        _disposed = true;
        Source = null;
        Count = 0;
        Options.Changed -= OnOptionsChanged;
    }

    private void Reset()
    {
        _countRequest?.Cancel();
        _countRequest = null;
        _countPending = _countScheduled = _countFailed = _countKnown = false;
        Summaries = null;
        Generation++;
        ClearPages();
    }

    private void ClearPages()
    {
        foreach (var page in _pages.Values.ToArray())
        {
            Cancel(page);
            Remove(page);
        }
        _dirty = true;
    }

    private void OnOptionsChanged()
    {
        if (_disposed) return;
        if (_pageSize != Options.PageSize)
        {
            EndEdits();
            ClearPages();
            _pageSize = Options.PageSize;
            _firstPage = _lastPageShown = _frozenPage = _bottomPage = -1;
        }
        _dirty = true;
        if (Source == null) return;
        Evict();
        _owner.OnVirtualRowsChanged();
    }

    // ── Per frame ───────────────────────────────────────────────────

    /// <summary>
    /// A frame showed the rows <paramref name="firstRow"/> to <paramref name="lastRow"/> below
    /// <paramref name="frozenRows"/> frozen ones and above <paramref name="bottomRows"/> frozen ones. Requests what is missing, after the scroll settled.
    /// </summary>
    public void ObserveFrame(int firstRow, int lastRow, int frozenRows, int bottomRows = 0)
    {
        if (Source == null || _disposed || Count <= 0 || _countPending || _owner.IsDetachedOrDisposed) return;
        bool any = lastRow >= firstRow && firstRow >= 0;
        int first = any ? firstRow / _pageSize : -1;
        int last = any ? Math.Min(lastRow, Count - 1) / _pageSize : -1;
        int frozen = frozenRows > 0 ? (Math.Min(frozenRows, Count) - 1) / _pageSize : -1;
        int bottom = bottomRows > 0 ? Math.Max(0, Count - bottomRows) / _pageSize : -1;
        if (!_dirty && first == _firstPage && last == _lastPageShown && frozen == _frozenPage && bottom == _bottomPage) return;

        if (_firstPage >= 0 && first >= 0 && (first != _firstPage || last != _lastPageShown))
            _direction = first < _firstPage || first == _firstPage && last < _lastPageShown ? -1 : 1;
        _firstPage = first;
        _lastPageShown = last;
        _frozenPage = frozen;
        _bottomPage = bottom;

        var now = TimeProvider.GetUtcNow();
        var pause = now - _lastChange;
        _lastChange = now;
        if (_dirty || pause >= Options.ScrollDebounce || pause < TimeSpan.Zero) ScheduleUpdate();
        else ArmTimer(Options.ScrollDebounce);
        _dirty = false;
    }

    private void ScheduleUpdate()
    {
        if (_updateScheduled) return;
        _updateScheduled = true;
        Post(s_runUpdate);
    }

    /// <summary>One timer at a time: while the user scrolls on it is set again when it fires, not on every frame.</summary>
    private void ArmTimer(TimeSpan delay)
    {
        if (_timerArmed) return;
        _timerArmed = true;
        Task.Delay(delay, TimeProvider).ContinueWith(static (_, state) => ((VirtualRowCache)state!).Post(s_onTimer), this,
            CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    private void OnTimer()
    {
        _timerArmed = false;
        if (Source == null || _disposed) return;
        var rest = Options.ScrollDebounce - (TimeProvider.GetUtcNow() - _lastChange);
        if (rest > TimeSpan.Zero && rest <= Options.ScrollDebounce) ArmTimer(rest);
        else RunUpdate();
    }

    private void Post(SendOrPostCallback callback)
    {
        if (Scheduler is { } scheduler) scheduler(callback, this);
        else if (_owner.OwnerContext is { } context) context.Post(callback, this);
        else callback(this);
    }

    // ── Pages ───────────────────────────────────────────────────────

    private void RunUpdate()
    {
        _updateScheduled = false;
        if (Source == null || _disposed || !_countKnown || _countPending || Count <= 0 || _owner.IsDetachedOrDisposed) return;

        _tick++;
        int lastIndex = (Count - 1) / _pageSize;
        int prefetch = Options.PrefetchPages;
        int from = _firstPage, to = Math.Min(_lastPageShown, lastIndex);
        if (from >= 0)
        {
            // The pages on screen first, then the frozen rows', then the ones ahead
            Need(from, to);
            Need(0, Math.Min(_frozenPage, lastIndex));
            if (_bottomPage >= 0) Need(_bottomPage, lastIndex);
            if (_direction > 0) Need(to + 1, (int)Math.Min(lastIndex, (long)to + prefetch));
            else Need(Math.Max(0, from - prefetch), from - 1);
        }
        else
        {
            Need(0, Math.Min(_frozenPage, lastIndex));
            if (_bottomPage >= 0) Need(_bottomPage, lastIndex);
        }

        // The user scrolled away from the others: stop loading them, and let a failed one be tried again when it is back
        foreach (var page in _pages.Values.Where(p => p.LastUsed != _tick).ToArray())
        {
            Cancel(page);
            if ((page.Items == null || page.Stale) && !IsHeld(page)) Remove(page);
        }
        Evict();

        int generation = Generation;
        foreach (var page in _pages.Values.Where(p => p.LastUsed == _tick).OrderBy(Priority).ToArray())
        {
            if (page.Request != null || page.Failed || page.Items != null && (!page.Stale || IsHeld(page))) continue;
            StartPage(page);
            if (generation != Generation || _countPending) return; // a source that answers at once may lead here
        }
        _owner.NotifyVirtualLoading();
    }

    private int Priority(Page page) =>
        page.Index >= _firstPage && page.Index <= _lastPageShown ? 0 : page.Index <= _frozenPage || _bottomPage >= 0 && page.Index >= _bottomPage ? 1 : 2;

    private void Need(int from, int to)
    {
        for (int index = Math.Max(0, from); index <= to; index++)
        {
            if (!_pages.TryGetValue(index, out var page)) _pages[index] = page = new Page(index);
            page.LastUsed = _tick;
        }
    }

    private bool IsShown(int index) =>
        _firstPage >= 0 && index >= _firstPage && index <= _lastPageShown || index <= _frozenPage ||
        _bottomPage >= 0 && index >= _bottomPage;

    private int RowsOf(int index) => (int)Math.Min(_pageSize, Count - (long)index * _pageSize);

    private void StartPage(Page page)
    {
        if (Source is not { } source) return;
        var request = page.Request = new CancellationTokenSource();
        int start = page.Index * _pageSize, count = RowsOf(page.Index);
        _ = RunPageAsync(source, page, request, start, count, _query);
    }

    private async Task RunPageAsync(IKumikoVirtualSource source, Page page, CancellationTokenSource request, int start,
        int count, KumikoQuery query)
    {
        IReadOnlyList<object> items;
        try
        {
            // Resume on the UI thread (no ConfigureAwait(false)) when there is a context; see Complete for the rest.
            items = await source.GetRangeAsync(start, count, query, request.Token)
                    ?? throw new InvalidOperationException("The virtual source returned no rows.");
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            Complete(() =>
            {
                if (page.Request != request || _disposed) return; // canceled: ignored
                page.Request = null;
                page.Failed = true;
                _owner.OnVirtualRangeFailed(new KumikoRangeLoadFailedEventArgs(start, count, ex));
            });
            return;
        }
        Complete(() =>
        {
            if (page.Request != request || _disposed) return;
            page.Request = null;
            bool complete = StoreUnlessHeld(page, items);
            Evict();
            _owner.OnVirtualRowsChanged();
            if (!complete && Source != null && !_countPending) RequestCount(); // rows have gone since the count was read
        });
    }

    /// <summary>
    /// <see cref="Store"/>, except that a page with a row being edited keeps its items: it is loaded again after the edit.
    /// </summary>
    private bool StoreUnlessHeld(Page page, IReadOnlyList<object> items)
    {
        if (!IsHeld(page)) return Store(page, items);
        page.Stale = true;
        return items.Count >= RowsOf(page.Index);
    }

    /// <summary>Put the items of a page in place. Returns false when there are fewer than the page has rows.</summary>
    private bool Store(Page page, IReadOnlyList<object> items)
    {
        Release(page);
        int count = RowsOf(page.Index), start = page.Index * _pageSize;
        var stored = new object?[Math.Max(0, count)];
        for (int i = 0; i < stored.Length && i < items.Count; i++)
        {
            if (items[i] is not { } item) continue; // the row keeps its placeholder
            stored[i] = item;
            _rowOf.TryAdd(item, start + i);
            _owner.TrackVirtualItem(item, true);
        }
        page.Items = stored;
        page.Stale = page.Failed = false;
        _loadedItems = null;
        return items.Count >= count;
    }

    private void Release(Page page)
    {
        if (page.Items is not { } items) return;
        int start = page.Index * _pageSize;
        for (int i = 0; i < items.Length; i++)
        {
            if (items[i] is not { } item) continue;
            if (_rowOf.TryGetValue(item, out int row) && row == start + i)
            {
                _rowOf.Remove(item);
                _owner.TrackVirtualItem(item, false);
            }
        }
        page.Items = null;
        _loadedItems = null;
    }

    private void Remove(Page page)
    {
        Release(page);
        _pages.Remove(page.Index);
        if (ReferenceEquals(_lastPage, page)) _lastPage = null;
    }

    private static void Cancel(Page page)
    {
        var request = page.Request;
        page.Request = null;
        request?.Cancel();
    }

    /// <summary>Drop the pages not shown for the longest time, down to the limit; the ones in use stay.</summary>
    private void Evict()
    {
        int surplus = LoadedPageCount - Options.MaxCachedPages;
        if (surplus <= 0) return;
        foreach (var page in _pages.Values.Where(p => p.Items != null && p.LastUsed != _tick && !IsShown(p.Index) && !IsHeld(p))
                     .OrderBy(p => p.LastUsed).Take(surplus).ToArray())
            Remove(page);
    }

    // ── The row count ───────────────────────────────────────────────

    /// <summary>Read the count: changes made in one turn of the UI thread ask once.</summary>
    internal void RequestCount(KumikoRemoteRequestReason reason = KumikoRemoteRequestReason.Load)
    {
        _countReason = reason;
        _countPending = true;
        _countFailed = false;
        if (!_countScheduled)
        {
            _countScheduled = true;
            Post(s_runCount);
        }
        _owner.NotifyVirtualLoading();
    }

    private void RunCount()
    {
        if (!_countScheduled) return;
        _countScheduled = false;
        if (Source is not { } source || _disposed || _owner.IsDetachedOrDisposed) return;
        _countRequest?.Cancel();
        var request = new CancellationTokenSource();
        _countRequest = request;
        _query = _owner.GetVirtualQuery();
        _ = RunCountAsync(source, request, _query, Math.Max(0, _firstPage), _pageSize, _countReason);
    }

    private async Task RunCountAsync(IKumikoVirtualSource source, CancellationTokenSource request, KumikoQuery query,
        int pageIndex, int pageSize, KumikoRemoteRequestReason reason)
    {
        int count;
        KumikoRemoteResult? first = null;
        try
        {
            if (source is KumikoRemoteVirtualSource remote)
            {
                // One request for the count, the summaries and the rows on screen
                var summaries = remote.Source.Capabilities.HasFlag(KumikoRemoteCapabilities.Summaries)
                    ? _owner.RemoteSummaryDescriptions(table: true, groups: false)
                    : null;
                first = await remote.FetchAsync(query, pageIndex * pageSize, pageSize, summaries, includeTotal: true,
                    reason, request.Token);
                count = KumikoRemoteVirtualSource.TotalOf(first);
            }
            else
            {
                count = await source.GetCountAsync(query, request.Token);
            }
            if (count < 0) throw new InvalidOperationException("The virtual source returned a negative row count.");
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            Complete(() =>
            {
                if (_countRequest != request || _disposed) return;
                _countRequest = null;
                _countPending = false;
                _countFailed = true;
                _owner.OnVirtualRangeFailed(new KumikoRangeLoadFailedEventArgs(0, 0, ex));
            });
            return;
        }
        Complete(() =>
        {
            if (_countRequest != request || _disposed) return;
            int generation = Generation;
            EndEdits(firstRow: count);
            if (_countRequest != request || _disposed || generation != Generation || _countScheduled) return; // a handler sorted or refreshed
            _countRequest = null;
            _countPending = false;
            bool changed = Count != count || first?.Summaries != null || Summaries != null;
            Count = count;
            _countKnown = true;
            Summaries = first?.Summaries;
            foreach (var page in _pages.Values.ToArray())
            {
                int rows = RowsOf(page.Index);
                if (rows <= 0)
                {
                    Cancel(page);
                    Remove(page);
                }
                else if (page.Items != null && page.Items.Length != rows)
                {
                    page.Stale = true; // rows were added or removed at its end
                }
            }
            if (first != null && pageSize == _pageSize && RowsOf(pageIndex) > 0 && first.Items.Count >= RowsOf(pageIndex))
            {
                if (!_pages.TryGetValue(pageIndex, out var page)) _pages[pageIndex] = page = new Page(pageIndex);
                Cancel(page);
                page.LastUsed = _tick;
                StoreUnlessHeld(page, first.Items);
            }
            _dirty = true;
            if (changed) _owner.OnVirtualViewChanged(rowsKept: true);
            else _owner.OnVirtualRowsChanged();
        });
    }

    /// <summary>Run <paramref name="action"/> on the source's thread.</summary>
    private void Complete(Action action)
    {
        if (_owner.OnOwnerThread || _owner.OwnerContext is not { } context) action();
        else context.Post(static state => ((Action)state!)(), action);
    }
}
