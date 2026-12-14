using KumikoUI.Core.Data;

namespace KumikoUI.Core.Models;

// Data virtualization (#360): the rows of an IKumikoVirtualSource. The view is the identity over the row count, so it is
// built without touching a row; VirtualRowCache keeps and loads the rows, and this file connects the two.
public partial class KumikoSource
{
    /// <summary>The message of the exception for a virtual source next to another way of loading rows.</summary>
    internal const string ExclusiveVirtualMessage =
        "A virtual source excludes paging, incremental loading and a remote source on the same grid: clear Paging.PageSize, " +
        "IncrementalSource and RemoteSource before setting VirtualSource, or VirtualSource before setting one of them.";

    /// <summary>The message of the exception for a filter that only the grid could evaluate.</summary>
    internal const string PredicateVirtualMessage =
        "A filter predicate cannot be sent to a virtual source: use column filters (SetColumnFilter).";

    private VirtualRowCache? _virtual;
    private KumikoVirtualizationOptions? _virtualization;
    private int _notifiedVirtualRows = -1; // the row count listeners were last told, -1 for a view that has row keys
    private bool _virtualRowsKept;

    /// <summary>
    /// What <see cref="GetItem"/> returns for a row a <see cref="VirtualSource"/> has not loaded yet: one shared object,
    /// so that code which reads rows can skip it (or test <see cref="IsRowLoaded"/>).
    /// </summary>
    public static object PlaceholderItem { get; } = new UnloadedRow();

    private sealed class UnloadedRow
    {
        public override string ToString() => string.Empty;
    }

    /// <summary>Raised on the source's thread when the row count or a range of rows of the <see cref="VirtualSource"/>
    /// could not be loaded. The rows keep their placeholders; <see cref="InvalidateRange"/> tries again, and so does
    /// scrolling away and back.</summary>
    public event EventHandler<KumikoRangeLoadFailedEventArgs>? RangeLoadFailed;

    /// <summary>
    /// The table the rows are loaded from as the user scrolls (#360), or null (the default) to show the bound items. While
    /// one is set <see cref="RowCount"/> is the table's count from the start, only the rows on screen and the next ones are
    /// requested, and the ones not shown for the longest time are dropped (<see cref="Virtualization"/>). The items given
    /// to <see cref="SetItems"/> are kept aside and shown again when it is cleared.
    /// </summary>
    /// <remarks>
    /// The grid holds only part of the table, so a sort or a column filter is sent to the source, which clears the loaded
    /// rows, the selection and the current cell; grouping is off and the grid-wide search hides rows only when the
    /// server takes it (<see cref="KumikoRemoteCapabilities.Search"/>); every row has
    /// <see cref="KumikoStyle.RowHeight"/>. The selection holds loaded rows only: select all selects those, and a selected
    /// row that was dropped and loaded again is selected with its new item. Table summaries show the values of a
    /// <see cref="KumikoRemoteVirtualSource"/> whose server computes them and are empty otherwise.
    /// <para>
    /// A row with an open editor or row edit keeps its item until the edit ends: it is not dropped, and a
    /// <see cref="Refresh"/> or <see cref="InvalidateRange"/> loads its page again only after
    /// <see cref="Editing.EditSession.CellValueChanged"/> and <see cref="Editing.EditSession.RowEditEnded"/> were handled. A
    /// handler that saves in the background calls <see cref="InvalidateRange"/> when it is done. A sort, a filter, another
    /// source or page size, or a row count without the row commits the edit first, or cancels it when its value is refused.
    /// </para>
    /// <para>
    /// An open edit form (<see cref="Editing.KumikoEditForm"/>) holds its row in the same way until it closed and its events
    /// were handled, so close every form you create. What takes the row away saves a form with changed fields and cancels one
    /// without. When a field is refused the form stays open with everything that was typed, its
    /// <see cref="Editing.KumikoEditForm.Error"/> is <see cref="KumikoStrings.EditFormRowGone"/>, and it can be saved only if
    /// its own item is a loaded row again: it never writes to an item the grid has replaced.
    /// </para>
    /// <para>
    /// What needs every row, or rows of different heights, is off meanwhile and works again afterwards: grouping with its
    /// panel and hidden columns, pinned rows (<see cref="Pin"/>), the new-item row, row details, heights given to rows
    /// (<see cref="SetRowHeight"/>) and dragging rows. Cell ranges stay at their positions; their cells, and with them
    /// copying, pasting, cutting and clearing, are those of the loaded rows, and a pasted block ends at the first row that
    /// is not loaded.
    /// </para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// Paging is on, or an <see cref="IncrementalSource"/> or a <see cref="RemoteSource"/> is set: they exclude each other. Or
    /// a filter predicate is set, which cannot be sent, or a filter expression, which only a
    /// <see cref="KumikoRemoteVirtualSource"/> over a server with <see cref="KumikoRemoteCapabilities.FilterExpression"/> takes.
    /// </exception>
    public IKumikoVirtualSource? VirtualSource
    {
        get => _virtual?.Source;
        set
        {
            VerifyAccess();
            if (ReferenceEquals(value, _virtual?.Source) || _disposed) return;
            bool wasActive = IsVirtualActive;
            if (value != null && !wasActive)
            {
                if (IsPagingActive || _incremental?.ExplicitSource != null || IsRemoteActive)
                    throw new InvalidOperationException(ExclusiveVirtualMessage);
                if (_filterPredicate != null) throw new InvalidOperationException(PredicateVirtualMessage);
                if (_filterExpression != null && !CapabilitiesOf(value).HasFlag(KumikoRemoteCapabilities.FilterExpression))
                    throw new InvalidOperationException(ExpressionRemoteMessage);
                if (_tree != null) throw new InvalidOperationException(TreeRemoteMessage);
            }
            var rows = _virtual ??= new VirtualRowCache(this, Virtualization);
            _virtualRowsKept = false;
            rows.SetSource(value);
            if (value == null) ExitRemoteMode();
            else
            {
                if (!wasActive) _localItems = _itemsArgument;
                SetItemsCore(Array.Empty<object>());
                _sourceItemsAreCopy = true; // nothing is added to, removed from or moved in it
                rows.RequestCount();
            }
            MarkGroupedColumns(); // the grouping is off with a virtual source, so it hides no columns (#382)
            ReportGroupedColumns();
            NotifyVirtualLoading();
        }
    }

