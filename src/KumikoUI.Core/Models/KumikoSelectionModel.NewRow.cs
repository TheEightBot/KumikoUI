namespace KumikoUI.Core.Models;

// The new-item row (#348) as the current one. It is not a row of the view, so CurrentCell is invalid meanwhile.
public sealed partial class KumikoSelectionModel
{
    private bool _isNewRowCurrent;

    /// <summary>Whether the keyboard is on the new-item row instead of a cell.</summary>
    internal bool IsNewRowCurrent => _isNewRowCurrent && Source.IsNewRowShown;

    /// <summary>The column of the current cell of the item being added.</summary>
    internal int NewRowColumn { get; set; } = -1;

    /// <summary>
    /// Makes the new-item row current: there is no current cell any more and, except in
    /// <see cref="KumikoSelectionMode.Multiple"/> mode (where moving never changes it), no selection. False when an open
    /// row edit was refused and keeps the current cell.
    /// </summary>
    internal bool MoveToNewRow()
    {
        if (IsNewRowCurrent) return true;
        if (!TrySetCurrentCell(-1, -1)) return false;
        if (Mode != KumikoSelectionMode.Multiple) Clear();
        _isNewRowCurrent = true;
        NewRowColumn = -1;
        return true;
    }

    /// <summary>Moves from the new-item row to a row of the view, as an arrow key moves between rows.</summary>
    internal void LeaveNewRowTo(int row)
    {
        int column = NewRowColumn >= 0 ? NewRowColumn : Math.Max(0, Source.ToColumnIndex(0));
        _isNewRowCurrent = false;
        if (row >= 0 && row < Source.RowCount) MoveTo(row, column, shift: false, Source.RowCount);
    }

    /// <summary>The new-item row is not current any more, and nothing else is (Escape).</summary>
    internal void LeaveNewRow() => _isNewRowCurrent = false;
}
