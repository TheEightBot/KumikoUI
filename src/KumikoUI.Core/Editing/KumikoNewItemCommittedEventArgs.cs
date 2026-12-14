namespace KumikoUI.Core.Editing;

/// <summary>Event data for <see cref="EditSession.NewItemCommitted"/>: an item was added to the collection.</summary>
public sealed class KumikoNewItemCommittedEventArgs : EventArgs
{
    /// <summary>Initializes the event data.</summary>
    /// <param name="item">The added item.</param>
    /// <param name="sourceIndex">Its index in the bound collection, or -1.</param>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> is null.</exception>
    public KumikoNewItemCommittedEventArgs(object item, int sourceIndex)
    {
        Item = item ?? throw new ArgumentNullException(nameof(item));
        SourceIndex = sourceIndex;
    }

    /// <summary>The added item.</summary>
    public object Item { get; }

    /// <summary>The item's index in the bound collection, or -1 when a handler already removed it again.</summary>
    public int SourceIndex { get; }
}
