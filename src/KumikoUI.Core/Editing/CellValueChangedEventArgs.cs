using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Editing;

/// <summary>
/// Event args for CellValueChanged.
/// </summary>
public sealed class CellValueChangedEventArgs : EventArgs
{
    /// <summary>Zero-based row index of the changed cell.</summary>
    public int RowIndex { get; }

    /// <summary>Zero-based column index of the changed cell.</summary>
    public int ColumnIndex { get; }

    /// <summary>Column definition for the changed cell.</summary>
    public KumikoColumn Column { get; }

    /// <summary>Previous cell value.</summary>
    public object? OldValue { get; }

    /// <summary>New cell value.</summary>
    public object? NewValue { get; }

    /// <summary>
    /// The item whose cell changed, set by the grid. Prefer it to <see cref="RowIndex"/>, which is the row the edit was made
    /// on: the change may have moved the item, and an undone cell may have no row (-1).
    /// </summary>
    public object? DataItem { get; init; }

    /// <summary>Initializes the event data.</summary>
    /// <param name="rowIndex">Zero-based row index of the changed cell.</param>
    /// <param name="columnIndex">Zero-based column index of the changed cell.</param>
    /// <param name="column">Column definition for the changed cell.</param>
    /// <param name="oldValue">Previous cell value.</param>
    /// <param name="newValue">New cell value.</param>
    public CellValueChangedEventArgs(int rowIndex, int columnIndex, KumikoColumn column,
        object? oldValue, object? newValue)
    {
        RowIndex = rowIndex;
        ColumnIndex = columnIndex;
        Column = column;
        OldValue = oldValue;
        NewValue = newValue;
    }
}
