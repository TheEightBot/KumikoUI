namespace KumikoUI.Core.Models;

// Cell selection (#336): the unit, the selected ranges, and the methods that change them. The store is a short array
// of rectangles that is replaced on every change, never a set of cells, so selecting everything costs the same as
// selecting one cell. KumikoSelectionModel.CellReconcile.cs keeps the rectangles on their items and columns.
public sealed partial class KumikoSelectionModel
{
    /// <summary>What the next extension (Shift, a drag) does with the ranges that are there.</summary>
    private enum ExtendTarget
    {
        /// <summary>Replaces the active range, which starts at the anchor.</summary>
        ActiveRange,

        /// <summary>Adds a range: the anchor is not a corner of the active one (its cell was just deselected).</summary>
        NewRange,

        /// <summary>Replaces everything: a plain click moved the anchor to a row that cannot be selected.</summary>
        Everything,
    }

    // The ranges in selection order, the last one active. Whole axes keep their flag; their extent is resolved when read.
    private KumikoCellRange[] _ranges = Array.Empty<KumikoCellRange>();

    // What a SelectionChanging handler is being asked about: it follows a view change the handler makes.
    private KumikoCellRange[]? _proposedRanges;

    // The display columns the ranges refer to (KumikoSource replaces the list when the order changes).
    private IReadOnlyList<KumikoColumn> _rangeColumns = Array.Empty<KumikoColumn>();

    private ExtendTarget _extendTarget;
    private KumikoColumn? _anchorColumn;
    private KumikoSelectionUnit _unit;

    private CellSelectionView? _cellView;
    private CellSelectionState? _cellState;         // null: the ranges or the view changed since it was resolved
    private CellSelectionState? _reportedState;     // what the last SelectionChanged told
    private KumikoCellSelection _cellSelection = KumikoCellSelection.Empty;
    private CellRowSet? _cellRows;
    private CellRowItemSet? _cellRowItems;

    /// <summary>Whether cells are selected rather than rows.</summary>
    internal bool SelectsCells => _unit != KumikoSelectionUnit.Row;

    /// <summary>
    /// What is selected: whole rows (<see cref="KumikoSelectionUnit.Row"/>, the default) or ranges of cells. Changing it
    /// clears the selection, keeps the current cell and makes it the anchor.
    /// </summary>
    /// <remarks>
    /// With a cell unit, <see cref="SelectedItems"/>, <see cref="SelectedRows"/>, <see cref="IsSelected"/> and
    /// <see cref="IsRowSelected"/> report the rows whose every cell is selected; read <see cref="CellSelection"/> for
    /// the cells. <see cref="Mode"/> keeps its meaning: <see cref="KumikoSelectionMode.Single"/> selects one cell,
    /// <see cref="KumikoSelectionMode.Multiple"/> toggles cells, and <see cref="KumikoSelectionMode.Extended"/> has
    /// ranges with Shift, Ctrl and dragging. <see cref="SelectOnRowClick"/> only applies to the row unit.
    /// </remarks>
    public KumikoSelectionUnit Unit
    {
        get => _unit;
        set
        {
            if (_unit == value) return;
            if (_raisingChanging)
                throw new InvalidOperationException("The selection cannot be changed from a SelectionChanging handler.");

            if (SelectsCells) ChangeRanges(null, Array.Empty<KumikoCellRange>(), ExtendTarget.ActiveRange);
            else if (_items.Count > 0) Change(reason: null, ClearItems);

            _unit = value;
            _rangeColumns = Source.DisplayColumns;
            _cellState = _reportedState = null;
            _cellSelection = KumikoCellSelection.Empty;
            SetAnchor(_currentCell.Row, _currentCell.Column);
        }
    }

    /// <summary>
    /// What a click on a column header does when <see cref="Unit"/> selects cells: sort (the default) or select the column.
    /// </summary>
    public KumikoHeaderClickAction HeaderClickAction { get; set; } = KumikoHeaderClickAction.Sort;

    /// <summary>
    /// The selected cells: a snapshot that stays as it is when the selection changes, and is only replaced then or when
    /// the view or the column order changes. Empty with <see cref="KumikoSelectionUnit.Row"/>.
    /// </summary>
    public KumikoCellSelection CellSelection
    {
        get
        {
            if (!SelectsCells) return KumikoCellSelection.Empty;
            var state = CellState;
            if (state.Ranges.Length == 0) return _cellSelection = KumikoCellSelection.Empty;
            if (!ReferenceEquals(_cellSelection.State, state)) _cellSelection = new KumikoCellSelection(state, Source);
            return _cellSelection;
        }
    }

