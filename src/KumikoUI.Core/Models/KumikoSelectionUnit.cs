namespace KumikoUI.Core.Models;

/// <summary>What a click, a key or a programmatic call selects (<see cref="KumikoSelectionModel.Unit"/>).</summary>
public enum KumikoSelectionUnit
{
    /// <summary>Whole rows, tracked by item. The default.</summary>
    Row,

    /// <summary>
    /// Rectangular ranges of cells. The gestures for whole rows and whole columns select all the cells of the row or
    /// the column.
    /// </summary>
    Cell,

    /// <summary>
    /// Cells, plus row gestures: a click on the row drag handle strip selects, extends and toggles whole rows, Space
    /// toggles the current row, and fully selected rows are drawn like a row selection, over the full width.
    /// </summary>
    RowOrCell,
}
