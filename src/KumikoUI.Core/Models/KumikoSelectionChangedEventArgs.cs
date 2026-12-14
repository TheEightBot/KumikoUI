namespace KumikoUI.Core.Models;

/// <summary>
/// Event arguments raised when items are added to or removed from the grid selection.
/// </summary>
public sealed class KumikoSelectionChangedEventArgs : EventArgs
{
    /// <summary>Creates the args.</summary>
    public KumikoSelectionChangedEventArgs(IReadOnlyList<object> addedItems, IReadOnlyList<object> removedItems,
        IReadOnlyList<int> selectedRows, CellPosition currentCell)
    {
        AddedItems = addedItems;
        RemovedItems = removedItems;
        SelectedRows = selectedRows;
        CurrentCell = currentCell;
    }

    /// <summary>The args of a row selection change the grid made.</summary>
    internal KumikoSelectionChangedEventArgs(IReadOnlyList<object> addedItems, IReadOnlyList<object> removedItems,
        IReadOnlyList<int> selectedRows, CellPosition currentCell, KumikoSelectionChangeReason reason)
        : this(addedItems, removedItems, selectedRows, currentCell)
    {
        Reason = reason;
    }

    /// <summary>The args of a cell selection change.</summary>
    internal KumikoSelectionChangedEventArgs(IReadOnlyList<object> addedItems, IReadOnlyList<object> removedItems,
        IReadOnlyList<int> selectedRows, CellPosition currentCell, KumikoSelectionChangeReason reason, KumikoSelectionUnit unit,
        KumikoCellSelection cellSelection)
        : this(addedItems, removedItems, selectedRows, currentCell, reason)
    {
        Unit = unit;
        CellSelection = cellSelection;
    }

    /// <summary>
    /// What changed the selection: what <see cref="KumikoSelectionChangingEventArgs.Reason"/> gave, or
    /// <see cref="KumikoSelectionChangeReason.ViewChanged"/> for a change that follows the rows or columns.
    /// </summary>
    public KumikoSelectionChangeReason Reason { get; }

    /// <summary>What the grid selects: rows, or ranges of cells.</summary>
    public KumikoSelectionUnit Unit { get; }

    /// <summary>The selected cells after the change; empty with <see cref="KumikoSelectionUnit.Row"/>.</summary>
    public KumikoCellSelection CellSelection { get; } = KumikoCellSelection.Empty;

    /// <summary>
    /// The items that joined the selection. With a cell unit: the items of the rows that became fully selected, worked
    /// out when the list is first read.
    /// </summary>
    public IReadOnlyList<object> AddedItems { get; }

    /// <summary>The items that left the selection (deselected, or no longer visible); with a cell unit, whose
    /// rows are no longer fully selected.</summary>
    public IReadOnlyList<object> RemovedItems { get; }

    /// <summary>The visible rows of all selected items after the change, in ascending order.</summary>
    public IReadOnlyList<int> SelectedRows { get; }

    /// <summary>The current cell after the change.</summary>
    public CellPosition CurrentCell { get; }
}
