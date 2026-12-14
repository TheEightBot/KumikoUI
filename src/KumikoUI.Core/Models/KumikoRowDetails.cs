using System.Collections;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Models;

/// <summary>
/// The details panels of a source's rows (<see cref="KumikoSource.RowDetails"/>): which rows show one, how tall it is, who
/// draws it and what the user does to open it. A panel opens under the cells of its row and is part of it: row indexes,
/// the selection, sorting and grouping do not change when it does.
/// </summary>
/// <remarks>
/// <para>
/// Nothing shows until <see cref="Renderer"/> is set. Then add a <see cref="KumikoRowDetailsColumn"/> for the chevrons, or
/// choose other <see cref="Triggers"/>, or call <see cref="SetExpanded"/>.
/// </para>
/// <para>
/// Open rows are remembered by item, by reference as the selection does it, so they stay open through a sort, a filter,
/// grouping and edits; an item hidden by a filter shows its details again when it comes back. An item that leaves the
/// source is forgotten, without an event, also when the items are replaced by others. Items of a value type, boxed anew
/// on every read, cannot stay open. Over a <see cref="KumikoSource.VirtualSource"/> every row has the same height, so no
/// details show.
/// </para>
/// </remarks>
public sealed class KumikoRowDetails
{
    private readonly KumikoSource _source;
    private readonly HashSet<object> _expanded = new(RowKeyComparer.Instance);
    private ReadOnlyCollectionView? _expandedView;
    private object? _revealItem; // opened: scroll its panel into view with the next frame
    private bool _syncing;

    internal KumikoRowDetails(KumikoSource source) => _source = source;

    // ── Options ──────────────────────────────────────────────────

    /// <summary>
    /// Draws the panels: a <see cref="KumikoFieldListRowDetails"/> for a list of labels and values, or your own. Null (the
    /// default) turns row details off; the open rows are remembered, but show nothing.
    /// </summary>
    public IKumikoRowDetailsRenderer? Renderer
    {
        get;
        set
        {
            if (ReferenceEquals(field, value)) return;
            if (field is IKumikoInteractiveRowDetailsRenderer old) old.RedrawRequested -= OnRendererRedrawRequested;
            field = value;
            if (value is IKumikoInteractiveRowDetailsRenderer interactive) interactive.RedrawRequested += OnRendererRedrawRequested;
            OnHeightsChanged();
        }
    }

    /// <summary>Whether row details are on: a <see cref="Renderer"/> is set.</summary>
    public bool IsEnabled => Renderer != null;

