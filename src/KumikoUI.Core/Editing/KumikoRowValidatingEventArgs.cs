using KumikoUI.Core.Models;

namespace KumikoUI.Core.Editing;

/// <summary>
/// Data for <see cref="EditSession.RowValidating"/>: a row edit is about to commit. The item already holds the new
/// values, so a rule over several of them reads the item.
/// </summary>
public sealed class KumikoRowValidatingEventArgs : EventArgs
{
    /// <summary>Creates the event data.</summary>
    /// <param name="dataItem">The row's item.</param>
    /// <param name="rowIndex">The item's visible row, or -1 when it has none.</param>
    /// <param name="pendingChanges">The changed cells, in the order they were first changed.</param>
    /// <exception cref="ArgumentNullException"><paramref name="dataItem"/> or <paramref name="pendingChanges"/> is null.</exception>
    public KumikoRowValidatingEventArgs(object dataItem, int rowIndex, IReadOnlyList<KumikoCellChange> pendingChanges)
    {
        ArgumentNullException.ThrowIfNull(dataItem);
        ArgumentNullException.ThrowIfNull(pendingChanges);
        DataItem = dataItem;
        RowIndex = rowIndex;
        PendingChanges = pendingChanges;
    }

    /// <summary>The row's item, with the new values in place.</summary>
    public object DataItem { get; }

    /// <summary>The item's visible row, or -1 when it has none (hidden by a filter, or a new record not added yet).</summary>
    public int RowIndex { get; }

    /// <summary>
    /// The changed cells, one entry per column in the order they were first changed: the value before the row edit and
    /// the value now. A cell changed back to its first value is left out.
    /// </summary>
    public IReadOnlyList<KumikoCellChange> PendingChanges { get; }

    /// <summary>
    /// The verdict: an error (<see cref="CellValidationResult.Error"/>) keeps the row in edit and shows its message, a
    /// warning is shown once and accepted by the next commit, null (the default) or a valid result commits.
    /// </summary>
    public CellValidationResult? Result { get; set; }

    /// <summary>
    /// The column to show the message at; the current cell moves there. Null shows it at the last changed cell.
    /// </summary>
    public KumikoColumn? ErrorColumn { get; set; }
}