    /// <summary>The selected ranges, the active one last: <see cref="KumikoCellSelection.Ranges"/> of <see cref="CellSelection"/>.</summary>
    public IReadOnlyList<KumikoCellRange> SelectedRanges => CellSelection.Ranges;

    /// <summary>
    /// The fixed corner of the active range, as visible row and column index: where a Shift selection or a drag extends
    /// from. Invalid when there is none.
    /// </summary>
    public CellPosition Anchor
    {
        get
        {
            if (_anchorRow < 0) return CellPosition.Invalid;
            int column = SelectsCells && _anchorColumn != null ? IndexOfColumn(_anchorColumn) : _currentCell.Column;
            return column < 0 ? CellPosition.Invalid : new CellPosition(_anchorRow, column);
        }
    }

    /// <summary>
    /// Whether the cell at a visible row and column index is selected. With <see cref="KumikoSelectionUnit.Row"/>,
    /// whether its row is. Cheap: it searches the ranges, not the cells.
    /// </summary>
    /// <param name="row">The visible row.</param>
    /// <param name="column">The index in <see cref="KumikoSource.Columns"/>.</param>
    public bool IsCellSelected(int row, int column)
    {
        int display = Source.ToDisplayIndex(column);
        if (display < 0) return false;
        return SelectsCells ? CellState.Contains(row, display) : IsRowSelected(row);
    }

