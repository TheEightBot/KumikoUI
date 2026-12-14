using KumikoUI.Core.Data;

namespace KumikoUI.Core.Models;

/// <summary>
/// The pinned items a view is built with (#356): where each listed item goes, the selector for the others and whether
/// filters apply to them. Immutable, so a build on a worker can read it while the lists change.
/// </summary>
internal sealed class PinSpec
{
    private readonly Dictionary<object, int> _listed; // index in the top list, or ~index in the bottom list

    public PinSpec(IReadOnlyList<object> top, IReadOnlyList<object> bottom, Func<object, KumikoPinPosition>? selector,
        bool filterPinned)
    {
        _listed = new Dictionary<object, int>(top.Count + bottom.Count, RowKeyComparer.Instance);
        for (int i = 0; i < top.Count; i++) _listed[top[i]] = i;
        for (int i = 0; i < bottom.Count; i++) _listed[bottom[i]] = ~i;
        Selector = selector;
        FilterPinned = filterPinned;
    }

    /// <summary>Pins the items that are in neither list.</summary>
    public Func<object, KumikoPinPosition>? Selector { get; }

    /// <summary>Whether a pinned item that fails the filters has no row.</summary>
    public bool FilterPinned { get; }

    /// <summary>Where <paramref name="item"/> is pinned, and its place in its list (-1 when the selector pinned it).</summary>
    public KumikoPinPosition PositionOf(object item, out int order)
    {
        if (_listed.Count > 0 && _listed.TryGetValue(item, out int index))
        {
            order = index >= 0 ? index : ~index;
            return index >= 0 ? KumikoPinPosition.Top : KumikoPinPosition.Bottom;
        }
        order = -1;
        return Select(Selector, item);
    }

    /// <summary>The selector's answer for an item; anything but Top and Bottom means not pinned.</summary>
    public static KumikoPinPosition Select(Func<object, KumikoPinPosition>? selector, object item) =>
        selector?.Invoke(item) is { } position and (KumikoPinPosition.Top or KumikoPinPosition.Bottom)
            ? position
            : KumikoPinPosition.None;
}

// Pinned rows (#356): pinned items are taken out of the rows while filtering and spliced back in at the ends of the
// view, so rows, selection, editing and geometry keep working on one list.
internal sealed partial class ViewBuilder
{
    // The source indices of the pinned rows: the listed ones with their place in their list, and the ones the selector
    // pinned (sorted like the body, after the listed ones).
    private List<(int Order, int Source)>? _topListed, _bottomListed;
    private List<int>? _topSelected, _bottomSelected;
    private List<int>? _pinnedPassing; // the pinned rows that pass the filters: the ones table summaries cover
    private bool _pinnedFailing;       // some pinned row is shown although it fails the filters
    private bool HasPinnedRows => _topListed != null || _view.PageTopPins != null;

    /// <summary>
    /// Takes the item at source index <paramref name="index"/> out of the body when it is pinned. Returns false for an
    /// item that is not.
    /// </summary>
    private bool TryPin(PinSpec pins, object item, int index, bool passes)
    {
        var position = pins.PositionOf(item, out int order);
        if (position == KumikoPinPosition.None) return false;

        if (order < 0)
            (_view.SelectorPins ??= new Dictionary<object, KumikoPinPosition>(RowKeyComparer.Instance))[item] = position;
        if (!passes && pins.FilterPinned) return true; // pinned, but the filters hide it

        _topListed ??= new List<(int, int)>();
        _bottomListed ??= new List<(int, int)>();
        _topSelected ??= new List<int>();
        _bottomSelected ??= new List<int>();
        _pinnedPassing ??= new List<int>();
        bool top = position == KumikoPinPosition.Top;
        if (order >= 0) (top ? _topListed : _bottomListed).Add((order, index));
        else (top ? _topSelected : _bottomSelected).Add(index);
        if (passes) _pinnedPassing.Add(index);
        else _pinnedFailing = true;
        return true;
    }

