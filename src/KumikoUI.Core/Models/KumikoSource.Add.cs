using System.ComponentModel;

namespace KumikoUI.Core.Models;

// Adding an item to the bound collection, for the edit form's new records (#364).
public sealed partial class KumikoSource
{
    /// <summary>
    /// Appends <paramref name="item"/> to the bound collection (the grid's <c>ItemsSource</c>) and brings the view up to
    /// date. Returns false, changing nothing, when the items source is not a writable, resizable
    /// <see cref="System.Collections.IList"/> (a copy the grid made of an <see cref="System.Collections.IEnumerable"/>, a
    /// read-only list, an array) or the collection refuses the item.
    /// </summary>
    /// <param name="item">The new item.</param>
    /// <returns>Whether the item is now in the collection.</returns>
    internal bool TryAddItem(object item)
    {
        ArgumentNullException.ThrowIfNull(item);
        VerifyAccess();
        if (_sourceItemsAreCopy || _sourceItems.IsReadOnly || _sourceItems.IsFixedSize) return false;

        try
        {
            using (LockCollection()) // CollectionSyncRoot, while another thread may change the collection (#410)
                _sourceItems.Add(item);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidCastException or NotSupportedException)
        {
            return false; // a typed list that does not take this item
        }

        // An observable collection raised its own change, which tracked the item and updated the view
        if (_observableCollection == null)
        {
            ContentVersion++;
            _collectionVersion++;
            if (!_view.ItemsAreCopy) _view.SourceIndexByItem = null;
            if (item is INotifyPropertyChanged inpc) TrackItem(inpc);
            RequestRebuild();
        }
        return true;
    }
}
