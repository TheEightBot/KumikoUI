namespace KumikoUI.Core.Models;

/// <summary>Rows times columns: the cells of a selection that can be written as a table (#336).</summary>
/// <param name="Rows">The selectable visible rows, ascending.</param>
/// <param name="RowCount">How many there are.</param>
/// <param name="Columns">The columns in display order, without the selection column.</param>
internal sealed record CellBlock(IEnumerable<int> Rows, int RowCount, IReadOnlyList<KumikoColumn> Columns)
{
    public long CellCount => (long)RowCount * Columns.Count;

    /// <summary>
    /// What a copy of the selected cells takes: all of them when every selected row has the same columns selected (one
    /// range, ranges over the same columns, ranges over the same rows), otherwise the active range. Null when that has
    /// no cells.
    /// </summary>
    public static CellBlock? ToCopy(KumikoSelectionModel selection)
    {
        if (selection.CellSelection.State is not { Ranges.Length: > 0 } state) return null;
        var columns = state.CommonColumns;
        if (columns == null)
        {
            state = new CellSelectionState(new[] { state.Ranges[^1] }, state.View);
            columns = state.CommonColumns;
        }
        if (columns is not { Count: > 0 } || state.CellCount == 0) return null;

        return new CellBlock(state.Rows().Select(row => row.Row), (int)(state.CellCount / columns.Count),
            Array.ConvertAll(columns.ToArray(), display => state.View.Columns[display]));
    }
}
