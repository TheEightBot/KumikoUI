using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

/// <summary>Which cells a block of text goes to (#350): the rules spreadsheets follow.</summary>
internal sealed class PastePlan
{
    private readonly CellSelectionState? _fill;
    private readonly int _firstColumn;
    private readonly List<(KumikoColumn Column, int Display)> _columns = new();

    private PastePlan(CellSelectionState? fill, int firstColumn)
    {
        _fill = fill;
        _firstColumn = firstColumn;
    }

    /// <summary>The visible rows that are written, ascending. Empty for a value that fills every selected range.</summary>
    public List<int> Rows { get; } = new();

    public int ClippedRows { get; private set; }
    public int ClippedColumns { get; private set; }

    /// <summary>Why nothing can be pasted, or null.</summary>
    public string? RefusedBecause { get; private set; }

    /// <summary>Whether the pasted cells become the selection: the block did not take the selection's own shape.</summary>
    public bool SelectsResult { get; private set; }

    public static PastePlan Create(string[][] block, KumikoSelectionModel selection, KumikoSource source)
    {
        int height = block.Length, width = block.Max(row => row.Length);
        bool single = height == 1 && width == 1;
        var cell = selection.CurrentCell;

        if (selection.SelectsCells && selection.CellSelection is { IsEmpty: false, State: { } state })
        {
            if (single)
            {
                return new PastePlan(state, 0)
                {
                    RefusedBecause = state.CellCount > CellChangeBatch.MaxCells ? source.Strings.TooManyCells : null,
                };
            }
            if (state.Ranges.Length > 1) return new PastePlan(null, 0) { RefusedBecause = source.Strings.PasteSeveralRanges };

            // One range has the same columns in every row
            var columns = state.CommonColumns!;
            int rowCount = (int)(state.CellCount / columns.Count);
            int top = state.Rows().First().Row;
            // A block goes to rows in a row: over rows that are still to be loaded (#360) it ends at the first of them
            bool allThere = !source.IsVirtualActive || rowCount == state.Ranges[0].RowCount;
            if (!allThere) top = state.Ranges[0].TopRow;
            if (allThere && rowCount % height == 0 && columns.Count % width == 0)
            {
                var tiled = new PastePlan(null, state.Ranges[0].FirstDisplayColumn);
                if (state.CellCount > CellChangeBatch.MaxCells) tiled.RefusedBecause = source.Strings.TooManyCells;
                else tiled.Rows.AddRange(state.Rows().Select(row => row.Row));
                tiled.TakeColumns(columns.Count, source);
                return tiled;
            }
            return FromCorner(top, state.Ranges[0].FirstDisplayColumn);
        }

        int display = DisplayIndexOf(cell.Column, source);
        if (display < 0) return new PastePlan(null, 0);
        if (single && !selection.SelectsCells && selection.SelectedRows.Contains(cell.Row))
        {
            var rows = new PastePlan(null, display);
            rows.Rows.AddRange(selection.SelectedRows.Order());
            rows.TakeColumns(1, source);
            return rows;
        }
        return FromCorner(cell.Row, display);

        PastePlan FromCorner(int top, int left)
        {
            var plan = new PastePlan(null, left)
            {
                SelectsResult = selection.SelectsCells && selection.Mode is KumikoSelectionMode.Extended or KumikoSelectionMode.Multiple,
            };
            for (int row = top; row < source.RowCount && plan.Rows.Count < height; row++)
            {
                if (!source.IsRowLoaded(row)) break;
                if (!source.IsNonDataRow(row) && (row == top || selection.IsSelectable(source.GetItem(row)))) plan.Rows.Add(row);
            }
            plan.ClippedRows = height - plan.Rows.Count;
            plan.TakeColumns(width, source);
            plan.ClippedColumns = width - plan._columns.Count;
            if ((long)plan.Rows.Count * plan._columns.Count > CellChangeBatch.MaxCells) plan.RefusedBecause = source.Strings.TooManyCells;
            return plan;
        }
    }

    /// <summary>Adds the target cells to the batch, repeating the block where the target is larger.</summary>
    public void Fill(CellChangeBatch batch, string[][] block, KumikoSource source)
    {
        var indexes = new Dictionary<KumikoColumn, int>();
        for (int i = 0; i < source.Columns.Count; i++) indexes[source.Columns[i]] = i;

        if (_fill != null)
        {
            string value = block[0][0];
            foreach (var (row, columns) in _fill.Rows())
            {
                foreach (int display in columns.ToArray())
                {
                    var column = _fill.View.Columns[display];
                    batch.Add(row, indexes[column], column, value, value);
                }
            }
            return;
        }

        int width = block.Max(row => row.Length);
        for (int r = 0; r < Rows.Count; r++)
        {
            string[] values = block[r % block.Length];
            for (int c = 0; c < _columns.Count; c++)
            {
                if (c % width >= values.Length) continue; // a shorter line leaves the cells it has no value for
                string value = values[c % width];
                batch.Add(Rows[r], indexes[_columns[c].Column], _columns[c].Column, value, value);
            }
        }
    }

    /// <summary>The ranges the pasted cells cover now that their items are on <paramref name="rows"/>.</summary>
    public IEnumerable<KumikoCellRange> ResultRanges(List<int> rows)
    {
        if (_columns.Count == 0) yield break;
        int first = _columns[0].Display, last = _columns[^1].Display;
        if (ReferenceEquals(rows, Rows))
        {
            yield return new KumikoCellRange(rows[0], rows[^1], first, last); // group rows in between hold no cells
            yield break;
        }

        var sorted = rows.Where(row => row >= 0).Order().ToArray();
        for (int start = 0, i = 1; i <= sorted.Length; i++)
        {
            if (i < sorted.Length && sorted[i] == sorted[i - 1] + 1) continue;
            yield return new KumikoCellRange(sorted[start], sorted[i - 1], first, last);
            start = i;
        }
    }

    /// <summary>Takes columns as displayed from the first one on; a selection column holds no cells.</summary>
    private void TakeColumns(int count, KumikoSource source)
    {
        var display = source.DisplayColumns;
        for (int i = _firstColumn; i < display.Count && _columns.Count < count; i++)
        {
            if (!display[i].IsChrome) _columns.Add((display[i], i));
        }
    }

    private static int DisplayIndexOf(int columnIndex, KumikoSource source)
    {
        if (columnIndex < 0 || columnIndex >= source.Columns.Count) return -1;
        var column = source.Columns[columnIndex];
        for (int i = 0; i < source.DisplayColumns.Count; i++)
        {
            if (ReferenceEquals(source.DisplayColumns[i], column)) return i;
        }
        return -1;
    }
}