    /// <summary>What the user does to open and close details. Default: <see cref="KumikoRowDetailsTriggers.Toggle"/>.</summary>
    public KumikoRowDetailsTriggers Triggers
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            _source.NotifyRowDetailsRedraw();
        }
    } = KumikoRowDetailsTriggers.Toggle;

    /// <summary>
    /// Whether every panel is <see cref="Height"/> tall (<see cref="KumikoRowDetailsHeightMode.Fixed"/>, the default) or as
    /// tall as the renderer measures it (<see cref="KumikoRowDetailsHeightMode.Auto"/>).
    /// </summary>
    public KumikoRowDetailsHeightMode HeightMode
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            OnHeightsChanged();
        }
    } = KumikoRowDetailsHeightMode.Fixed;

    /// <summary>
    /// The height of a panel in <see cref="KumikoRowDetailsHeightMode.Fixed"/> mode, and the height assumed for one that
    /// was not measured yet in <see cref="KumikoRowDetailsHeightMode.Auto"/> mode. Like the row heights of the style, it grows
    /// with the grid's text scaling, as <see cref="MinHeight"/> and <see cref="MaxHeight"/> do. Default: 120.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is not a finite number of 1 or more.</exception>
    public float Height
    {
        get;
        set
        {
            if (!float.IsFinite(value) || value < 1f)
                throw new ArgumentOutOfRangeException(nameof(value), value, "The height must be a finite number of 1 or more.");
            if (Input.InertialScroller.Differs(field, value))
            {
                field = value;
                OnHeightsChanged();
            }
        }
    } = 120f;

    /// <summary>The least height of a measured panel (<see cref="KumikoRowDetailsHeightMode.Auto"/>). Null (the default): no limit.</summary>
    public float? MinHeight
    {
        get;
        set
        {
            if (Nullable.Equals(field, value)) return;
            field = value;
            OnHeightsChanged();
        }
    }

    /// <summary>
    /// The greatest height of a measured panel (<see cref="KumikoRowDetailsHeightMode.Auto"/>); what does not fit is cut
    /// off. Null (the default): no limit. A <see cref="MinHeight"/> above it wins.
    /// </summary>
    public float? MaxHeight
    {
        get;
        set
        {
            if (Nullable.Equals(field, value)) return;
            field = value;
            OnHeightsChanged();
        }
    }

    /// <summary>
    /// Whether any number of rows can show details at a time. Default: <c>true</c>. With <c>false</c>, opening one closes
    /// the others; rows that are open when you set it stay open until then.
    /// </summary>
    public bool AllowMultipleExpanded { get; set; } = true;

    /// <summary>
    /// Whether opening the details of a row on screen scrolls the grid until the whole panel shows, as far as the row
    /// itself stays in view. Default: <c>true</c>. Opening several rows at once (<see cref="ExpandAll"/>) does not scroll.
    /// </summary>
    public bool ScrollIntoViewOnExpand { get; set; } = true;

    /// <summary>
    /// Which items have details. Null (the default): every item. A row without details shows no chevron and cannot be
    /// opened. It is called while rows are drawn, so it must be fast. Call <see cref="InvalidateHeights"/> when its answers
    /// change; a row that is already open stays open.
    /// </summary>
    public Func<object, bool>? HasDetails
    {
        get;
        set
        {
            if (ReferenceEquals(field, value)) return;
            field = value;
            _source.NotifyRowDetailsRedraw();
        }
    }

    // ── State ────────────────────────────────────────────────────

    /// <summary>The items whose details are open, in no particular order (a live view). Items without a row now are included.</summary>
    public IReadOnlyCollection<object> ExpandedItems => _expandedView ??= new ReadOnlyCollectionView(_expanded);

    /// <summary>How many items have their details open.</summary>
    public int ExpandedCount => _expanded.Count;

    /// <summary>Whether the details of <paramref name="item"/> are open.</summary>
    /// <param name="item">The row's item.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <c>null</c>.</exception>
    public bool IsExpanded(object item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return _expanded.Count > 0 && _expanded.Contains(item);
    }

    /// <summary>Whether <paramref name="item"/> has details to open (<see cref="HasDetails"/>).</summary>
    /// <param name="item">The row's item.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <c>null</c>.</exception>
    public bool CanExpand(object item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return HasDetails?.Invoke(item) ?? true;
    }

    /// <summary>
    /// Opens or closes the details of <paramref name="item"/>. Raises <see cref="Expanding"/>, which can cancel it, and
    /// <see cref="ExpandedChanged"/>.
    /// </summary>
    /// <param name="item">The row's item. One that is not in the source has no row to show its details under.</param>
    /// <param name="expanded">Whether the details should be open.</param>
    /// <returns>
    /// <c>true</c> when they are open or closed as asked for, also when they already were; <c>false</c> when the item has
    /// none (<see cref="CanExpand"/>) or a handler canceled the change.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <c>null</c>.</exception>
    public bool SetExpanded(object item, bool expanded)
    {
        ArgumentNullException.ThrowIfNull(item);
        _source.VerifyRowDetailsAccess();
        return SetExpandedCore(item, -1, expanded);
    }

    /// <summary>Opens the details of the row at <paramref name="visibleRow"/>, or closes them when they are open.</summary>
    /// <param name="visibleRow">The row in the current view.</param>
    /// <returns>Whether it changed: not for a group or summary row, a row without details, or a canceled change.</returns>
    public bool Toggle(int visibleRow)
    {
        _source.VerifyRowDetailsAccess();
        if (visibleRow < 0 || visibleRow >= _source.RowCount || _source.IsNonDataRow(visibleRow)) return false;
        object item = _source.GetItem(visibleRow);
        return SetExpandedCore(item, visibleRow, !IsExpanded(item));
    }

    /// <summary>
    /// Opens the details of every item that has them, shown or not, raising the events for each. Does nothing when
    /// <see cref="AllowMultipleExpanded"/> is <c>false</c>.
    /// </summary>
    public void ExpandAll()
    {
        _source.VerifyRowDetailsAccess();
        if (!AllowMultipleExpanded) return;
        bool changed = false;
        foreach (object item in _source.SnapshotItems())
            changed |= !_expanded.Contains(item) && CanExpand(item) && Change(item, true);
        if (changed) OnHeightsChanged();
    }

    /// <summary>Closes the details of every item, raising the events for each.</summary>
    public void CollapseAll()
    {
        _source.VerifyRowDetailsAccess();
        if (CollapseAllBut(null)) OnHeightsChanged();
    }

    /// <summary>
    /// Raised before the details of a row open or close, by the user or by code, on the UI thread. Set
    /// <see cref="System.ComponentModel.CancelEventArgs.Cancel"/> to prevent it.
    /// </summary>
    public event EventHandler<KumikoRowDetailsExpandingEventArgs>? Expanding;

    /// <summary>Raised after the details of a row opened or closed, by the user or by code.</summary>
    public event EventHandler<KumikoRowDetailsChangedEventArgs>? ExpandedChanged;

    /// <summary>
    /// Measures the panel of <paramref name="item"/> again with the next frame, for content the grid cannot see changing
    /// (<see cref="KumikoRowDetailsHeightMode.Auto"/>). A change the item raises through <c>PropertyChanged</c> needs no call.
    /// </summary>
    /// <param name="item">The row's item.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <c>null</c>.</exception>
    public void InvalidateHeight(object item) => _source.InvalidateRowHeight(item);

    /// <summary>Measures every panel again with the next frame it shows in, and redraws.</summary>
    public void InvalidateHeights() => _source.InvalidateRowHeights();

    /// <summary>
    /// What the panel of <paramref name="item"/> says, for a screen reader
    /// (<see cref="IKumikoRowDetailsRenderer.GetAccessibleText"/>), or <c>null</c>: also when the item has no row now.
    /// </summary>
    /// <param name="item">The row's item.</param>
    /// <param name="style">The grid's style.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> or <paramref name="style"/> is <c>null</c>.</exception>
    public string? GetAccessibleText(object item, KumikoStyle style)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(style);
        if (Renderer == null) return null;
        int row = _source.IndexOfItem(item);
        if (row < 0) return null;
        var context = new KumikoRowDetailsContext(item, row, default, isSelected: false, style, _source);
        return Renderer.GetAccessibleText(in context);
    }

    // ── For the grid ─────────────────────────────────────────────

    /// <summary>
    /// Whether panels can be shown: there is a renderer, and the rows are not those of a virtual source, which all have
    /// one height (#360).
    /// </summary>
    internal bool IsAvailable => Renderer != null && !_source.IsVirtualActive;

    /// <summary>Whether any row may show a panel now.</summary>
    internal bool HasPanels => _expanded.Count > 0 && IsAvailable;

    /// <summary>Whether the row of <paramref name="item"/> shows a panel. A hash lookup; allocates nothing.</summary>
    internal bool ShowsPanel(object item) => HasPanels && _expanded.Contains(item);

    /// <summary>Whether the user can open or close <paramref name="item"/> with <paramref name="trigger"/>.</summary>
    internal bool CanToggle(object item, KumikoRowDetailsTriggers trigger) =>
        IsAvailable && (Triggers & trigger) != 0 && CanExpand(item);

    /// <summary><see cref="Height"/> as <paramref name="style"/> draws it: at its text scale (#367).</summary>
    internal float HeightAt(KumikoStyle style) => Height * style.TextScale;

    /// <summary>A measured panel height within the limits, at the text scale of <paramref name="style"/>.</summary>
    internal float ClampHeight(float height, KumikoStyle style)
    {
        float min = Math.Max(1f, (MinHeight ?? 1f) * style.TextScale);
        if (float.IsNaN(height)) return min;
        return Math.Max(min, Math.Min(height, MaxHeight is { } max ? max * style.TextScale : float.MaxValue / 8));
    }

    /// <summary>The item whose panel was just opened and should scroll into view, once; null when there is none.</summary>
    internal object? TakeReveal()
    {
        object? item = _revealItem;
        _revealItem = null;
        return item;
    }

    /// <summary>Opens or closes one item; <paramref name="row"/> is its row when the caller knows it, else -1.</summary>
    internal bool SetExpandedCore(object item, int row, bool expanded)
    {
        if (_expanded.Contains(item) == expanded) return true;
        if (expanded && !CanExpand(item)) return false;
        if (!RaiseExpanding(item, row, expanded)) return false;

        bool closedOthers = expanded && !AllowMultipleExpanded && CollapseAllBut(item);
        Apply(item, expanded);
        if (expanded && ScrollIntoViewOnExpand) _revealItem = item;
        if (closedOthers) OnHeightsChanged();
        else _source.OnRowDetailsChanged(item, row);
        ExpandedChanged?.Invoke(this, new KumikoRowDetailsChangedEventArgs(item, expanded));
        return true;
    }

    /// <summary>The selection changed: with <see cref="KumikoRowDetailsTriggers.Selection"/> the open rows follow it.</summary>
    internal void OnSelectionChanged(IReadOnlyList<object> added, IReadOnlyList<object> removed)
    {
        if ((Triggers & KumikoRowDetailsTriggers.Selection) == 0 || !IsAvailable || _syncing) return;
        _syncing = true; // a handler that changes the selection does not come back here
        try
        {
            bool changed = false;
            foreach (object item in removed)
                changed |= _expanded.Contains(item) && Change(item, false);
            // One at a time: the last of them
            for (int i = AllowMultipleExpanded ? 0 : Math.Max(0, added.Count - 1); i < added.Count; i++)
            {
                object item = added[i];
                if (item is GroupRowKey || _expanded.Contains(item) || !CanExpand(item)) continue;
                if (!AllowMultipleExpanded) changed |= CollapseAllBut(item);
                if (!Change(item, true)) continue;
                changed = true;
                if (added.Count == 1 && ScrollIntoViewOnExpand) _revealItem = item;
            }
            if (changed) OnHeightsChanged();
        }
        finally
        {
            _syncing = false;
        }
    }

    /// <summary>Forgets items that left the source.</summary>
    internal void Forget(IList? items)
    {
        if (items == null || _expanded.Count == 0) return;
        for (int i = 0; i < items.Count && _expanded.Count > 0; i++)
            if (items[i] is { } item && _expanded.Remove(item) && ReferenceEquals(item, _revealItem)) _revealItem = null;
    }

    /// <summary>Forgets the items that are not in <paramref name="items"/> (the collection was reset).</summary>
    internal void ForgetMissing(IList items)
    {
        if (_expanded.Count == 0) return;
        var present = new HashSet<object>(RowKeyComparer.Instance);
        for (int i = 0; i < items.Count; i++)
            if (items[i] is { } item && _expanded.Contains(item)) present.Add(item);
        if (present.Count < _expanded.Count) _expanded.IntersectWith(present);
    }

    /// <summary>Forgets every item (the items were replaced).</summary>
    internal void ForgetAll()
    {
        _expanded.Clear();
        _revealItem = null;
    }

    /// <summary>Closes every item except <paramref name="kept"/>; returns whether one closed. The caller updates the layout.</summary>
    private bool CollapseAllBut(object? kept)
    {
        if (_expanded.Count == 0) return false;
        bool changed = false;
        foreach (object item in _expanded.ToArray())
            if (kept == null || !RowKeyComparer.Instance.Equals(item, kept)) changed |= Change(item, false);
        return changed;
    }

    /// <summary>One change of several: events and state, without the layout.</summary>
    private bool Change(object item, bool expanded)
    {
        if (!RaiseExpanding(item, -1, expanded)) return false;
        Apply(item, expanded);
        ExpandedChanged?.Invoke(this, new KumikoRowDetailsChangedEventArgs(item, expanded));
        return true;
    }

    private void Apply(object item, bool expanded)
    {
        if (expanded) _expanded.Add(item);
        else _expanded.Remove(item);
    }

    private bool RaiseExpanding(object item, int row, bool expanding)
    {
        if (Expanding is not { } handler) return true;
        var args = new KumikoRowDetailsExpandingEventArgs(item, row >= 0 ? row : _source.IndexOfItem(item), expanding);
        handler(this, args);
        return !args.Cancel;
    }

    private void OnHeightsChanged() => _source.OnRowDetailsHeightsChanged();

    private void OnRendererRedrawRequested(object? sender, EventArgs e) => _source.NotifyRowDetailsRedraw();

    private sealed class ReadOnlyCollectionView(HashSet<object> items) : IReadOnlyCollection<object>
    {
        public int Count => items.Count;
        public IEnumerator<object> GetEnumerator() => items.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => items.GetEnumerator();
    }
}