    /// <summary>How rows are loaded and kept while a <see cref="VirtualSource"/> is set. Never null.</summary>
    public KumikoVirtualizationOptions Virtualization => _virtualization ??= new KumikoVirtualizationOptions();

    /// <summary>
    /// Whether the item of <paramref name="visibleRow"/> is there: false only for a row of a <see cref="VirtualSource"/> that
    /// still has to be loaded. Such a row shows a placeholder and can be neither edited nor selected, but the current cell
    /// can rest on it.
    /// </summary>
    /// <param name="visibleRow">The visible row.</param>
    /// <returns>Whether it is loaded.</returns>
    public bool IsRowLoaded(int visibleRow)
    {
        EnsureView();
        return _view.Virtual is not { } rows ||
               visibleRow >= 0 && visibleRow < _view.VirtualCount && rows.ItemAt(visibleRow) != null;
    }

    /// <summary>
    /// Load rows of the <see cref="VirtualSource"/> again, because they changed or could not be loaded: at once where they are
    /// on screen (the old values stay until then), when they are shown next elsewhere. Reads the row count too when that
    /// failed; <see cref="Refresh"/> always does. Does nothing without a virtual source.
    /// </summary>
    /// <param name="start">The first row.</param>
    /// <param name="count">The number of rows.</param>
    /// <exception cref="ArgumentOutOfRangeException">A value is negative.</exception>
    public void InvalidateRange(int start, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(start);
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        VerifyAccess();
        _virtual?.InvalidateRange(start, count);
    }

    /// <summary>Whether a virtual source is set.</summary>
    internal bool IsVirtualActive => _virtual?.Source != null;

    /// <summary>The loaded rows of the virtual source, or null when there never was one.</summary>
    internal VirtualRowCache? VirtualRowsOrNull => _virtual;

    /// <summary>Raised when a virtual source started or finished loading.</summary>
    internal event Action? VirtualLoadingChanged;

    internal void NotifyVirtualLoading() => VirtualLoadingChanged?.Invoke();

    /// <summary>The query a virtual source gets: the sort, the filters and what else its server takes; grouping is off.</summary>
    internal KumikoQuery GetVirtualQuery()
    {
        var query = GetServerQuery();
        return query.Groups.Count == 0 ? query : new KumikoQuery(query.Sorts, query.Filters, null)
        {
            FilterExpression = query.FilterExpression, SearchText = query.SearchText, PropertyNames = query.PropertyNames,
        };
    }

    /// <summary>Whether the remote or virtual source can list the values of a column.</summary>
    internal bool HasServerDistinctValues => IsVirtualActive
        ? VirtualDistinctValues != null
        : IsRemoteActive && _remote!.Capabilities.HasFlag(KumikoRemoteCapabilities.DistinctValues) &&
          _remote.Source is IKumikoDistinctValuesSource;

    private IKumikoDistinctValuesSource? VirtualDistinctValues => _virtual?.Source switch
    {
        KumikoRemoteVirtualSource remote => remote.Source.Capabilities.HasFlag(KumikoRemoteCapabilities.DistinctValues)
            ? remote.Source as IKumikoDistinctValuesSource
            : null,
        IKumikoDistinctValuesSource values => values,
        _ => null,
    };

    /// <summary>The values of <paramref name="column"/> the server lists, under the other columns' filters.</summary>
    internal async Task<KumikoDistinctValuesResult> GetServerDistinctValuesAsync(KumikoColumn column) =>
        VirtualDistinctValues is { } values
            ? WithTexts(column, await values.GetDistinctValuesAsync(KumikoQuery.PropertyNameOf(column),
                GetVirtualQuery().WithoutFilterOf(column), CancellationToken.None))
            : await Remote.GetDistinctValuesAsync(column);