    /// <summary>Whether the cell of <paramref name="item"/> in <paramref name="column"/> is selected.</summary>
    /// <param name="item">The data item.</param>
    /// <param name="column">The column.</param>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    public bool IsCellSelected(object item, KumikoColumn column)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(column);
        return IsCellSelected(Source.IndexOfRowKey(item), IndexOfColumn(column));
    }

    // ── Programmatic changes ──

    /// <summary>
    /// Select only the cell at a visible row and column index, and move the current cell and the anchor to it. With
    /// <see cref="KumikoSelectionUnit.Row"/> its row is selected.
    /// </summary>
    /// <param name="row">The visible row.</param>
    /// <param name="column">The index in <see cref="KumikoSource.Columns"/>.</param>
    public void SelectCell(int row, int column) =>
        SelectRange(new CellPosition(row, column), new CellPosition(row, column));

    /// <summary>
    /// Select only the cells between two corners, in any order. The anchor moves to <paramref name="anchor"/> and the
    /// current cell to <paramref name="end"/>. In <see cref="KumikoSelectionMode.Single"/> mode only
    /// <paramref name="end"/> is selected. With <see cref="KumikoSelectionUnit.Row"/> the rows between the corners are.
    /// Corners outside the view, or in a hidden column, are ignored.
    /// </summary>
    /// <param name="anchor">The corner that stays when the range is extended, as visible row and column index.</param>
    /// <param name="end">The opposite corner.</param>
    public void SelectRange(CellPosition anchor, CellPosition end)
    {
        if (!IsVisibleCell(anchor) || !IsVisibleCell(end)) return;
        if (Mode == KumikoSelectionMode.Single) anchor = end;
        SetCurrentCell(end.Row, end.Column);
        if (Mode == KumikoSelectionMode.None) return;

        bool applied = SelectsCells
            ? ChangeRanges(KumikoSelectionChangeReason.Programmatic, new[] { RangeBetween(anchor, end) }, ExtendTarget.ActiveRange)
            : Change(KumikoSelectionChangeReason.Programmatic, () => { ClearItems(); AddRange(anchor.Row, end.Row); });
        if (applied) SetAnchor(anchor.Row, anchor.Column);
    }

    /// <summary>
    /// Add a range to the selection and make it the active one. In <see cref="KumikoSelectionMode.Single"/> mode it
    /// replaces the selection with its top left cell. With <see cref="KumikoSelectionUnit.Row"/> its rows are selected.
    /// The current cell does not move.
    /// </summary>
    /// <param name="range">The range, in the current view.</param>
    public void AddRange(KumikoCellRange range) => AddOrReplaceRange(range, add: true, KumikoSelectionChangeReason.Programmatic);

    /// <summary>
    /// Remove the cells of a range from the selection, splitting the selected ranges where needed. With
    /// <see cref="KumikoSelectionUnit.Row"/> its rows are deselected. The current cell does not move.
    /// </summary>
    /// <param name="range">The range, in the current view.</param>
    public void DeselectRange(KumikoCellRange range)
    {
        if (!SelectsCells)
        {
            Change(KumikoSelectionChangeReason.Programmatic, () => SetRange(range.TopRow, range.BottomRow, selected: false));
            return;
        }
        ChangeRanges(KumikoSelectionChangeReason.Programmatic, Subtract(CurrentRanges, range), ExtendTarget.NewRange);
    }

    /// <summary>
    /// Replace the selection with <paramref name="ranges"/> in one change, raising one <see cref="SelectionChanged"/>.
    /// The last range becomes the active one. In <see cref="KumikoSelectionMode.Single"/> mode only its top left cell is
    /// selected. With <see cref="KumikoSelectionUnit.Row"/> the rows of the ranges are. The current cell does not move.
    /// </summary>
    /// <param name="ranges">The ranges, in the current view. They may overlap.</param>
    /// <exception cref="ArgumentNullException"><paramref name="ranges"/> is <c>null</c>.</exception>
    public void SetSelectedRanges(IEnumerable<KumikoCellRange> ranges)
    {
        ArgumentNullException.ThrowIfNull(ranges);
        var next = Mode == KumikoSelectionMode.None ? Array.Empty<KumikoCellRange>() : ranges.ToArray();
        if (Mode == KumikoSelectionMode.Single && next.Length > 0) next = new[] { FirstCell(next[^1]) };
        if (!SelectsCells)
        {
            Change(KumikoSelectionChangeReason.Programmatic, () =>
            {
                ClearItems();
                foreach (var range in next) AddRange(range.TopRow, range.BottomRow);
            });
            return;
        }
        if (ChangeRanges(KumikoSelectionChangeReason.Programmatic, next, ExtendTarget.ActiveRange) && next.Length > 0)
            AnchorAt(next[^1]);
    }

    /// <summary>
    /// Select whole columns: every row, also rows that appear later. In <see cref="KumikoSelectionMode.Single"/> mode
    /// only the first cell is selected; with <see cref="KumikoSelectionUnit.Row"/> every row is.
    /// </summary>
    /// <param name="firstDisplayColumn">The first position in <see cref="KumikoSource.DisplayColumns"/>.</param>
    /// <param name="lastDisplayColumn">The last position, in either order.</param>
    /// <param name="operation">Whether what is selected already stays.</param>
    public void SelectDisplayColumns(int firstDisplayColumn, int lastDisplayColumn,
        KumikoSelectionOperation operation = KumikoSelectionOperation.Replace) =>
        AddOrReplaceRange(KumikoCellRange.EntireDisplayColumns(firstDisplayColumn, lastDisplayColumn),
            operation == KumikoSelectionOperation.Add, KumikoSelectionChangeReason.Programmatic);

    /// <summary>
    /// Select whole columns, as <see cref="SelectDisplayColumns"/> does: the two columns and those displayed between them.
    /// Nothing happens when one of the two is hidden or is not a column of the grid.
    /// </summary>
    /// <param name="first">One end of the columns.</param>
    /// <param name="last">The other end; the same column selects only that one.</param>
    /// <param name="operation">Whether what is selected already stays.</param>
    /// <exception cref="ArgumentNullException">A column is <c>null</c>.</exception>
    public void SelectColumns(KumikoColumn first, KumikoColumn last,
        KumikoSelectionOperation operation = KumikoSelectionOperation.Replace)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(last);
        int from = Source.GetDisplayIndex(first), to = Source.GetDisplayIndex(last);
        if (from >= 0 && to >= 0) SelectDisplayColumns(from, to, operation);
    }

    /// <summary>
    /// Select whole rows: every column, also columns that are shown later. Group rows in between are skipped.
    /// </summary>
    /// <param name="fromRow">One end of the rows.</param>
    /// <param name="toRow">The other end.</param>
    /// <param name="operation">Whether what is selected already stays.</param>
    public void SelectRows(int fromRow, int toRow, KumikoSelectionOperation operation = KumikoSelectionOperation.Replace) =>
        AddOrReplaceRange(KumikoCellRange.EntireRows(fromRow, toRow), operation == KumikoSelectionOperation.Add, KumikoSelectionChangeReason.Programmatic);

    private bool AddOrReplaceRange(KumikoCellRange range, bool add, KumikoSelectionChangeReason reason)
    {
        if (Mode == KumikoSelectionMode.None) return false;
        bool single = Mode == KumikoSelectionMode.Single;
        if (single) range = SelectsCells && !range.SpansAllColumns ? FirstCell(range) : KumikoCellRange.EntireRows(range.TopRow, range.TopRow);
        add &= !single;
        if (!SelectsCells)
        {
            return Change(reason, () =>
            {
                if (!add) ClearItems();
                AddRange(range.TopRow, range.BottomRow);
            });
        }

        if (!ChangeRanges(reason, add ? Append(CurrentRanges, range) : new[] { range }, ExtendTarget.ActiveRange)) return false;
        AnchorAt(range);
        return true;
    }

    // ── Input ──

    /// <summary>
    /// Processes a click on a cell with the rules of the current <see cref="Mode"/>: a plain click selects the cell,
    /// Shift extends the active range from the anchor, Ctrl adds or removes the cell, and both together add a range from
    /// the anchor. The current cell moves there. Group rows, and rows <see cref="CanSelectItem"/> rejects, take the
    /// current cell and the anchor but are not selected. With <see cref="KumikoSelectionUnit.Row"/> it is
    /// <see cref="HandleRowSelection"/> and the current cell moves to the column.
    /// </summary>
    /// <param name="row">The visible row that was clicked.</param>
    /// <param name="column">The index in <see cref="KumikoSource.Columns"/> that was clicked.</param>
    /// <param name="shift">Whether Shift is held.</param>
    /// <param name="command">Whether Ctrl (Cmd on Apple platforms) is held.</param>
    internal void HandleCellSelection(int row, int column, bool shift, bool command)
    {
        if (!SelectsCells)
        {
            HandleRowSelection(row, shift, command);
            if (row >= 0 && row < Source.RowCount) SetCurrentCell(row, column);
            return;
        }
        ApplyCellSelection(row, column, shift, command, KumikoSelectionChangeReason.Pointer);
    }

    private void ApplyCellSelection(int row, int column, bool shift, bool command, KumikoSelectionChangeReason reason)
    {
        var cell = new CellPosition(row, column);
        if (!IsVisibleCell(cell)) return;
        SetCurrentCell(row, column); // first, so SelectionChanged reports where it now is
        if (Mode == KumikoSelectionMode.None) return;

        bool toggle = Mode == KumikoSelectionMode.Multiple || (Mode == KumikoSelectionMode.Extended && command);
        if (Mode == KumikoSelectionMode.Extended && shift && AnchorCell is { IsValid: true } anchor)
        {
            ExtendTo(anchor, cell, command ? ExtendTarget.NewRange : _extendTarget, keepWhole: false, reason);
            return;
        }

        bool selectable = IsSelectableRow(row) || !Source.IsRowLoaded(row); // #360: selected once it is there
        bool applied = true;
        if (toggle && IsCellSelected(row, column))
            applied = ChangeRanges(reason, Subtract(CurrentRanges, RangeBetween(cell, cell)), ExtendTarget.NewRange);
        else if (selectable)
            applied = ChangeRanges(reason,
                toggle ? Append(CurrentRanges, RangeBetween(cell, cell)) : new[] { RangeBetween(cell, cell) }, ExtendTarget.ActiveRange);
        else
            _extendTarget = toggle ? ExtendTarget.NewRange : ExtendTarget.Everything;
        if (applied) SetAnchor(row, column);
    }

    /// <summary>
    /// Extend the active range so it reaches from the <see cref="Anchor"/> to a cell, as a drag does, and move the
    /// current cell there. In <see cref="KumikoSelectionMode.Single"/> mode the cell is selected instead; in
    /// <see cref="KumikoSelectionMode.None"/> mode only the current cell moves. With
    /// <see cref="KumikoSelectionUnit.Row"/> the row range from the anchor is selected, as a Shift click does.
    /// </summary>
    /// <param name="row">The visible row.</param>
    /// <param name="column">The index in <see cref="KumikoSource.Columns"/>.</param>
    public void ExtendActiveRange(int row, int column) =>
        ExtendActiveRange(row, column, keepWhole: false, KumikoSelectionChangeReason.Pointer);

    private void ExtendActiveRange(int row, int column, bool keepWhole, KumikoSelectionChangeReason reason)
    {
        if (!SelectsCells)
        {
            ApplyRowSelection(row, shift: true, control: false, tap: false, reason);
            if (row >= 0 && row < Source.RowCount) SetCurrentCell(row, column);
            return;
        }

        var cell = new CellPosition(row, column);
        if (!IsVisibleCell(cell)) return;
        var anchor = AnchorCell;
        if (!anchor.IsValid) anchor = IsVisibleCell(_currentCell) ? _currentCell : cell;
        if (Mode is KumikoSelectionMode.Single or KumikoSelectionMode.None)
        {
            ApplyCellSelection(row, column, false, false, reason);
            return;
        }

        SetCurrentCell(row, column);
        if (ExtendTo(anchor, cell, _extendTarget, keepWhole, reason)) SetAnchor(anchor.Row, anchor.Column);
    }

    private bool ExtendTo(CellPosition anchor, CellPosition cell, ExtendTarget target, bool keepWhole,
        KumikoSelectionChangeReason reason)
    {
        var ranges = CurrentRanges;
        var range = RangeBetween(anchor, cell);
        if (keepWhole && target == ExtendTarget.ActiveRange && ranges.Length > 0)
        {
            // Shift+arrow on a whole column (row) takes more columns (rows), still whole
            var active = ranges[^1];
            if (active.SpansAllRows && !active.SpansAllColumns)
                range = KumikoCellRange.EntireDisplayColumns(range.FirstDisplayColumn, range.LastDisplayColumn);
            else if (active.SpansAllColumns && !active.SpansAllRows)
                range = KumikoCellRange.EntireRows(range.TopRow, range.BottomRow);
        }

        KumikoCellRange[] next;
        if (target == ExtendTarget.Everything || ranges.Length == 0)
        {
            next = new[] { range };
        }
        else if (target == ExtendTarget.NewRange)
        {
            next = Append(ranges, range);
        }
        else
        {
            if (ranges[^1] == range) return true; // a drag within the same cell allocates nothing
            next = (KumikoCellRange[])ranges.Clone();
            next[^1] = range;
        }
        return ChangeRanges(reason, next, ExtendTarget.ActiveRange);
    }

    /// <summary>The whole-row gestures of the cell units: a click on the row strip, a check box, Space.</summary>
    private void ApplyWholeRowSelection(int row, bool shift, bool command, KumikoSelectionChangeReason reason)
    {
        if (row < 0 || row >= Source.RowCount) return;
        int column = _currentCell.IsValid ? _currentCell.Column : Math.Max(0, Source.ToColumnIndex(0));
        SetCurrentCell(row, column);
        if (Mode == KumikoSelectionMode.None) return;

        bool toggle = Mode == KumikoSelectionMode.Multiple || (Mode == KumikoSelectionMode.Extended && command);
        if (Mode == KumikoSelectionMode.Extended && shift && _anchorRow >= 0)
        {
            var rows = KumikoCellRange.EntireRows(_anchorRow, row);
            var ranges = CurrentRanges;
            ChangeRanges(reason, !command && ranges.Length <= 1 ? new[] { rows }
                : Append(command || _extendTarget == ExtendTarget.NewRange ? ranges : ranges[..^1], rows), ExtendTarget.ActiveRange);
            return;
        }

        var range = KumikoCellRange.EntireRows(row, row);
        bool applied = true;
        if (toggle && IsRowSelected(row)) applied = ChangeRanges(reason, Subtract(CurrentRanges, range), ExtendTarget.NewRange);
        else if (IsSelectableRow(row))
            applied = ChangeRanges(reason, toggle ? Append(CurrentRanges, range) : new[] { range }, ExtendTarget.ActiveRange);
        if (applied) SetAnchor(row, column);
    }

    /// <summary>
    /// A click on a column header that selects (<see cref="KumikoHeaderClickAction.SelectColumn"/>): Shift extends from
    /// the anchor's column, Ctrl adds or removes the column. The current cell moves to the column, in its row.
    /// </summary>
    internal void HandleColumnSelection(int column, bool shift, bool command)
    {
        int display = Source.ToDisplayIndex(column);
        if (display < 0 || !SelectsCells || Mode == KumikoSelectionMode.None) return;
        int row = _currentCell.IsValid ? _currentCell.Row : FirstDataRow();
        if (row < 0) return;
        SetCurrentCell(row, column);
        if (Mode == KumikoSelectionMode.Single)
        {
            ApplyCellSelection(row, column, false, false, KumikoSelectionChangeReason.Pointer);
            return;
        }

        var ranges = CurrentRanges;
        var range = KumikoCellRange.EntireDisplayColumns(display, display);
        if (Mode == KumikoSelectionMode.Extended && shift && _anchorColumn != null && Source.GetDisplayIndex(_anchorColumn) is var from and >= 0)
        {
            range = KumikoCellRange.EntireDisplayColumns(from, display);
            bool replace = !command && _extendTarget != ExtendTarget.NewRange && ranges.Length > 0;
            ChangeRanges(KumikoSelectionChangeReason.Pointer, Append(replace ? ranges[..^1] : ranges, range),
                ExtendTarget.ActiveRange);
            return;
        }

        bool toggle = Mode == KumikoSelectionMode.Multiple || command;
        bool selected = toggle && ranges.Any(r => r.SpansAllRows && Resolve(r) is { } resolved &&
            resolved.FirstDisplayColumn <= display && resolved.LastDisplayColumn >= display);
        if (ChangeRanges(KumikoSelectionChangeReason.Pointer,
                selected ? Subtract(ranges, range) : toggle ? Append(ranges, range) : new[] { range },
                selected ? ExtendTarget.NewRange : ExtendTarget.ActiveRange))
            SetAnchor(row, column);
    }

    /// <summary>Ctrl+Space and Shift+Space: makes the active range whole columns, or whole rows.</summary>
    internal void WidenActiveRange(bool columns)
    {
        if (!SelectsCells || Mode is not KumikoSelectionMode.Extended || !IsVisibleCell(_currentCell)) return;
        var ranges = CurrentRanges;
        var resolved = ranges.Length > 0 ? Resolve(ranges[^1]) : null;
        var range = resolved ?? RangeBetween(_currentCell, _currentCell);
        range = columns ? KumikoCellRange.EntireDisplayColumns(range.FirstDisplayColumn, range.LastDisplayColumn)
            : KumikoCellRange.EntireRows(range.TopRow, range.BottomRow);
        if (resolved == null) SetAnchor(_currentCell.Row, _currentCell.Column);
        ChangeRanges(KumikoSelectionChangeReason.Keyboard, Append(ranges.Length > 0 ? ranges[..^1] : ranges, range),
            ExtendTarget.ActiveRange);
    }

    /// <summary>
    /// A key moved the current cell to a cell: the selection collapses to it, or with Shift the active range extends to
    /// it. In <see cref="KumikoSelectionMode.Multiple"/> mode only the current cell moves.
    /// </summary>
    private void MoveToCell(int row, int column, bool shift)
    {
        if (Mode == KumikoSelectionMode.Multiple) SetCurrentCell(row, column);
        else if (shift && Mode == KumikoSelectionMode.Extended)
            ExtendActiveRange(row, column, keepWhole: true, KumikoSelectionChangeReason.Keyboard);
        else ApplyCellSelection(row, column, false, false, KumikoSelectionChangeReason.Keyboard);
    }

    // ── Moving to the edge ──

    /// <summary>
    /// Moves the current cell to the first or last data row (group rows are skipped), as Ctrl+Up and Ctrl+Down do when
    /// <see cref="Unit"/> selects cells. With <paramref name="shift"/> the selection extends there.
    /// </summary>
    /// <param name="last"><c>true</c> for the last data row, <c>false</c> for the first.</param>
    /// <param name="shift">Whether Shift is held.</param>
    internal void NavigateToEdgeRow(bool last, bool shift)
    {
        if (!_currentCell.IsValid) return;
        int row = last ? LastDataRow() : FirstDataRow();
        if (row >= 0) MoveTo(row, _currentCell.Column, shift, Source.RowCount);
    }

    /// <summary>
    /// Moves the current cell to the first or last visible column, as Ctrl+Left and Ctrl+Right do when
    /// <see cref="Unit"/> selects cells. With <paramref name="shift"/> the selection extends there.
    /// </summary>
    /// <param name="last"><c>true</c> for the last display column, <c>false</c> for the first.</param>
    /// <param name="shift">Whether Shift is held.</param>
    internal void NavigateToEdgeColumn(bool last, bool shift)
    {
        if (!_currentCell.IsValid) return;
        MoveToDisplayColumn(last ? Source.DisplayColumns.Count - 1 : 0, shift);
    }

    private int FirstDataRow()
    {
        if (Source.IsVirtualActive) return Source.RowCount > 0 ? 0 : -1; // loaded when it is shown (#360)
        for (int row = 0; row < Source.RowCount; row++)
        {
            if (!Source.IsNonDataRow(row)) return row;
        }
        return -1;
    }

    private int LastDataRow()
    {
        if (Source.IsVirtualActive) return Source.RowCount - 1;
        for (int row = Source.RowCount - 1; row >= 0; row--)
        {
            if (!Source.IsNonDataRow(row)) return row;
        }
        return -1;
    }

    // ── Rows of the cell units ──

    /// <summary>The topmost selected row, or -1.</summary>
    internal int FirstSelectedRow
    {
        get
        {
            if (!SelectsCells) return _rows.Count == 0 ? -1 : _rows.Min();
            foreach (int row in CellState.FullRowIndices()) return row;
            return -1;
        }
    }

    /// <summary>Whether anything is selected: an item, or with a cell unit a cell.</summary>
    internal bool HasSelection => SelectsCells ? _ranges.Length > 0 : _items.Count > 0;

    /// <summary>
    /// The columns of <paramref name="row"/> to draw as selected, as display positions; null when none is. Only for the
    /// cell units.
    /// </summary>
    internal CellColumnSet? SelectedColumnsOf(int row) => _ranges.Length == 0 ? null : CellState.ColumnsOf(row);

    /// <summary>
    /// Whether the selection is a selection of rows: always in the row unit, never in the cell unit, and in the
    /// row-or-cell unit when every selected cell belongs to a fully selected row.
    /// </summary>
    internal bool SelectsWholeRowsOnly => !SelectsCells || (_unit == KumikoSelectionUnit.RowOrCell &&
        CellState is var state && state.CellCount == (long)state.FullRowCount * state.View.CellColumns.Count);

    /// <summary>The active range to outline, or null when there is none or it is a single cell.</summary>
    internal KumikoCellRange? OutlinedRange =>
        _ranges.Length > 0 && CellState.Ranges is { Length: > 0 } ranges && ranges[^1] is { } active &&
        (active.RowCount > 1 || active.ColumnCount > 1) ? active : null;

    /// <summary>Whether the whole row is drawn selected: in the row-or-cell unit, when all its cells are.</summary>
    internal bool DrawsRowSelected(int row) =>
        _unit switch
        {
            KumikoSelectionUnit.Row => _rows.Contains(row),
            KumikoSelectionUnit.RowOrCell => _ranges.Length > 0 && CellState.IsFullRow(row),
            _ => false,
        };

    // ── Ranges ──

    /// <summary>The ranges, on the columns as they are now.</summary>
    private KumikoCellRange[] CurrentRanges
    {
        get
        {
            FollowColumns();
            return _ranges;
        }
    }

    private CellPosition AnchorCell => Anchor is var anchor && IsVisibleCell(anchor) ? anchor : CellPosition.Invalid;

    private bool IsVisibleCell(CellPosition cell) =>
        cell.Row >= 0 && cell.Row < Source.RowCount && Source.ToDisplayIndex(cell.Column) >= 0;

    private KumikoCellRange RangeBetween(CellPosition a, CellPosition b) =>
        new(a.Row, b.Row, Source.ToDisplayIndex(a.Column), Source.ToDisplayIndex(b.Column));

    private static KumikoCellRange FirstCell(KumikoCellRange range) =>
        new(range.TopRow, range.TopRow, range.FirstDisplayColumn, range.FirstDisplayColumn);

    private static KumikoCellRange[] Append(KumikoCellRange[] ranges, KumikoCellRange range)
    {
        var next = new KumikoCellRange[ranges.Length + 1];
        ranges.CopyTo(next, 0);
        next[^1] = range;
        return next;
    }

    private void SetAnchor(int row, int column)
    {
        _anchorKey = row >= 0 ? Source.GetRowKey(row) : null;
        _anchorRow = _anchorKey != null ? row : -1;
        _anchorColumn = column >= 0 && column < Source.Columns.Count ? Source.Columns[column] : null;
    }

    private void AnchorAt(KumikoCellRange range)
    {
        int row = range.SpansAllRows ? FirstDataRow() : range.TopRow;
        SetAnchor(row, Source.ToColumnIndex(range.SpansAllColumns ? 0 : range.FirstDisplayColumn));
    }

    /// <summary>The range with its whole axes given their present extent, or null when nothing of it is in the view.</summary>
    private KumikoCellRange? Resolve(KumikoCellRange range) => Resolve(range, Source.RowCount, Source.DisplayColumns.Count);

    private static KumikoCellRange? Resolve(KumikoCellRange range, int rows, int columns)
    {
        int top = range.SpansAllRows ? 0 : range.TopRow, bottom = range.SpansAllRows ? rows - 1 : Math.Min(range.BottomRow, rows - 1);
        int first = range.SpansAllColumns ? 0 : range.FirstDisplayColumn;
        int last = range.SpansAllColumns ? columns - 1 : Math.Min(range.LastDisplayColumn, columns - 1);
        if (top > bottom || first > last) return null;
        return new KumikoCellRange(top, bottom, first, last, range.SpansAllRows, range.SpansAllColumns);
    }

    /// <summary><paramref name="ranges"/> without the cells of <paramref name="cut"/>: each range it hits leaves up to four.</summary>
    private KumikoCellRange[] Subtract(KumikoCellRange[] ranges, KumikoCellRange cut)
    {
        if (Resolve(cut) is not { } hole) return ranges;
        var next = new List<KumikoCellRange>(ranges.Length + 3);
        foreach (var range in ranges)
        {
            if (Resolve(range) is not { } r || hole.TopRow > r.BottomRow || hole.BottomRow < r.TopRow ||
                hole.FirstDisplayColumn > r.LastDisplayColumn || hole.LastDisplayColumn < r.FirstDisplayColumn)
            {
                next.Add(range);
                continue;
            }

            int top = Math.Max(r.TopRow, hole.TopRow), bottom = Math.Min(r.BottomRow, hole.BottomRow);
            int first = Math.Max(r.FirstDisplayColumn, hole.FirstDisplayColumn);
            int last = Math.Min(r.LastDisplayColumn, hole.LastDisplayColumn);
            bool allColumns = range.SpansAllColumns, allRows = range.SpansAllRows;

            // The parts beside the hole that keep the range's full extent on the other axis stay whole on it: the columns
            // beside it for a whole-column range, the rows above and below it otherwise.
            bool columnsFirst = allRows && !cut.SpansAllColumns;
            if (columnsFirst)
            {
                if (first > r.FirstDisplayColumn) next.Add(new KumikoCellRange(r.TopRow, r.BottomRow, r.FirstDisplayColumn, first - 1, allRows, false));
                if (last < r.LastDisplayColumn) next.Add(new KumikoCellRange(r.TopRow, r.BottomRow, last + 1, r.LastDisplayColumn, allRows, false));
                if (top > r.TopRow) next.Add(new KumikoCellRange(r.TopRow, top - 1, first, last, false, false));
                if (bottom < r.BottomRow) next.Add(new KumikoCellRange(bottom + 1, r.BottomRow, first, last, false, false));
            }
            else
            {
                if (top > r.TopRow) next.Add(new KumikoCellRange(r.TopRow, top - 1, r.FirstDisplayColumn, r.LastDisplayColumn, false, allColumns));
                if (bottom < r.BottomRow) next.Add(new KumikoCellRange(bottom + 1, r.BottomRow, r.FirstDisplayColumn, r.LastDisplayColumn, false, allColumns));
                if (first > r.FirstDisplayColumn) next.Add(new KumikoCellRange(top, bottom, r.FirstDisplayColumn, first - 1, false, false));
                if (last < r.LastDisplayColumn) next.Add(new KumikoCellRange(top, bottom, last + 1, r.LastDisplayColumn, false, false));
            }
        }
        return next.ToArray();
    }
}
