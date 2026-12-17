namespace KumikoUI.Core.Editing;

/// <summary>Event data for <see cref="EditSession.NewItemCommitted"/>: an item was added to the collection.</summary>
public sealed class KumikoNewItemCommittedEventArgs : EventArgs
{
    /// <summary>Initializes the event data.</summary>
    /// <param name="dataItem">The added item.</param>
    /// <param name="sourceIndex">Its index in the bound collection, or -1.</param>
    /// <exception cref="ArgumentNullException"><paramref name="dataItem"/> is null.</exception>
    public KumikoNewItemCommittedEventArgs(object dataItem, int sourceIndex)
    {
        DataItem = dataItem ?? throw new ArgumentNullException(nameof(dataItem));
        SourceIndex = sourceIndex;
    }

    /// <summary>The added item.</summary>
    public object DataItem { get; }

    /// <summary>The item's index in the bound collection, or -1 when a handler already removed it again.</summary>
    public int SourceIndex { get; }
}