    /// <summary>
    /// The pinned rows of both ends. While paging (#345) the view keeps them: they are on every page, and another page of
    /// the same view is shown without filtering again.
    /// </summary>
    private (int[] Top, int[] Bottom) PinnedRows()
    {
        if (_view.PageTopPins is { } top) return (top, _view.PageBottomPins!);
        var rows = (Top: PinnedRows(_topListed!, _topSelected!), Bottom: PinnedRows(_bottomListed!, _bottomSelected!));
        if (_view.AllIndices != null) (_view.PageTopPins, _view.PageBottomPins) = rows;
        return rows;
    }

    /// <summary>The pinned rows of one end in row order: the listed ones in list order, then the selector's.</summary>
    private int[] PinnedRows(List<(int Order, int Source)> listed, List<int> selected)
    {
        listed.Sort(static (a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : a.Source.CompareTo(b.Source));
        Sort(selected);
        var rows = new int[listed.Count + selected.Count];
        for (int i = 0; i < listed.Count; i++) rows[i] = listed[i].Source;
        selected.CopyTo(rows, listed.Count);
        return rows;
    }

    /// <summary>Puts the pinned rows at the ends of an ungrouped view.</summary>
    private void SplicePinnedRows()
    {
        if (!HasPinnedRows) return;
        var indices = _view.ViewIndices;
        KeepSummaryRows(grouped: false);
        var (top, bottom) = PinnedRows();
        indices.InsertRange(0, top);
        indices.AddRange(bottom);
        _view.PinnedTopRows = top.Length;
        _view.PinnedBottomRows = bottom.Length;
    }

    /// <summary>
    /// Wraps the groups <paramref name="emitGroups"/> adds to the flat view in the pinned rows, outside every group, and
    /// the group order of the search in the same rows.
    /// </summary>
    private void SplicePinnedRows(Action emitGroups, Func<int[]> groupOrder)
    {
        var view = _view;
        if (!HasPinnedRows)
        {
            emitGroups();
            view.GroupOrder = groupOrder();
            return;
        }

        var flat = view.FlatViewBuffer;
        var (top, bottom) = PinnedRows();
        foreach (int source in top) flat.Add(FlatViewRow.Data(source));
        emitGroups();
        foreach (int source in bottom) flat.Add(FlatViewRow.Data(source));
        view.PinnedTopRows = top.Length;
        view.PinnedBottomRows = bottom.Length;
        KeepSummaryRows(grouped: true); // the body is complete now (a remote build adds its rows while it emits them)

        int[] body = groupOrder();
        var order = new int[top.Length + body.Length + bottom.Length];
        top.CopyTo(order, 0);
        body.CopyTo(order, top.Length);
        bottom.CopyTo(order, top.Length + body.Length);
        view.GroupOrder = order;
    }

    /// <summary>
    /// Records what the table summaries cover when it is not exactly the view's indices: the body and the pinned rows
    /// that pass the filters, on every page. A pinned row shown only because filters skip it does not count.
    /// </summary>
    private void KeepSummaryRows(bool grouped)
    {
        if (_topListed == null) return; // another page of the same view
        if (!grouped && !_pinnedFailing && _view.AllIndices == null) return;
        var body = _view.AllIndices ?? _view.ViewIndices;
        var rows = new List<int>(body.Count + _pinnedPassing!.Count);
        rows.AddRange(body);
        rows.AddRange(_pinnedPassing);
        _view.SummaryIndices = rows;
    }

    /// <summary>The pinned items among the rows a server sent (#359): out of their groups, as in a local build.</summary>
    private void FindRemotePins()
    {
        if (_s.Pins is not { } pins) return;
        for (int i = 0; i < _items.Count; i++)
        {
            Check(i);
            if (_items[i] is { } item && TryPin(pins, item, i, passes: true))
                (_remotePins ??= new HashSet<int>()).Add(i);
        }
    }

    private HashSet<int>? _remotePins;
}
