using System.Collections;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui;

/// <summary>
/// Pinned rows (#356): <see cref="PinnedTopItems"/>, <see cref="PinnedBottomItems"/>, <see cref="Pin"/>,
/// <see cref="Unpin"/> and <see cref="PinnedItemSelector"/> keep the rows of chosen items at the top or bottom, whatever
/// the sort and the scroll position, and <see cref="FrozenBottomRowCount"/> freezes the last rows by position. The rows
/// live in Core (<see cref="KumikoSource.Pin"/>); this file is the property surface.
/// </summary>
public partial class KumikoDataGrid
{
    private KumikoPinnedItemsBinder? _pinnedItemsBinder; // created when a list is first bound

    private KumikoPinnedItemsBinder PinnedItemsBinder
    {
        get
        {
            if (_pinnedItemsBinder != null) return _pinnedItemsBinder;
            _pinnedItemsBinder = new KumikoPinnedItemsBinder(_dataSource);
            if (!IsObservingCollections) _pinnedItemsBinder.Detach(); // bound while disconnected: follow it once connected
            return _pinnedItemsBinder;
        }
    }

    // ── PinnedTopItems / PinnedBottomItems ──

    /// <summary>Identifies the <see cref="PinnedTopItems"/> bindable property.</summary>
    public static readonly BindableProperty PinnedTopItemsProperty = BindableProperty.Create(
        nameof(PinnedTopItems), typeof(IList), typeof(KumikoDataGrid), null,
        propertyChanged: (b, _, n) =>
        {
            var view = (KumikoDataGrid)b;
            view.PinnedItemsBinder.SetTop((IList?)n);
            view.InvalidateSurface();
        });

    /// <summary>
    /// The items pinned to the top, in row order: a list from the view model. When it implements
    /// <see cref="System.Collections.Specialized.INotifyCollectionChanged"/> the grid follows its changes, and what the
    /// grid changes (<see cref="Pin"/>, <see cref="Unpin"/>, a pinned row dragged) is written to it unless it is
    /// read-only. An item that is not in <c>ItemsSource</c> has no row until it is. Null (the default) binds nothing:
    /// <see cref="Pin"/> still works, and <see cref="KumikoSource.PinnedTopItems"/> of <see cref="DataSource"/> is what
    /// is pinned. Setting it back to null unpins the items. An item in both lists is pinned to the top.
    /// </summary>
    public IList? PinnedTopItems
    {
        get => (IList?)GetValue(PinnedTopItemsProperty);
        set => SetValue(PinnedTopItemsProperty, value);
    }

    /// <summary>Identifies the <see cref="PinnedBottomItems"/> bindable property.</summary>
    public static readonly BindableProperty PinnedBottomItemsProperty = BindableProperty.Create(
        nameof(PinnedBottomItems), typeof(IList), typeof(KumikoDataGrid), null,
        propertyChanged: (b, _, n) =>
        {
            var view = (KumikoDataGrid)b;
            view.PinnedItemsBinder.SetBottom((IList?)n);
            view.InvalidateSurface();
        });

    /// <summary>The items pinned to the bottom, in row order; otherwise like <see cref="PinnedTopItems"/>.</summary>
    public IList? PinnedBottomItems
    {
        get => (IList?)GetValue(PinnedBottomItemsProperty);
        set => SetValue(PinnedBottomItemsProperty, value);
    }

    // ── PinnedItemSelector / FilterPinnedItems ──

    /// <summary>Identifies the <see cref="PinnedItemSelector"/> bindable property.</summary>
    public static readonly BindableProperty PinnedItemSelectorProperty = BindableProperty.Create(
        nameof(PinnedItemSelector), typeof(Func<object, KumikoPinPosition>), typeof(KumikoDataGrid), null,
        propertyChanged: (b, _, n) =>
        {
            var view = (KumikoDataGrid)b;
            view._dataSource.PinnedItemSelector = (Func<object, KumikoPinPosition>?)n;
            view.InvalidateSurface();
        });

