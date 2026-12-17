using System.Collections;
using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace KumikoUI.Core.Models;

// Pinned rows (#356): chosen items whose rows stay at the top or bottom of the grid whatever the sort, the filter and
// the scroll position. The pinned rows are rows of the view like the others, at its two ends (ViewBuilder.Pinning.cs),
// so row indices, selection, editing and row heights need nothing special; only "does this row scroll?" asks
// FixedTopRowCount and FixedBottomRowCount.
public sealed partial class KumikoSource
{
    private readonly List<object> _pinnedTop = new();
    private readonly List<object> _pinnedBottom = new();
    private ReadOnlyCollection<object>? _pinnedTopView, _pinnedBottomView;
    private Func<object, KumikoPinPosition>? _pinnedItemSelector;
    private bool _filterPinnedItems;
    private PinSpec? _pinSpec; // what the next build reads; null after a change
    private int _frozenBottomRowCount;

    /// <summary>
    /// Keep an item that leaves the bound collection in the pinned lists, so it is pinned again when it comes back: set
    /// by a host while its own pinned lists are bound (they own the items then).
    /// </summary>
    internal bool KeepRemovedPins { get; set; }

    /// <summary>
    /// The items pinned to the top of the rows, in row order (see <see cref="Pin"/>). An item that is not in the
    /// bound collection stays listed without a row. Reading it allocates nothing.
    /// </summary>
    public IReadOnlyList<object> PinnedTopItems => _pinnedTopView ??= _pinnedTop.AsReadOnly();

    /// <summary>
    /// The items pinned to the bottom of the rows, in row order (see <see cref="Pin"/>). An item that is not in the
    /// bound collection stays listed without a row. Reading it allocates nothing.
    /// </summary>
    public IReadOnlyList<object> PinnedBottomItems => _pinnedBottomView ??= _pinnedBottom.AsReadOnly();

    /// <summary>
    /// Raised when <see cref="PinnedTopItems"/> or <see cref="PinnedBottomItems"/> changed, after the view: once per
    /// call that changed them, and when the bound collection loses pinned items. Not raised for items
    /// <see cref="PinnedItemSelector"/> pins.
    /// </summary>
    public event EventHandler<KumikoPinnedItemsChangedEventArgs>? PinnedItemsChanged;

    /// <summary>
    /// Pins items by rule: called for every item that is in neither list, when the view is rebuilt and when the item
    /// raises <c>PropertyChanged</c> (for any property; the view is rebuilt only when the answer changed). Its rows come
    /// after the listed ones, in the order the sort gives them. <c>null</c> (the default) pins nothing. The selector must
    /// be fast and free of side effects, and runs on a worker thread while background rebuilds apply
    /// (<see cref="BackgroundRebuildThreshold"/>). Setting it rebuilds the view; call <see cref="Refresh"/> when its
    /// answers change for a reason the items do not report.
    /// </summary>
    public Func<object, KumikoPinPosition>? PinnedItemSelector
    {
        get => _pinnedItemSelector;
        set
        {
            VerifyAccess();
            if (ReferenceEquals(_pinnedItemSelector, value)) return;
            _pinnedItemSelector = value;
            _pinSpec = null;
            RequestRebuild();
        }
    }

    /// <summary>
    /// Whether the filters, the filter predicate and a filtering search also hide pinned items. <c>false</c> (the
    /// default): a pinned row always shows. Setting it rebuilds the view when something is pinned.
    /// </summary>
    public bool FilterPinnedItems
    {
        get => _filterPinnedItems;
        set
        {
            VerifyAccess();
            if (_filterPinnedItems == value) return;
            _filterPinnedItems = value;
            _pinSpec = null;
            if (CanPin) RequestRebuild();
        }
    }

    /// <summary>The rows pinned to the top, the first rows of the view: the items of <see cref="PinnedTopItems"/> that have a row, and the selector's.</summary>
    public int PinnedTopRowCount
    {
        get
        {
            EnsureView();
            return _view.PinnedTopRows;
        }
    }

