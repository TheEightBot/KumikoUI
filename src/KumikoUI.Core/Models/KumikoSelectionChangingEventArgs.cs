namespace KumikoUI.Core.Models;

/// <summary>
/// The selection change that is about to happen (<see cref="KumikoSelectionModel.SelectionChanging"/>). Set
/// <see cref="Cancel"/> to keep the selection as it is.
/// </summary>
public sealed class KumikoSelectionChangingEventArgs : EventArgs
{
    /// <summary>Creates the args.</summary>
    /// <param name="addedItems">The items that would join the selection.</param>
    /// <param name="removedItems">The items that would leave it.</param>
    /// <param name="reason">What asked for the change.</param>
    /// <exception cref="ArgumentNullException">A list is <c>null</c>.</exception>
    public KumikoSelectionChangingEventArgs(IReadOnlyList<object> addedItems, IReadOnlyList<object> removedItems,
        KumikoSelectionChangeReason reason)
    {
        AddedItems = addedItems ?? throw new ArgumentNullException(nameof(addedItems));
        RemovedItems = removedItems ?? throw new ArgumentNullException(nameof(removedItems));
        Reason = reason;
    }

    /// <summary>
    /// The items that would join the selection. Items <see cref="KumikoSelectionModel.CanSelectItem"/> rejects are
    /// already left out.
    /// </summary>
    public IReadOnlyList<object> AddedItems { get; }

    /// <summary>The items that would leave the selection.</summary>
    public IReadOnlyList<object> RemovedItems { get; }

    /// <summary>What asked for the change.</summary>
    public KumikoSelectionChangeReason Reason { get; }

    /// <summary>
    /// Set <c>true</c> to cancel the whole change: the selection stays as it was and
    /// <see cref="KumikoSelectionModel.SelectionChanged"/> is not raised.
    /// </summary>
    public bool Cancel { get; set; }
}
