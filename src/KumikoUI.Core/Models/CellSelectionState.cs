namespace KumikoUI.Core.Models;

/// <summary>The rows from <paramref name="Top"/> to <paramref name="Bottom"/>, both included.</summary>
internal readonly record struct RowInterval(int Top, int Bottom);

/// <summary>
/// The rows and columns a set of cell ranges was resolved against: the row keys of the view, the rows that can be
/// selected, and the display columns. Immutable and shared by every selection state of the same view, so a state stays
/// readable after the view moved on.
/// </summary>
internal sealed class CellSelectionView
{
    // Selectable rows before each row; null when every row is selectable (no group rows, no CanSelectItem).
    private readonly int[]? _selectableBefore;

    /// <param name="rowKeys">The key of every visible row.</param>
    /// <param name="selectableBefore">The selectable rows before each row, or null when every row is selectable.</param>
    /// <param name="columns">The display columns.</param>
    /// <param name="knowsRows">Whether <paramref name="selectableBefore"/> was worked out.</param>
    /// <param name="hasRule">Whether <see cref="KumikoSelectionModel.CanSelectItem"/> took part in it.</param>
    public CellSelectionView(object?[] rowKeys, int[]? selectableBefore, IReadOnlyList<KumikoColumn> columns, bool knowsRows,
        bool hasRule)
    {
        RowKeys = rowKeys;
        _selectableBefore = selectableBefore;
        Columns = columns;
        KnowsRows = knowsRows;
        HasRule = hasRule;

        CellColumnBits = new ulong[CellColumnSet.WordsFor(columns.Count)];
        for (int i = 0; i < columns.Count; i++)
        {
            if (!columns[i].IsChrome) CellColumnSet.SetRange(CellColumnBits, i, i);
        }
        CellColumns = new CellColumnSet(CellColumnBits);
    }

    /// <summary>The same rows with other columns.</summary>
    public CellSelectionView(CellSelectionView rows, IReadOnlyList<KumikoColumn> columns)
        : this(rows.RowKeys, rows._selectableBefore, columns, rows.KnowsRows, rows.HasRule)
    {
        (_virtual, _virtualCount) = (rows._virtual, rows._virtualCount);
    }

    /// <summary>
    /// The rows of a virtual source (#360). They have no keys, and which of them are loaded changes: the loaded ones are
    /// the selectable ones at every moment, and no question here loads another or steps through the rest.
    /// </summary>
    public CellSelectionView(object?[] rowKeys, KumikoSelectionModel model, IReadOnlyList<KumikoColumn> columns)
        : this(rowKeys, null, columns, knowsRows: true, hasRule: model.CanSelectItem != null)
    {
        (_virtual, _virtualCount) = (model, model.Source.RowCount);
    }

    private readonly KumikoSelectionModel? _virtual;
    private readonly int _virtualCount;

    /// <summary>The key of every row, and the identity of the view; empty with a virtual source.</summary>
    public object?[] RowKeys { get; }

    /// <summary>The item of a row that <see cref="IsSelectable"/>.</summary>
    public object ItemAt(int row) => _virtual != null ? _virtual.Source.GetItem(row) : RowKeys[row]!;
    public IReadOnlyList<KumikoColumn> Columns { get; }

    /// <summary>Whether the selectable rows were worked out: not needed, and left out, while nothing is selected.</summary>
    public bool KnowsRows { get; }
    public bool HasRule { get; }

    /// <summary>The columns that hold cells to select: every display column but a selection column.</summary>
    public CellColumnSet CellColumns { get; }
    public ulong[] CellColumnBits { get; }

    public int RowCount => _virtual != null ? _virtualCount : RowKeys.Length;

    /// <summary>Whether the same rows can be selected; only for two views of the same rows.</summary>
    public bool HasSameSelectableRows(CellSelectionView other) =>
        ReferenceEquals(_selectableBefore, other._selectableBefore) ||
        (_selectableBefore != null && other._selectableBefore != null &&
         _selectableBefore.AsSpan().SequenceEqual(other._selectableBefore));

    public bool IsSelectable(int row) =>
        _virtual != null ? row >= 0 && row < _virtualCount && _virtual.IsSelectableRow(row) :
        row >= 0 && row < RowKeys.Length &&
        (_selectableBefore == null ? RowKeys[row] != null : _selectableBefore[row + 1] > _selectableBefore[row]);

    /// <summary>The number of selectable rows from <paramref name="top"/> to <paramref name="bottom"/>.</summary>
    public int CountSelectable(int top, int bottom)
    {
        if (_virtual == null) return _selectableBefore == null ? bottom - top + 1 : _selectableBefore[bottom + 1] - _selectableBefore[top];
        int count = 0;
        for (int row = NextSelectable(top, bottom); row >= 0; row = NextSelectable(row + 1, bottom)) count++;
        return count;
    }

    /// <summary>The first selectable row at or after <paramref name="row"/>, up to <paramref name="last"/>, or -1.</summary>
    public int NextSelectable(int row, int last)
    {
        for (; row <= last; row++)
        {
            if (_virtual != null && (row = _virtual.Source.NextLoadedRow(row)) > last) return -1; // past whole pages at once
            if (IsSelectable(row)) return row;
        }
        return -1;
    }
}

/// <summary>
/// One immutable state of the cell selection: the ranges in selection order (the last is the active one), and, worked
/// out on first use, the same selection as disjoint bands of rows that are selected alike. The bands answer every
/// question in O(log bands), without double-counting where ranges overlap.
/// </summary>
internal sealed class CellSelectionState
{
    private readonly record struct Band(int Top, int Bottom, CellColumnSet Columns);

