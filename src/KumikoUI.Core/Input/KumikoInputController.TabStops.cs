using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

// Tab stops when a per-cell rule locks cells (#358): they differ from row to row.
public sealed partial class KumikoInputController
{
    // How many data rows one Tab looks through for an editable cell: about a tall viewport. A grid with 100,000 locked
    // rows must not be scanned, or scrolled through, by one key press.
    private const int MaxLockedRowsPerTab = 50;

    /// <summary>
    /// The next tab stop that <see cref="Editing.EditSession.CellReadOnlyResolver"/> does not lock: in the rest of
    /// <paramref name="from"/>'s row, then in the rows after it (before it, backwards). When the next
    /// <see cref="MaxLockedRowsPerTab"/> data rows have none, it is the first (last) tab stop column of the next data
    /// row, locked as it is, so Tab still moves on and the search stays short.
    /// </summary>
    private CellPosition FindNextUnlockedTabStop(CellPosition from, KumikoSource dataSource, int direction, int edgeColumn)
    {
        int totalRows = dataSource.RowCount;
        int row = from.Row;
        if (row >= 0 && row < totalRows && !dataSource.IsNonDataRow(row))
        {
            int inRow = FirstUnlockedTabStop(row, from.Column, dataSource, direction);
            if (inRow >= 0) return new CellPosition(row, inRow);
        }

        int nextDataRow = -1;
        int searched = 0;
        for (row += direction; row >= 0 && row < totalRows; row += direction)
        {
            if (!dataSource.IsRowLoaded(row)) return new CellPosition(row, edgeColumn); // nothing to ask the rule about yet (#360)
            if (dataSource.IsNonDataRow(row)) continue;
            if (nextDataRow < 0) nextDataRow = row;
            if (searched++ == MaxLockedRowsPerTab) return new CellPosition(nextDataRow, edgeColumn);
            int column = FirstUnlockedTabStop(row, -1, dataSource, direction);
            if (column >= 0) return new CellPosition(row, column);
        }
        return CellPosition.Invalid; // the rest of the rows are locked: focus moves on, as past the last tab stop
    }

    /// <summary>
    /// The index of the first unlocked tab stop column of a data row in <paramref name="direction"/>, in on-screen order,
    /// past <paramref name="fromColumn"/> when it is not negative; -1 when there is none.
    /// </summary>
    private int FirstUnlockedTabStop(int row, int fromColumn, KumikoSource dataSource, int direction)
    {
        var item = dataSource.GetItem(row);
        var columns = dataSource.DisplayColumns;
        int fromDisplay = fromColumn >= 0 ? dataSource.ToDisplayIndex(fromColumn) : -1;
        for (int d = direction > 0 ? 0 : columns.Count - 1; d >= 0 && d < columns.Count; d += direction)
        {
            int c = dataSource.ToColumnIndex(d);
            if (fromColumn >= 0)
            {
                // A current cell on a hidden column has no display position: its Columns index stands in for it
                int distance = fromDisplay >= 0 ? d - fromDisplay : c - fromColumn;
                if (distance * direction <= 0) continue;
            }
            if (IsTabStop(columns[d], GridReadOnly) && !_editSession!.IsLockedByResolver(item, columns[d])) return c;
        }
        return -1;
    }
}
