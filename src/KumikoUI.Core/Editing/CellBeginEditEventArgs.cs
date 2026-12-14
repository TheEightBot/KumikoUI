using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Editing;

/// <summary>
/// Event args for CellBeginEdit. Set Cancel=true to prevent editing.
/// </summary>
public sealed class CellBeginEditEventArgs : EventArgs
{
    /// <summary>Zero-based row index of the cell.</summary>
    public int RowIndex { get; }

    /// <summary>Zero-based column index of the cell.</summary>
    public int ColumnIndex { get; }

    /// <summary>Column definition for the cell.</summary>
    public KumikoColumn Column { get; }

    /// <summary>Current value of the cell before editing.</summary>
    public object? CellValue { get; }

    /// <summary>The row's data item. Null only for arguments created without one; the grid always sets it.</summary>
    public object? DataItem { get; }

    /// <summary>Set to true to cancel the edit operation.</summary>
    public bool Cancel { get; set; }

    /// <summary>Initializes the event data.</summary>
    /// <param name="rowIndex">Zero-based row index of the cell.</param>
    /// <param name="columnIndex">Zero-based column index of the cell.</param>
    /// <param name="column">Column definition for the cell.</param>
    /// <param name="value">Current value of the cell before editing.</param>
    public CellBeginEditEventArgs(int rowIndex, int columnIndex, KumikoColumn column, object? value)
    {
        RowIndex = rowIndex;
        ColumnIndex = columnIndex;
        Column = column;
        CellValue = value;
    }

    /// <summary>Initializes the event data with the row's item.</summary>
    /// <param name="rowIndex">Zero-based row index of the cell.</param>
    /// <param name="columnIndex">Zero-based column index of the cell.</param>
    /// <param name="column">Column definition for the cell.</param>
    /// <param name="value">Current value of the cell before editing.</param>
    /// <param name="dataItem">The row's data item.</param>
    public CellBeginEditEventArgs(int rowIndex, int columnIndex, KumikoColumn column, object? value, object? dataItem)
        : this(rowIndex, columnIndex, column, value) => DataItem = dataItem;
}