    /// <summary>
    /// Pins items by rule, for items in neither list: called for every item when the view is rebuilt, and for an item
    /// that raises <c>PropertyChanged</c>. It must be fast and free of side effects, and runs on a worker thread while
    /// background rebuilds apply. Null (the default) pins nothing (see <see cref="KumikoSource.PinnedItemSelector"/>).
    /// </summary>
    public Func<object, KumikoPinPosition>? PinnedItemSelector
    {
        get => (Func<object, KumikoPinPosition>?)GetValue(PinnedItemSelectorProperty);
        set => SetValue(PinnedItemSelectorProperty, value);
    }

    /// <summary>Identifies the <see cref="FilterPinnedItems"/> bindable property.</summary>
    public static readonly BindableProperty FilterPinnedItemsProperty = BindableProperty.Create(
        nameof(FilterPinnedItems), typeof(bool), typeof(KumikoDataGrid), false,
        propertyChanged: (b, _, n) =>
        {
            var view = (KumikoDataGrid)b;
            view._dataSource.FilterPinnedItems = (bool)n;
            view.InvalidateSurface();
        });

    /// <summary>Whether filters and a filtering search also hide pinned rows. Default: false, a pinned row always shows.</summary>
    public bool FilterPinnedItems
    {
        get => (bool)GetValue(FilterPinnedItemsProperty);
        set => SetValue(FilterPinnedItemsProperty, value);
    }

    // ── FrozenBottomRowCount ──

    /// <summary>Identifies the <see cref="FrozenBottomRowCount"/> bindable property.</summary>
    public static readonly BindableProperty FrozenBottomRowCountProperty = BindableProperty.Create(
        nameof(FrozenBottomRowCount), typeof(int), typeof(KumikoDataGrid), 0,
        propertyChanged: (b, _, n) =>
        {
            var view = (KumikoDataGrid)b;
            view._dataSource.FrozenBottomRowCount = (int)n;
            view.InvalidateSurface();
        });

    /// <summary>
    /// The number of rows at the end of the grid that stay at the bottom when scrolling vertically, above any pinned
    /// ones. It goes by position, like <see cref="FrozenRowCount"/>, and does nothing while grouping.
    /// </summary>
    public int FrozenBottomRowCount
    {
        get => (int)GetValue(FrozenBottomRowCountProperty);
        set => SetValue(FrozenBottomRowCountProperty, value);
    }

    // ── Pin / Unpin ──

    /// <summary>
    /// Pins <paramref name="item"/> to the top or bottom and announces it to the screen reader (see
    /// <see cref="KumikoSource.Pin"/>). The bound <see cref="PinnedTopItems"/> or <see cref="PinnedBottomItems"/> is
    /// updated. Call it from a button column's or a row menu item's command.
    /// </summary>
    /// <param name="item">The item to pin.</param>
    /// <param name="position">The end to pin it to; <see cref="KumikoPinPosition.None"/> unpins it.</param>
    /// <param name="index">Where among the items pinned there, -1 (the default) for the end.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <c>null</c>.</exception>
    public void Pin(object item, KumikoPinPosition position, int index = -1)
    {
        var before = _dataSource.GetPinPosition(item);
        _dataSource.Pin(item, position, index);
        var after = _dataSource.GetPinPosition(item);
        if (after != before && _dataSource.IndexOfRowKey(item) >= 0)
            Announce(KumikoAnnouncements.RowPinned(_dataSource.Strings, after));
        InvalidateSurface();
    }

    /// <summary>Unpins <paramref name="item"/> and announces it to the screen reader (see <see cref="KumikoSource.Unpin"/>).</summary>
    /// <param name="item">The item to unpin.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is <c>null</c>.</exception>
    public void Unpin(object item) => Pin(item, KumikoPinPosition.None);

    /// <summary>
    /// Raised after the pinned items changed, by a call, a bound list or a row drag, or because <c>ItemsSource</c> lost
    /// pinned items. It re-surfaces <see cref="KumikoSource.PinnedItemsChanged"/>.
    /// </summary>
    public event EventHandler<KumikoPinnedItemsChangedEventArgs>? PinnedItemsChanged
    {
        add => _dataSource.PinnedItemsChanged += value;
        remove => _dataSource.PinnedItemsChanged -= value;
    }
}