    /// <summary>A server's values with the text the grid shows for each, which its filter compares.</summary>
    internal KumikoDistinctValuesResult WithTexts(KumikoColumn column, KumikoDistinctValuesResult result)
    {
        if (result.Values.All(static v => v.Text != null)) return result;
        return new KumikoDistinctValuesResult(result.Values
            .Select(v => v.Text != null ? v : v with { Text = FormatCellValue(v.Value, column) }).ToArray())
        {
            IsTruncated = result.IsTruncated,
        };
    }

    /// <summary>The next row at or after <paramref name="row"/> worth asking for an item: skips unloaded pages at once.</summary>
    internal int NextLoadedRow(int row) => _view.Virtual is { } rows ? rows.NextLoadedRow(row) : row;

    private static object GetVirtualItem(ViewSnapshot view, int visibleRow)
    {
        if (visibleRow < 0 || visibleRow >= view.VirtualCount) throw new ArgumentOutOfRangeException(nameof(visibleRow));
        return view.Virtual!.ItemAt(visibleRow) ?? PlaceholderItem;
    }

    /// <summary>Publish the view of the virtual source: its row count and the server's summaries.</summary>
    private void PublishVirtualView()
    {
        var view = new ViewSnapshot { Virtual = _virtual, VirtualCount = _virtual!.Count };
        ViewBuilder.ComputeTableSummaries(view, CaptureBuildSettings(_sourceItems, itemsAreCopy: true, forWorker: false),
            CancellationToken.None);
        var oldItems = _view.Items as ItemBuffer;
        PublishView(view);
        ReturnItemBuffer(oldItems);
        CompleteViewUpdate();
        NotifyPendingChanged();
    }

    /// <summary>
    /// Raised before rows with an open edit go, with the first row that does: 0 for another query or source, more when there
    /// are fewer rows now. They are still there.
    /// </summary>
    internal event Action<int>? VirtualRowsDropping;

    internal void OnVirtualRowsDropping(int firstRow) => VirtualRowsDropping?.Invoke(firstRow);

    /// <summary>The row of a loaded item of the <see cref="VirtualSource"/>; -1 for another item or without one.</summary>
    internal int VirtualRowOf(object item) => _virtual?.RowOf(item) ?? -1;

    /// <summary>Keeps the row of an item that is being edited (<see cref="VirtualRowCache.Hold"/>); pair it with <see cref="LetItem"/>.</summary>
    internal void HoldItem(object item)
    {
        if (IsVirtualActive) _virtual!.Hold(item);
    }

    internal void LetItem(object item) => _virtual?.Let(item);

    /// <summary>Rows were loaded, dropped or invalidated: the same rows show other values.</summary>
    internal void OnVirtualRowsChanged()
    {
        if (_disposed) return;
        InvalidateCellText();
        NotifyRedraw();
        NotifyVirtualLoading();
    }

    /// <summary>The number of rows or the query changed.</summary>
    internal void OnVirtualViewChanged(bool rowsKept)
    {
        if (_disposed) return;
        _virtualRowsKept &= rowsKept; // a batch may hold both; VirtualArgs sets it again
        RequestRebuild();
        NotifyVirtualLoading();
    }

    internal void OnVirtualRangeFailed(KumikoRangeLoadFailedEventArgs args)
    {
        if (_disposed) return;
        RangeLoadFailed?.Invoke(this, args);
        OnVirtualRowsChanged();
    }

    /// <summary>Observe, or stop observing, the property changes of a loaded row's item.</summary>
    internal void TrackVirtualItem(object item, bool track)
    {
        if (item is not System.ComponentModel.INotifyPropertyChanged observable) return;
        if (track) TrackItem(observable);
        else UntrackItem(observable);
    }

    // ── ViewChanged ─────────────────────────────────────────────────

    /// <summary>
    /// The change as listeners get it: with a virtual source before or after it, rows are told apart by position, because
    /// there are no keys of rows that are not loaded.
    /// </summary>
    private KumikoViewChangedEventArgs VirtualArgs(KumikoViewChangedEventArgs args)
    {
        int oldRows = _notifiedVirtualRows;
        NoteVirtualRows();
        bool kept = _virtualRowsKept;
        _virtualRowsKept = true;
        if (oldRows < 0 && _view.Virtual == null) return args;
        return KumikoViewChangedEventArgs.VirtualRebuild(args, oldRows, _view.RowCount, kept && _view.Virtual != null,
            IndexOfRowKey);
    }

    private KumikoViewChangedEventArgs RedrawArgs(object?[] rowKeys) => _view.Virtual == null
        ? KumikoViewChangedEventArgs.Redraw(rowKeys)
        : KumikoViewChangedEventArgs.VirtualRedraw(_view.RowCount, IndexOfRowKey);

    private void NoteVirtualRows() => _notifiedVirtualRows = _view.Virtual == null ? -1 : _view.VirtualCount;
}