    /// <summary>The rows pinned to the bottom, the last rows of the view: the items of <see cref="PinnedBottomItems"/> that have a row, and the selector's.</summary>
    public int PinnedBottomRowCount
    {
        get
        {
            EnsureView();
            return _view.PinnedBottomRows;
        }
    }

    /// <summary>
    /// The rows that stay fixed at the top while the others scroll: the pinned rows, then the frozen rows
    /// (<see cref="PinnedTopRowCount"/> + <see cref="EffectiveFrozenRowCount"/>).
    /// </summary>
    public int FixedTopRowCount => PinnedTopRowCount + EffectiveFrozenRowCount;

    /// <summary>
    /// The number of rows at the end of the view that stay fixed at the bottom of the rows, directly above the rows
    /// pinned to the bottom. Like <see cref="FrozenRowCount"/> it goes by position, so it follows the sort and the
    /// filter, and it is 0 while grouping. While there are fewer rows than fit, the frozen bottom rows sit right after
    /// the row above them. The default is 0.
    /// </summary>
    public int FrozenBottomRowCount
    {
        get => IsGroupingActive ? 0 : _frozenBottomRowCount;
        set
        {
            VerifyAccess();
            int count = Math.Max(0, value);
            if (count == _frozenBottomRowCount) return;
            _frozenBottomRowCount = count;
            NotifyRedraw();
        }
    }

    /// <summary>
    /// The rows that stay fixed at the bottom while the others scroll: the frozen bottom rows (no more than there are
    /// rows left by the frozen rows at the top), then the pinned rows.
    /// </summary>
    public int FixedBottomRowCount
    {
        get
        {
            int pinned = PinnedBottomRowCount;
            int frozen = FrozenBottomRowCount;
            return frozen == 0 ? pinned : pinned + Math.Min(frozen, RowCount - pinned - FixedTopRowCount);
        }
    }

    /// <summary>
    /// Pins <paramref name="item"/>: its row moves to the top or bottom of the grid and stays there whatever the sort,
    /// the filter (unless <see cref="FilterPinnedItems"/>) and the scroll position. Pinned rows are outside every group.
    /// An item that is pinned already moves. An item that is not in the bound collection is listed without a row until it
    /// is added. Items are matched like selection does: by reference. Rebuilds the view when the lists change, so the
    /// selection, the current cell and an open editor follow the item. A hierarchy (<see cref="HierarchyBinding"/>) and a
    /// <see cref="VirtualSource"/> keep the order of their rows, so there the lists show nothing.
    /// </summary>
    /// <param name="item">The item to pin.</param>
    /// <param name="position">The end to pin it to; <see cref="KumikoPinPosition.None"/> unpins it.</param>
    /// <param name="index">Where in the list to put it, -1 (the default) for the end. Clamped to the list.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="position"/> is not a defined value.</exception>
    public void Pin(object item, KumikoPinPosition position, int index = -1)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (position is < KumikoPinPosition.None or > KumikoPinPosition.Bottom)
            throw new ArgumentOutOfRangeException(nameof(position));
        VerifyAccess();

        bool listed = FindPin(item, out var from, out int at);
        if (position == KumikoPinPosition.None)
        {
            if (!listed) return;
            from.RemoveAt(at);
            OnPinnedListsChanged(Array.Empty<object>(), new[] { item });
            return;
        }