    private readonly KumikoCellRange[] _ranges;
    private Band[]? _bands;
    private RowInterval[]? _fullRows;
    private long _cellCount;
    private int _fullRowCount;

    /// <param name="ranges">The resolved ranges: whole axes have the extent of <paramref name="view"/>.</param>
    /// <param name="view">The rows and columns the ranges refer to.</param>
    public CellSelectionState(KumikoCellRange[] ranges, CellSelectionView view)
    {
        _ranges = ranges;
        View = view;
    }

    public CellSelectionView View { get; }
    public KumikoCellRange[] Ranges => _ranges;

    /// <summary>The selectable cells that are selected, each counted once.</summary>
    public long CellCount { get { Index(); return _cellCount; } }

    /// <summary>The rows with every cell selected, as disjoint intervals; unselectable rows may lie inside.</summary>
    public RowInterval[] FullRows { get { Index(); return _fullRows!; } }

    /// <summary>The number of selectable rows with every cell selected.</summary>
    public int FullRowCount { get { Index(); return _fullRowCount; } }

    /// <summary>The columns selected in every row that has a selected cell, or null when the rows differ (or there are none).</summary>
    public CellColumnSet? CommonColumns
    {
        get
        {
            CellColumnSet? common = null;
            foreach (var band in Index())
            {
                if (View.CountSelectable(band.Top, band.Bottom) == 0) continue;
                if (common != null && !common.SameAs(band.Columns)) return null;
                common = band.Columns;
            }
            return common;
        }
    }

    /// <summary>The selected columns of <paramref name="row"/>, or null when none of its cells is selected.</summary>
    public CellColumnSet? ColumnsOf(int row)
    {
        if (_ranges.Length == 0) return null;
        var bands = Index();
        int low = 0, high = bands.Length - 1;
        while (low <= high)
        {
            int mid = (low + high) >>> 1;
            if (bands[mid].Bottom < row) low = mid + 1;
            else if (bands[mid].Top > row) high = mid - 1;
            else return View.IsSelectable(row) ? bands[mid].Columns : null;
        }
        return null;
    }

    public bool Contains(int row, int displayColumn) => ColumnsOf(row)?.Contains(displayColumn) == true;

    public bool IsFullRow(int row) => ColumnsOf(row)?.Count == View.CellColumns.Count;

    /// <summary>The selectable rows with at least one selected cell, ascending, with their columns.</summary>
    public IEnumerable<(int Row, CellColumnSet Columns)> Rows()
    {
        foreach (var band in Index())
        {
            for (int row = View.NextSelectable(band.Top, band.Bottom); row >= 0; row = View.NextSelectable(row + 1, band.Bottom))
                yield return (row, band.Columns);
        }
    }

    /// <summary>The selectable rows with every cell selected, ascending.</summary>
    public IEnumerable<int> FullRowIndices()
    {
        foreach (var interval in FullRows)
        {
            for (int row = View.NextSelectable(interval.Top, interval.Bottom); row >= 0;
                 row = View.NextSelectable(row + 1, interval.Bottom))
                yield return row;
        }
    }

    /// <summary>Works out the bands: a sweep over the rows where a range starts or ends.</summary>
    private Band[] Index()
    {
        if (_bands != null) return _bands;

        var bands = new List<Band>();
        int words = View.CellColumnBits.Length;
        if (_ranges.Length > 0 && View.RowCount > 0 && words > 0)
        {
            var order = Enumerable.Range(0, _ranges.Length).ToArray();
            Array.Sort(order, (a, b) => _ranges[a].TopRow.CompareTo(_ranges[b].TopRow));

            var union = new ulong[words];
            var active = new List<KumikoCellRange>(); // the ranges that cover `row`
            CellColumnSet? single = null;             // the set of the last band, shared while bands are alike
            int next = 0, row = 0;
            while (next < order.Length || active.Count > 0)
            {
                if (active.Count == 0) row = _ranges[order[next]].TopRow;
                while (next < order.Length && _ranges[order[next]].TopRow <= row) active.Add(_ranges[order[next++]]);

                int end = next < order.Length ? _ranges[order[next]].TopRow - 1 : int.MaxValue;
                Array.Clear(union);
                foreach (var range in active)
                {
                    end = Math.Min(end, range.BottomRow);
                    CellColumnSet.SetRange(union, range.FirstDisplayColumn, range.LastDisplayColumn);
                }
                for (int i = 0; i < words; i++) union[i] &= View.CellColumnBits[i];

                var columns = single != null && single.SameAs(union) ? single
                    : View.CellColumns.SameAs(union) ? View.CellColumns
                    : new CellColumnSet((ulong[])union.Clone());
                single = columns;
                if (columns.Count > 0)
                {
                    if (bands.Count > 0 && bands[^1].Bottom == row - 1 && ReferenceEquals(bands[^1].Columns, columns))
                        bands[^1] = bands[^1] with { Bottom = end };
                    else
                        bands.Add(new Band(row, end, columns));
                }

                row = end + 1;
                active.RemoveAll(range => range.BottomRow < row);
            }
        }

        var full = new List<RowInterval>();
        foreach (var band in bands)
        {
            int rows = View.CountSelectable(band.Top, band.Bottom);
            _cellCount += (long)rows * band.Columns.Count;
            if (band.Columns.Count != View.CellColumns.Count) continue;
            _fullRowCount += rows;
            full.Add(new RowInterval(band.Top, band.Bottom));
        }
        _fullRows = full.ToArray();
        return _bands = bands.ToArray();
    }
}
