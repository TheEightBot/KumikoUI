using KumikoUI.Core.Models;

namespace KumikoUI.Core.Editing;

/// <summary>
/// Event data for <see cref="EditSession.EditFormRequested"/>: an edit trigger fired on a cell while
/// <see cref="EditSession.EditMode"/> is <see cref="KumikoEditMode.Form"/>, so the host opens the form for the row's
/// item instead of a cell editor (#364).
/// </summary>
public sealed class KumikoEditFormRequestedEventArgs : EventArgs
{
    /// <summary>Initializes the event data.</summary>
    /// <param name="rowIndex">The view row the trigger fired on, or -1 for the new-item row.</param>
    /// <param name="columnIndex">The index of the cell's column in <see cref="KumikoSource.Columns"/>.</param>
    /// <param name="column">The cell's column.</param>
    /// <param name="dataItem">The row's data item.</param>
    /// <param name="dataSource">The source the row belongs to.</param>
    public KumikoEditFormRequestedEventArgs(int rowIndex, int columnIndex, KumikoColumn column, object dataItem, KumikoSource dataSource)
    {
        RowIndex = rowIndex;
        ColumnIndex = columnIndex;
        Column = column ?? throw new ArgumentNullException(nameof(column));
        DataItem = dataItem ?? throw new ArgumentNullException(nameof(dataItem));
        DataSource = dataSource ?? throw new ArgumentNullException(nameof(dataSource));
    }

    /// <summary>The view row the trigger fired on, or -1 for the new-item row (<see cref="IsNewItem"/>).</summary>
    public int RowIndex { get; }

    /// <summary>The index of the cell's column in <see cref="KumikoSource.Columns"/>.</summary>
    public int ColumnIndex { get; }

    /// <summary>The cell's column: a host may focus its field first.</summary>
    public KumikoColumn Column { get; }

    /// <summary>The row's data item, the one the form edits.</summary>
    public object DataItem { get; }

    /// <summary>
    /// Whether <see cref="DataItem"/> is a new record from the new-item row (<see cref="KumikoSource.NewRowPosition"/>): create
    /// the form with <c>isNewItem</c>, which adds it when it saves.
    /// </summary>
    public bool IsNewItem { get; init; }

    /// <summary>The source the row belongs to.</summary>
    public KumikoSource DataSource { get; }
}
