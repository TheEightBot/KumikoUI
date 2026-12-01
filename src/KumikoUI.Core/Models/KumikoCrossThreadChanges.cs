namespace KumikoUI.Core.Models;

/// <summary>
/// What a <see cref="KumikoSource"/> does with a collection change or an item <c>PropertyChanged</c> raised on a
/// thread other than its own (the UI thread). See <see cref="KumikoSource.CrossThreadChanges"/>.
/// </summary>
public enum KumikoCrossThreadChanges
{
    /// <summary>
    /// The default: the change throws an <see cref="InvalidOperationException"/> to the code that made it, and the
    /// source re-reads the collection on its own thread. The app posts its changes to the UI thread itself.
    /// </summary>
    Reject,

    /// <summary>
    /// The change is accepted where it was raised and applied on the source's thread, at most once per
    /// <see cref="KumikoSource.CrossThreadUpdateInterval"/>: however many changes arrive in the interval, the source
    /// re-reads the collection once and rebuilds the view once. Between those updates the grid reads only its own
    /// copy of the items, never the collection being changed. Hold <see cref="KumikoSource.CollectionSyncRoot"/>
    /// while changing a collection that is not thread-safe.
    /// </summary>
    Marshal,
}