        var to = position == KumikoPinPosition.Top ? _pinnedTop : _pinnedBottom;
        if (listed && ReferenceEquals(from, to))
        {
            int target = index < 0 ? to.Count - 1 : Math.Min(index, to.Count - 1);
            if (target == at) return;
        }
        if (listed) from.RemoveAt(at);
        to.Insert(index < 0 ? to.Count : Math.Min(index, to.Count), item);
        OnPinnedListsChanged(listed ? Array.Empty<object>() : new[] { item }, Array.Empty<object>());
    }

    /// <summary>
    /// Unpins <paramref name="item"/>: its row goes back to its sorted place. Nothing happens for an item in neither
    /// list; an item <see cref="PinnedItemSelector"/> pins stays pinned until the selector's answer changes.
    /// </summary>
    /// <param name="item">The item to unpin.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <c>null</c>.</exception>
    public void Unpin(object item) => Pin(item, KumikoPinPosition.None);

    /// <summary>
    /// Replaces both pinned lists with one rebuild: what <see cref="PinnedTopItems"/> and <see cref="PinnedBottomItems"/>
    /// return afterwards. An item given more than once keeps its first place, the top list first. Nothing happens, and
    /// <see cref="PinnedItemsChanged"/> is not raised, when the lists are the same already.
    /// </summary>
    /// <param name="top">The items to pin to the top, in row order; <c>null</c> for none.</param>
    /// <param name="bottom">The items to pin to the bottom, in row order; <c>null</c> for none.</param>
    /// <exception cref="ArgumentNullException">An item is <c>null</c>.</exception>
    public void SetPinnedItems(IEnumerable<object>? top, IEnumerable<object>? bottom)
    {
        VerifyAccess();
        var known = new HashSet<object>(RowKeyComparer.Instance);
        var newTop = Distinct(top, known);
        var newBottom = Distinct(bottom, known);
        if (SamePins(newTop, _pinnedTop) && SamePins(newBottom, _pinnedBottom)) return;

        var old = new HashSet<object>(_pinnedTop, RowKeyComparer.Instance);
        old.UnionWith(_pinnedBottom);
        object[] added = known.Where(item => !old.Contains(item)).ToArray();
        object[] removed = old.Where(item => !known.Contains(item)).ToArray();
        _pinnedTop.Clear();
        _pinnedTop.AddRange(newTop);
        _pinnedBottom.Clear();
        _pinnedBottom.AddRange(newBottom);
        OnPinnedListsChanged(added, removed);

        static List<object> Distinct(IEnumerable<object>? items, HashSet<object> known)
        {
            var list = new List<object>();
            if (items == null) return list;
            foreach (var item in items)
            {
                ArgumentNullException.ThrowIfNull(item, nameof(items));
                if (known.Add(item)) list.Add(item);
            }
            return list;
        }
    }

    /// <summary>
    /// Moves a pinned item within its list, which moves its row among the pinned rows (a row drag inside the pinned rows
    /// does this). Nothing happens for an item in neither list, or one that is there already.
    /// </summary>
    /// <param name="item">The item to move.</param>
    /// <param name="newIndex">The index it ends up at, clamped to the list.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <c>null</c>.</exception>
    public void MovePinnedItem(object item, int newIndex)
    {
        ArgumentNullException.ThrowIfNull(item);
        VerifyAccess();
        if (!FindPin(item, out var list, out int at)) return;
        Pin(item, ReferenceEquals(list, _pinnedTop) ? KumikoPinPosition.Top : KumikoPinPosition.Bottom,
            Math.Clamp(newIndex, 0, list.Count - 1));
    }

    /// <summary>
    /// Where <paramref name="item"/> is pinned: by its list, or by <see cref="PinnedItemSelector"/> (which is called)
    /// when it is in neither.
    /// </summary>
    /// <param name="item">The item to look up, in the bound collection or not.</param>
    /// <returns>The position, <see cref="KumikoPinPosition.None"/> when it is not pinned.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <c>null</c>.</exception>
    public KumikoPinPosition GetPinPosition(object item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return Pins?.PositionOf(item, out _) ?? KumikoPinPosition.None;
    }

    /// <summary>Whether the row at <paramref name="visibleRow"/> is pinned in the current view. Allocates nothing.</summary>
    /// <param name="visibleRow">The row in the view.</param>
    /// <returns>The end it is pinned to; <see cref="KumikoPinPosition.None"/> for any other row, a frozen row, or an index out of range.</returns>
    public KumikoPinPosition GetRowPinPosition(int visibleRow)
    {
        int rowCount = RowCount;
        if (visibleRow < 0 || visibleRow >= rowCount) return KumikoPinPosition.None;
        if (visibleRow < _view.PinnedTopRows) return KumikoPinPosition.Top;
        return visibleRow >= rowCount - _view.PinnedBottomRows ? KumikoPinPosition.Bottom : KumikoPinPosition.None;
    }

    /// <summary>Whether a row does not scroll: pinned or frozen, at either end.</summary>
    internal bool IsFixedRow(int visibleRow) =>
        visibleRow < FixedTopRowCount || visibleRow >= RowCount - FixedBottomRowCount;

    /// <summary>The rows <paramref name="visibleRow"/> can be dragged among: the rows pinned with it, or the rows that are not pinned.</summary>
    internal (int First, int Last) GetPinBand(int visibleRow)
    {
        int rowCount = RowCount, top = PinnedTopRowCount, bottom = rowCount - _view.PinnedBottomRows;
        return visibleRow < top ? (0, top - 1) : visibleRow >= bottom ? (bottom, rowCount - 1) : (top, bottom - 1);
    }

    // ── Internals ────────────────────────────────────────────────

    /// <summary>Whether the lists or the selector can pin anything.</summary>
    private bool CanPin => _pinnedTop.Count > 0 || _pinnedBottom.Count > 0 || _pinnedItemSelector != null;

    /// <summary>The pins a build reads; null when nothing can be pinned.</summary>
    private PinSpec? Pins => !CanPin ? null
        : _pinSpec ??= new PinSpec(_pinnedTop, _pinnedBottom, _pinnedItemSelector, _filterPinnedItems);

    /// <summary>Drops the pinned items and the selector (the source is disposed).</summary>
    private void ReleasePins()
    {
        _pinnedTop.Clear();
        _pinnedBottom.Clear();
        _pinnedItemSelector = null;
        _pinSpec = null;
    }

    private bool FindPin(object item, out List<object> list, out int index)
    {
        list = _pinnedTop;
        index = IndexOfPin(list, item);
        if (index >= 0) return true;
        list = _pinnedBottom;
        index = IndexOfPin(list, item);
        return index >= 0;
    }

    private static int IndexOfPin(List<object> list, object item)
    {
        for (int i = 0; i < list.Count; i++)
            if (RowKeyComparer.Instance.Equals(list[i], item)) return i;
        return -1;
    }

    private static bool SamePins(List<object> a, List<object> b)
    {
        if (a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++)
            if (!RowKeyComparer.Instance.Equals(a[i], b[i])) return false;
        return true;
    }

    private void OnPinnedListsChanged(object[] added, object[] removed)
    {
        _pinSpec = null;
        RequestRebuild();
        RaisePinnedItemsChanged(added, removed);
    }

    private void RaisePinnedItemsChanged(object[] added, object[] removed) =>
        PinnedItemsChanged?.Invoke(this, new KumikoPinnedItemsChangedEventArgs(
            _pinnedTop.ToArray(), _pinnedBottom.ToArray(), added, removed));

    /// <summary>
    /// Takes the listed items <paramref name="isGone"/> accepts out of the lists, so the source does not hold items the
    /// collection dropped. Returns them; null when there are none. The caller rebuilds and raises the event.
    /// </summary>
    private object[]? DropPins(Func<object, bool> isGone)
    {
        if (KeepRemovedPins || _pinnedTop.Count + _pinnedBottom.Count == 0) return null;
        List<object>? gone = null;
        Drop(_pinnedTop);
        Drop(_pinnedBottom);
        if (gone == null) return null;
        _pinSpec = null;
        return gone.ToArray();

        void Drop(List<object> list)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (!isGone(list[i])) continue;
                (gone ??= new List<object>()).Add(list[i]);
                list.RemoveAt(i);
            }
        }
    }

    /// <summary>Drops the pins of items that are no longer in <paramref name="items"/> (after a reset).</summary>
    private object[]? DropMissingPins(IList items)
    {
        if (KeepRemovedPins || _pinnedTop.Count + _pinnedBottom.Count == 0) return null;
        var present = new HashSet<object>(RowKeyComparer.Instance);
        for (int i = 0; i < items.Count; i++)
            if (items[i] is { } item) present.Add(item);
        return DropPins(item => !present.Contains(item));
    }

    /// <summary>Rebuilds after the collection was read again, without the pins of items it no longer has.</summary>
    private void RequestRebuildDroppingPins()
    {
        object[]? unpinned = DropMissingPins(_sourceItems);
        ForgetRowStateOfMissingItems();
        RequestRebuild();
        if (unpinned != null) RaisePinnedItemsChanged(Array.Empty<object>(), unpinned);
    }

    /// <summary>The pins a change of the bound collection ends: the items it removed and no longer holds.</summary>
    private object[]? DropPinsFor(NotifyCollectionChangedEventArgs e)
    {
        if (KeepRemovedPins || _pinnedTop.Count + _pinnedBottom.Count == 0 || _disposed || _detached || _isReordering ||
            _isRemoving || !CheckAccess())
            return null;
        if (e.Action == NotifyCollectionChangedAction.Reset) return DropMissingPins(_sourceItems);
        if (e.Action is not (NotifyCollectionChangedAction.Remove or NotifyCollectionChangedAction.Replace) ||
            e.OldItems is not { } removed)
            return null;
        // Only a pinned item that left is looked up in the collection: it may be there more than once.
        return DropPins(item => ContainsItem(removed, item) && !ContainsItem(_sourceItems, item));

        static bool ContainsItem(IList list, object item)
        {
            for (int i = 0; i < list.Count; i++)
                if (RowKeyComparer.Instance.Equals(list[i], item)) return true;
            return false;
        }
    }

    /// <summary>A change of the bound collection: first the pins it ends, then the change itself.</summary>
    private void OnSourceCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        object[]? unpinned = DropPinsFor(e);
        OnSourceCollectionChangedCore(e);
        if (unpinned != null) RaisePinnedItemsChanged(Array.Empty<object>(), unpinned);
    }

    /// <summary>
    /// Whether a changed item now belongs in another band because the selector answers differently than when the view
    /// was built.
    /// </summary>
    private bool SelectorMovesRow(object? item)
    {
        if (_pinnedItemSelector == null || item == null || FindPin(item, out _, out _)) return false;
        var now = PinSpec.Select(_pinnedItemSelector, item);
        var shown = _view.SelectorPins is { } pins && pins.TryGetValue(item, out var position)
            ? position
            : KumikoPinPosition.None;
        return now != shown;
    }

    /// <summary>
    /// Whether an add or remove of <paramref name="items"/> can follow the view without a rebuild as far as pins go:
    /// none of them is pinned, and table summaries cover the view's rows.
    /// </summary>
    private bool CanUpdateAroundPins(IList? items)
    {
        if (Pins is not { } pins) return _view.PinnedTopRows + _view.PinnedBottomRows == 0;
        if (items == null || _view.SummaryIndices != null) return false;
        foreach (object? item in items)
        {
            if (item == null || pins.PositionOf(item, out _) != KumikoPinPosition.None ||
                _view.SelectorPins?.ContainsKey(item) == true)
                return false;
        }
        return true;
    }

    /// <summary>
    /// <see cref="ReorderRow"/> for rows that are pinned: moves the item in its list. Null when neither row is, or both
    /// were pinned by the selector, whose rows keep the order of the collection or the sort like the others.
    /// </summary>
    private KumikoReorderResult? ReorderPinnedRow(int from, int to)
    {
        var band = GetRowPinPosition(from);
        if (band != GetRowPinPosition(to)) return KumikoReorderResult.NotSupportedAcrossPinnedRows;
        if (band == KumikoPinPosition.None) return null;

        object item = GetItem(from);
        bool listed = FindPin(item, out _, out _);
        bool targetListed = FindPin(GetItem(to), out _, out int target);
        if (!listed && !targetListed) return null;
        // The selector's rows come after the listed ones: neither can be put among the others.
        if (!listed || !targetListed) return KumikoReorderResult.NotSupportedAcrossPinnedRows;
        MovePinnedItem(item, target);
        return KumikoReorderResult.Moved;
    }
}
