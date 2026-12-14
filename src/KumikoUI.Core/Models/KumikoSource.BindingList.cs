using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;

namespace KumikoUI.Core.Models;

// Observing IBindingList.ListChanged (#362, spec #107 section 8.5). DataView and BindingList<T> raise ListChanged
// instead of INotifyCollectionChanged, so without this the grid never hears about their adds, deletes and edits. Each
// ListChanged is mapped onto the existing collection and item handlers; a collection that raises both kinds of event
// is observed through INotifyCollectionChanged only.
public sealed partial class KumikoSource
{
    private static readonly NotifyCollectionChangedEventArgs s_bindingListReset =
        new(NotifyCollectionChangedAction.Reset);

    private IBindingList? _bindingList;
    private int _bindingListCount; // the list's Count after the last ListChanged: tells a real add from a re-raised one

    /// <summary>Observe <paramref name="items"/> through <c>ListChanged</c> when it is an <see cref="IBindingList"/> that does not raise <see cref="INotifyCollectionChanged"/>.</summary>
    private void SubscribeToBindingList(IEnumerable items)
    {
        if (items is not IBindingList list || items is INotifyCollectionChanged) return;
        _bindingList = list;
        _bindingListCount = list.Count;
        list.ListChanged += OnBindingListChanged;
    }

    private void UnsubscribeFromBindingList()
    {
        if (_bindingList == null) return;
        _bindingList.ListChanged -= OnBindingListChanged;
        _bindingList = null;
    }

    /// <summary>Remember the list's size again after the items were re-read outside a <c>ListChanged</c>.</summary>
    private void SyncBindingListCount()
    {
        if (_bindingList != null) _bindingListCount = _bindingList.Count;
    }

    /// <summary>
    /// Maps a <c>ListChanged</c> onto the collection handlers: <see cref="ListChangedType.ItemAdded"/> is an add at
    /// <see cref="ListChangedEventArgs.NewIndex"/> (the incremental path when it applies),
    /// <see cref="ListChangedType.ItemChanged"/> an item change (see <see cref="OnBindingListItemChanged"/>), and
    /// everything else (<see cref="ListChangedType.ItemDeleted"/>, whose removed item is not in the arguments,
    /// <see cref="ListChangedType.ItemMoved"/>, <see cref="ListChangedType.Reset"/> and the schema changes) a reset,
    /// which re-reads and re-tracks every item and rebuilds once. An add that did not grow the list (a
    /// <c>DataView</c> raises <see cref="ListChangedType.ItemAdded"/> again when a row added with <c>AddNew</c> is
    /// committed) is a reset too, so a row is never added twice.
    /// </summary>
    private void OnBindingListChanged(object? sender, ListChangedEventArgs e)
    {
        if (_disposed || _detached || _bindingList is not { } list) return;
        if (IsForeignThreadChange()) return; // rejected (throws) or marshaled to the source's thread (#410)

        int count = list.Count;
        int previous = _bindingListCount;
        _bindingListCount = count;
        int index = e.NewIndex;

        switch (e.ListChangedType)
        {
            case ListChangedType.ItemAdded when count == previous + 1 && (uint)index < (uint)count:
                OnSourceCollectionChanged(list,
                    new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Add, list[index], index));
                return;

            case ListChangedType.ItemChanged when count == previous && (uint)index < (uint)count
                                                  && !_isReordering && !_isRemoving:
                OnBindingListItemChanged(list[index], e.PropertyDescriptor);
                return;

            default:
                if (e.ListChangedType == ListChangedType.Reset) ItemsForgotten?.Invoke(); // (#363)
                OnSourceCollectionChanged(list, s_bindingListReset);
                return;
        }
    }

    /// <summary>
    /// Handles <see cref="ListChangedType.ItemChanged"/> for <paramref name="item"/>. When the item is observed through
    /// its own <see cref="INotifyPropertyChanged.PropertyChanged"/> and the list names the property (a <c>DataView</c>
    /// edit, or <c>BindingList&lt;T&gt;</c> relaying the item's event), the item's own event handles the change, so the
    /// pair costs one update, not two. A change without a property (<c>ResetItem</c>) of an observed item invalidates
    /// the item's cell text and rebuilds only when a sort, filter, search, grouping or summary reads item values,
    /// otherwise it redraws. An item the grid does not observe may be a new instance at that index (a replaced item), so
    /// it is re-read like a reset, unless the list names the property, which is then handled like the item's own
    /// <c>PropertyChanged</c>.
    /// </summary>
    private void OnBindingListItemChanged(object? item, PropertyDescriptor? property)
    {
        if (item is INotifyPropertyChanged inpc && _trackedItems.Contains(inpc))
        {
            if (property != null) return; // the item raises PropertyChanged for it itself

            InvalidateCellText(item, null);
            if (ViewReadsItemValues()) RequestRebuild();
            else NotifyRedraw();
            return;
        }

        if (item != null && property != null && item is not INotifyPropertyChanged)
        {
            OnItemPropertyChanged(item, new PropertyChangedEventArgs(property.Name));
            return;
        }

        OnSourceCollectionChanged(_bindingList, s_bindingListReset);
    }

    /// <summary>
    /// Whether a change of an unknown item property can change the rows or the summaries: a sort, a column filter, the
    /// filter predicate, a row-filtering search, grouping, or any summary.
    /// </summary>
    private bool ViewReadsItemValues()
    {
        if (_filterPredicate != null || _groupDescriptions.Count > 0 || _tableSummaryRows.Count > 0 ||
            _groupSummaryRows.Count > 0 || _captionSummary != null || _pinnedItemSelector != null)
            return true;
        if (_searchFiltersRows && _searchText.Length > 0) return true;
        foreach (var col in _columns)
        {
            if (col.SortDirection != KumikoSortDirection.None || col.ActiveFilter is { IsActive: true })
                return true;
        }
        return false;
    }
}
