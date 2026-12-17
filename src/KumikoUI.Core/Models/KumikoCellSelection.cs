namespace KumikoUI.Core.Models;

/// <summary>
/// The selected cells at one moment: an immutable snapshot that costs as much as its ranges, not as the cells in them.
/// Read it from <see cref="KumikoSelectionModel.CellSelection"/>.
/// </summary>
public sealed class KumikoCellSelection
{
    private readonly CellSelectionState? _state;
    private readonly KumikoSource? _source;
    private readonly IReadOnlyList<KumikoCellRange> _ranges;

    private KumikoCellSelection()
    {
        _ranges = Array.Empty<KumikoCellRange>();
    }

    internal KumikoCellSelection(CellSelectionState state, KumikoSource source)
    {
        _state = state;
        _source = source;
        _ranges = Array.AsReadOnly(state.Ranges);
    }

    /// <summary>A selection of no cells.</summary>
    public static KumikoCellSelection Empty { get; } = new();

    internal CellSelectionState? State => _state;

    /// <summary>
    /// The selected ranges in the order they were selected; the last is the active one. They may overlap. Their
    /// positions are those of the view the snapshot was taken in (see <see cref="IsCurrent"/>).
    /// </summary>
    public IReadOnlyList<KumikoCellRange> Ranges => _ranges;

    /// <summary>
    /// The range that Shift extends and the grid draws an outline around: the last of <see cref="Ranges"/>, or null.
    /// </summary>
    public KumikoCellRange? ActiveRange => _ranges.Count > 0 ? _ranges[^1] : null;

    /// <summary>
    /// The number of selected cells. A cell in several ranges counts once; group rows, rows
    /// <see cref="KumikoSelectionModel.CanSelectItem"/> rejects and the selection column count nothing.
    /// </summary>
    public long CellCount => _state?.CellCount ?? 0;

    /// <summary>Whether no cell is selected.</summary>
    public bool IsEmpty => CellCount == 0;

    /// <summary>
    /// Whether the positions in <see cref="Ranges"/> still match the grid: <c>false</c> once its rows or the order of its
    /// columns changed after the snapshot was taken. The cells it enumerates stay those that were selected then.
    /// </summary>
    public bool IsCurrent => _state == null || (ReferenceEquals(_state.View.RowKeys, _source!.NotifiedRowKeys) &&
        ReferenceEquals(_state.View.Columns, _source.DisplayColumns));

    /// <summary>Whether the cell at a visible row and display column (of the snapshot's view) is selected.</summary>
    /// <param name="row">The visible row.</param>
    /// <param name="displayColumn">The position in <see cref="KumikoSource.DisplayColumns"/>.</param>
    public bool ContainsDisplayCell(int row, int displayColumn) => _state?.Contains(row, displayColumn) == true;

    /// <summary>Whether the cell of <paramref name="item"/> in <paramref name="column"/> is selected.</summary>
    /// <param name="item">The data item.</param>
    /// <param name="column">The column.</param>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    public bool Contains(object item, KumikoColumn column)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(column);
        if (_state == null) return false;
        int displayColumn = -1;
        for (int i = 0; i < _state.View.Columns.Count && displayColumn < 0; i++)
        {
            if (ReferenceEquals(_state.View.Columns[i], column)) displayColumn = i;
        }
        if (displayColumn < 0) return false;
        int row = ReferenceEquals(_state.View.RowKeys, _source!.NotifiedRowKeys)
            ? _source.IndexOfRowKey(item)
            : Array.FindIndex(_state.View.RowKeys, key => ReferenceEquals(key, item));
        return _state.Contains(row, displayColumn);
    }

    /// <summary>
    /// Every selected cell once, row by row in view order and in display order within a row. Nothing is stored: select-all
    /// on a large grid yields its millions of cells one at a time.
    /// </summary>
    public IEnumerable<KumikoCellInfo> EnumerateCells()
    {
        if (_state == null) yield break;
        CellColumnSet? set = null;
        var columns = Array.Empty<int>();
        foreach (var (row, rowColumns) in _state.Rows())
        {
            if (!ReferenceEquals(set, rowColumns))
            {
                set = rowColumns;
                columns = rowColumns.ToArray();
            }
            foreach (int column in columns)
                yield return new KumikoCellInfo(_state.View.ItemAt(row), _state.View.Columns[column]);
        }
    }

    /// <summary>The visible data rows (of the snapshot's view) with at least one selected cell, ascending.</summary>
    public IEnumerable<int> EnumerateRows() => _state == null ? Array.Empty<int>() : _state.Rows().Select(row => row.Row);
}
