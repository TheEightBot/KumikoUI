namespace KumikoUI.Core.Models;

// Moving a column to another pane (#381).
public partial class KumikoSource
{
    /// <summary>
    /// Sets <see cref="KumikoColumn.FreezeMode"/> and places the column next to the pane it comes from: frozen on the left
    /// it becomes the last left-frozen column, frozen on the right the first right-frozen one, and unfrozen the first or
    /// last scrolling column, beside the pane it left. Setting <see cref="KumikoColumn.FreezeMode"/> alone keeps the
    /// column's place in <see cref="Columns"/>, which can put it in the middle of the pane. The column moves in
    /// <see cref="Columns"/> only when its place there would order the pane differently, and the whole change raises one
    /// <see cref="ColumnsChanged"/> and repaints once. Does nothing when the column has that mode already.
    /// </summary>
    /// <param name="column">One of <see cref="Columns"/>.</param>
    /// <param name="mode">The pane to put it in.</param>
    /// <exception cref="ArgumentNullException"><paramref name="column"/> is null.</exception>
    /// <exception cref="ArgumentException">The column is not one of <see cref="Columns"/>.</exception>
    public void SetColumnFreezeMode(KumikoColumn column, ColumnFreezeMode mode)
    {
        ArgumentNullException.ThrowIfNull(column);
        VerifyAccess();
        int from = IndexOfColumnReference(column);
        if (from < 0) throw new ArgumentException("The column is not one of this source's columns.", nameof(column));
        if (column.FreezeMode == mode) return;

        // The end of the new pane nearest to the column's old one
        bool atEnd = mode == ColumnFreezeMode.Left || (mode == ColumnFreezeMode.None && column.FreezeMode == ColumnFreezeMode.Right);
        int to = from;
        for (int i = 0; i < _columns.Count; i++)
        {
            if (_columns[i].FreezeMode != mode) continue;
            if (atEnd) to = Math.Max(to, i); // after every column of the pane
            else to = Math.Min(to, i);       // before every column of the pane
        }

        BeginUpdate();
        try
        {
            column.FreezeMode = mode;
            if (to != from) ReorderColumn(from, to);
        }
        finally
        {
            EndUpdate();
        }
    }
}
