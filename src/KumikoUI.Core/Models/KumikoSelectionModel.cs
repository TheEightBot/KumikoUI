using System.Collections.ObjectModel;

namespace KumikoUI.Core.Models;

/// <summary>
/// The selected items and the current cell of a grid, tracked by item rather than by visible row: when the
/// view is sorted, filtered, regrouped or the collection changes, the same items stay selected and the current
/// cell stays on its item and column. Items that are no longer visible leave the selection. Only data rows can
/// be selected; group header and group summary rows can hold the current cell but are never selected.
/// </summary>
public sealed partial class KumikoSelectionModel
{
    private readonly HashSet<object> _items = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<object, int> _rowOfItem = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<int> _rows = new();
    private readonly ReadOnlySet<object> _selectedItems;
    private readonly ReadOnlySet<int> _selectedRows;

    // The current cell and the shift-range anchor are tracked by row key (an item, or a group row) and column.
    private object? _currentKey;
    private KumikoColumn? _currentColumn;
    private CellPosition _currentCell = CellPosition.Invalid;
    private object? _anchorKey;
    private int _anchorRow = -1;

    /// <summary>Creates the selection of <paramref name="source"/>'s rows and follows its view changes.</summary>
    public KumikoSelectionModel(KumikoSource source)
    {
        Source = source ?? throw new ArgumentNullException(nameof(source));
        _selectedItems = new ReadOnlySet<object>(_items);
        _selectedRows = new ReadOnlySet<int>(_rows);
        source.ViewChanged += OnViewChanged;
    }

    /// <summary>The data source whose rows are selected.</summary>
    public KumikoSource Source { get; }

    /// <summary>Active selection mode controlling click behavior.</summary>
    public KumikoSelectionMode Mode { get; set; } = KumikoSelectionMode.Extended;

    /// <summary>
    /// Whether a tap on the empty part of the rows area — below the last row or right of the last column —
    /// clears the selection and the current cell (committing an open edit first), as list views do. Default
    /// <c>true</c>; set <c>false</c> to keep the selection.
    /// </summary>
    public bool ClearSelectionOnEmptyAreaTap { get; set; } = true;

    /// <summary>
    /// The selected data items. When <see cref="Unit"/> selects cells: the items of the rows with every cell selected.
    /// </summary>
    public IReadOnlySet<object> SelectedItems => SelectsCells ? _cellRowItems ??= new CellRowItemSet(this) : _selectedItems;

    /// <summary>The visible rows of the selected items (<see cref="SelectedItems"/>), in the current view.</summary>
    public IReadOnlySet<int> SelectedRows => SelectsCells ? _cellRows ??= new CellRowSet(this) : _selectedRows;

    /// <summary>
    /// The current (keyboard focus) cell, as visible row and column index. It follows its item and column
    /// through view changes, and becomes invalid when its row is no longer visible.
    /// </summary>
    public CellPosition CurrentCell
    {
        get => _currentCell;
        set => SetCurrentCell(value.Row, value.Column);
    }

    /// <summary>The data item of the current cell, or null when there is none or it is on a group row.</summary>
    public object? CurrentItem => _currentKey is GroupRowKey or VirtualRowKey ? null : _currentKey;

    /// <summary>The column of the current cell, or null (a saved layout names it).</summary>
    internal KumikoColumn? CurrentColumn => _currentColumn;

    /// <summary>
    /// Whether a cell editor is open. The input controller and the host controls keep it in step with the
    /// <see cref="Editing.EditSession"/>; it is read-only for application code.
    /// </summary>
    public bool IsEditing { get; internal set; }

    // ── Events ──

    /// <summary>
    /// Raised when the current cell moves, or follows its item through a view change. It is raised without a
    /// selection change when only the current cell differs.
    /// </summary>
    public event EventHandler? CurrentCellChanged;

    /// <summary>
    /// Raised when items are added to or removed from the selection. When <see cref="Unit"/> selects cells, raised when
    /// the selected cells change; its item lists then hold the rows that became, or no longer are, fully selected.
    /// </summary>
    public event EventHandler<KumikoSelectionChangedEventArgs>? SelectionChanged;

    // ── Current cell ──

    /// <summary>
    /// Move the current cell to a visible row and column. An out-of-range row clears it. Does not change the
    /// selection.
    /// </summary>
    public void SetCurrentCell(int row, int column) => TrySetCurrentCell(row, column);

    /// <summary>
    /// <see cref="SetCurrentCell"/>; false when a row edit (#351) refused to let the current cell leave its row (see
    /// <see cref="CommitRowEditBeforeLeaving"/>).
    /// </summary>
    private bool TrySetCurrentCell(int row, int column)
    {
        if (!CommitRowEditBeforeLeaving(ref row)) return false;
        _isNewRowCurrent = false; // KumikoSelectionModel.NewRow.cs
        var previous = _currentCell;
        _currentKey = row >= 0 ? Source.GetRowKey(row) : null;
        if (_currentKey == null)
        {
            _currentColumn = null;
            _currentCell = CellPosition.Invalid;
        }
        else
        {
            _currentColumn = column >= 0 && column < Source.Columns.Count ? Source.Columns[column] : null;
            _currentCell = new CellPosition(row, column);
        }

        if (!previous.Equals(_currentCell)) CurrentCellChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    // ── Selection ──

    /// <summary>Whether the specified visible row is selected.</summary>
    public bool IsRowSelected(int row) => SelectsCells ? CellState.IsFullRow(row) : _rows.Contains(row);

    /// <summary>Whether <paramref name="item"/> is selected.</summary>
    public bool IsSelected(object item) =>
        item != null && (SelectsCells ? CellState.IsFullRow(Source.IndexOfRowKey(item)) : _items.Contains(item));

    /// <summary>
    /// Select a visible item (in <see cref="KumikoSelectionMode.Single"/> mode, instead of the current
    /// selection). Items that are not visible, and any item in <see cref="KumikoSelectionMode.None"/> mode, are
    /// ignored.
    /// </summary>
    public void Select(object item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (Mode == KumikoSelectionMode.None) return;
        int row = Source.IndexOfRowKey(item);
        if (!IsSelectableRow(row)) return;
        if (SelectsCells)
        {
            if (!IsRowSelected(row)) SelectWholeRows(new[] { row }, add: Mode != KumikoSelectionMode.Single, KumikoSelectionChangeReason.Programmatic);
            return;
        }

        Change(KumikoSelectionChangeReason.Programmatic, () =>
        {
            if (Mode == KumikoSelectionMode.Single) ClearItems();
            AddRow(row);
        });
    }

    /// <summary>
    /// Replace the selection with <paramref name="items"/> in one change, raising one
    /// <see cref="SelectionChanged"/> with the delta. Items that are not visible data rows are ignored; in
    /// <see cref="KumikoSelectionMode.Single"/> mode only the last visible item is kept, and in
    /// <see cref="KumikoSelectionMode.None"/> mode the selection is emptied. The current cell does not move. When
    /// <see cref="Unit"/> selects cells, the items' rows replace every selected cell, unless exactly those rows are
    /// <see cref="SelectedItems"/> already.
    /// </summary>
    public void SetSelectedItems(IEnumerable<object> items) =>
        SetSelectedItems(items, KumikoSelectionChangeReason.Programmatic);

    /// <summary><see cref="SetSelectedItems(IEnumerable{object})"/> for a caller that knows why.</summary>
    /// <returns><c>false</c> when a <see cref="SelectionChanging"/> handler canceled the change.</returns>
    internal bool SetSelectedItems(IEnumerable<object> items, KumikoSelectionChangeReason reason)
    {
        ArgumentNullException.ThrowIfNull(items);
        var rows = new List<int>();
        if (Mode != KumikoSelectionMode.None)
        {
            rows.AddRange(items
                .Select(item => item == null ? -1 : Source.IndexOfRowKey(item))
                .Where(IsSelectableRow));
            if (Mode == KumikoSelectionMode.Single && rows.Count > 1) rows.RemoveRange(0, rows.Count - 1);
        }

        // The rows that are selected already: nothing to do, so a bound list that echoes them keeps selected cells
        if (SelectsCells) return IsSelectedRowSet(rows) || SelectWholeRows(rows, add: false, reason);

        return Change(reason, () =>
        {
            ClearItems();
            foreach (int row in rows) AddRow(row);
        });
    }

    /// <summary>Remove <paramref name="item"/> from the selection.</summary>
    public void Deselect(object item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (SelectsCells)
        {
            int row = Source.IndexOfRowKey(item);
            if (row >= 0) DeselectRange(KumikoCellRange.EntireRows(row, row));
            return;
        }
        Change(KumikoSelectionChangeReason.Programmatic, () => RemoveItem(item));
    }

    /// <summary>
    /// Add the data rows from <paramref name="fromRow"/> to <paramref name="toRow"/> (inclusive, either order)
    /// to the selection; group rows in between are skipped. In <see cref="KumikoSelectionMode.Single"/> mode
    /// only <paramref name="toRow"/> is selected.
    /// </summary>
    public void SelectRange(int fromRow, int toRow)
    {
        if (Mode == KumikoSelectionMode.None) return;
        if (SelectsCells)
        {
            int last = Source.RowCount - 1, top = Math.Clamp(Math.Min(fromRow, toRow), 0, Math.Max(0, last));
            if (Mode == KumikoSelectionMode.Single) top = Math.Clamp(toRow, 0, Math.Max(0, last));
            if (last >= 0) SelectRows(top, Mode == KumikoSelectionMode.Single ? top : Math.Clamp(Math.Max(fromRow, toRow), 0, last), KumikoSelectionOperation.Add);
            return;
        }
        if (Mode == KumikoSelectionMode.Single)
        {
            if (IsSelectableRow(toRow)) Change(KumikoSelectionChangeReason.Programmatic, () => { ClearItems(); AddRow(toRow); });
            return;
        }

        Change(KumikoSelectionChangeReason.Programmatic, () => AddRange(fromRow, toRow));
    }

    /// <summary>
    /// Select every visible data row (group rows are skipped). Has no effect in
    /// <see cref="KumikoSelectionMode.None"/> or <see cref="KumikoSelectionMode.Single"/> mode. When
    /// <see cref="Unit"/> selects cells, everything is selected as one range, whatever the size of the grid, which also
    /// covers the rows and columns that appear later.
    /// </summary>
    public void SelectAll()
    {
        if (Mode is KumikoSelectionMode.None or KumikoSelectionMode.Single) return;
        if (SelectsCells)
        {
            ChangeRanges(KumikoSelectionChangeReason.SelectAll, new[] { KumikoCellRange.AllCells }, ExtendTarget.ActiveRange);
            return;
        }
        Change(KumikoSelectionChangeReason.SelectAll, () => AddRange(0, Source.RowCount - 1));
    }

    /// <summary>
    /// Clear the selection, the current cell and the range anchor, and stop editing. A canceled
    /// <see cref="SelectionChanging"/> keeps all of them.
    /// </summary>
    public void Clear() => Clear(KumikoSelectionChangeReason.Programmatic);

    /// <summary><see cref="Clear()"/> for a caller that knows why.</summary>
    internal void Clear(KumikoSelectionChangeReason reason)
    {
        if (!(SelectsCells ? ChangeRanges(reason, Array.Empty<KumikoCellRange>(), ExtendTarget.ActiveRange) : Change(reason, ClearItems)))
            return;
        SetCurrentCell(-1, -1);
        _anchorKey = null;
        _anchorRow = -1;
        _anchorColumn = null;
        IsEditing = false;
    }

    /// <summary>
    /// Processes a row click, applying the selection logic for the current <see cref="Mode"/>: single-select,
    /// toggle (Multiple), or Shift/Ctrl range and toggle selection (Extended). The current cell moves to the row.
    /// Group rows take the current cell but never join the selection. With <see cref="SelectOnRowClick"/> off
    /// only the current cell moves. When <see cref="Unit"/> selects cells this is the click on a row's drag handle: it
    /// selects, extends and toggles all the cells of rows.
    /// </summary>
    /// <param name="row">Zero-based visible row index that was clicked.</param>
    /// <param name="shift">Whether the Shift modifier is held (range select in Extended mode).</param>
    /// <param name="control">Whether the Ctrl (or Command) modifier is held (toggle in Extended mode).</param>
    public void HandleRowSelection(int row, bool shift, bool control) =>
        ApplyRowSelection(row, shift, control, tap: true, KumikoSelectionChangeReason.Pointer);

    /// <summary>
    /// <see cref="HandleRowSelection"/> for the keyboard: it selects whatever <see cref="SelectOnRowClick"/> says,
    /// because that setting is about taps on rows, not about arrow keys and Space.
    /// </summary>
    internal void HandleRowSelectionByKey(int row, bool shift, bool control) =>
        ApplyRowSelection(row, shift, control, tap: false, KumikoSelectionChangeReason.Keyboard);

    private void ApplyRowSelection(int row, bool shift, bool control, bool tap, KumikoSelectionChangeReason reason)
    {
        if (row < 0 || row >= Source.RowCount) return;
        if (SelectsCells)
        {
            // A key acts on the current cell, unless rows are toggled (Space in the row-or-cell unit)
            if (Mode == KumikoSelectionMode.Multiple && !tap && !control) SetCurrentCell(row, CurrentOrFirstColumn); // Tab moves, Space toggles
            else if (tap || (control && _unit == KumikoSelectionUnit.RowOrCell)) ApplyWholeRowSelection(row, shift, control, reason);
            else ApplyCellSelection(row, CurrentOrFirstColumn, shift, control, reason);
            return;
        }

        // The current cell moves first, so SelectionChanged reports where it now is.
        if (!TrySetCurrentCell(row, _currentCell.IsValid ? _currentCell.Column : 0)) return;
        row = _currentCell.Row; // committing a row edit may have moved it
        if (row < 0) return;

        // SelectOnRowClick off: a tap only moves the current cell (the check boxes select)
        if (tap && !SelectOnRowClick) return;

        if (Mode != KumikoSelectionMode.None)
        {
            // A group row or a row that cannot be selected takes the current cell and leaves the selection alone
            bool canSelect = IsSelectableRow(row);
            bool extendRange = Mode == KumikoSelectionMode.Extended && shift && _anchorRow >= 0;
            bool applied = Change(reason, () =>
            {
                if (extendRange)
                {
                    ClearItems();
                    AddRange(_anchorRow, row);
                }
                else if (Mode == KumikoSelectionMode.Multiple || (Mode == KumikoSelectionMode.Extended && control))
                {
                    if (canSelect || IsRowSelected(row)) ToggleRow(row);
                }
                else if (canSelect)
                {
                    ClearItems();
                    AddRow(row);
                }
            });

            if (applied && !extendRange)
            {
                _anchorKey = Source.GetRowKey(row);
                _anchorRow = row;
            }
        }
    }

    // ── Navigation ──

    /// <summary>Moves the current cell up one row and updates selection if applicable.</summary>
    public void NavigateUp(int totalRows, bool shift)
    {
        if (!_currentCell.IsValid) { SetCurrentCell(0, Math.Max(0, Source.ToColumnIndex(0))); return; }
        MoveTo(Math.Max(0, _currentCell.Row - 1), _currentCell.Column, shift, totalRows);
    }

    /// <summary>Moves the current cell down one row and updates selection if applicable.</summary>
    public void NavigateDown(int totalRows, bool shift)
    {
        if (!_currentCell.IsValid) { SetCurrentCell(0, Math.Max(0, Source.ToColumnIndex(0))); return; }
        MoveTo(Math.Min(totalRows - 1, _currentCell.Row + 1), _currentCell.Column, shift, totalRows);
    }

    /// <summary>
    /// Moves the current cell one column to the left in on-screen order (<see cref="KumikoSource.DisplayColumns"/>:
    /// left-frozen, scrolling, right-frozen), skipping hidden columns. It stays put at the first column.
    /// </summary>
    /// <param name="shift">Whether Shift is held.</param>
    public void NavigateLeft(bool shift)
    {
        if (!_currentCell.IsValid) return;
        int display = Source.ToDisplayIndex(_currentCell.Column);
        int target = display < 0 ? Source.DisplayColumns.Count - 1 : display - 1;
        MoveToDisplayColumn(target, shift);
    }

    /// <summary>
    /// Moves the current cell one column to the right in on-screen order, skipping hidden columns. It stays
    /// put at the last column.
    /// </summary>
    /// <param name="shift">Whether Shift is held.</param>
    public void NavigateRight(bool shift)
    {
        if (!_currentCell.IsValid) return;
        int display = Source.ToDisplayIndex(_currentCell.Column);
        MoveToDisplayColumn(display < 0 ? 0 : display + 1, shift);
    }

    /// <summary>
    /// Moves the current cell to the first visible column in on-screen order, or to row 0 as well if Ctrl is
    /// held.
    /// </summary>
    /// <param name="totalRows">The number of visible rows.</param>
    /// <param name="shift">Whether Shift is held.</param>
    /// <param name="control">Whether Ctrl (or Command) is held.</param>
    public void NavigateHome(int totalRows, bool shift, bool control)
    {
        if (!_currentCell.IsValid) return;
        int column = Source.ToColumnIndex(0);
        MoveTo(control ? 0 : _currentCell.Row, column >= 0 ? column : _currentCell.Column, shift, totalRows);
    }

    /// <summary>
    /// Moves the current cell to the last visible column in on-screen order, or to the last row as well if
    /// Ctrl is held.
    /// </summary>
    /// <param name="totalRows">The number of visible rows.</param>
    /// <param name="shift">Whether Shift is held.</param>
    /// <param name="control">Whether Ctrl (or Command) is held.</param>
    public void NavigateEnd(int totalRows, bool shift, bool control)
    {
        if (!_currentCell.IsValid) return;
        int column = Source.ToColumnIndex(Source.DisplayColumns.Count - 1);
        MoveTo(control ? totalRows - 1 : _currentCell.Row, column >= 0 ? column : _currentCell.Column, shift, totalRows);
    }

    /// <summary>Moves within the current row to a display column; a position outside the visible columns does nothing.</summary>
    private void MoveToDisplayColumn(int displayIndex, bool shift)
    {
        int column = Source.ToColumnIndex(displayIndex);
        if (column < 0) return;
        MoveTo(_currentCell.Row, column, shift, 0);
    }

    /// <summary>Moves the current cell up by one page of rows.</summary>
    /// <param name="pageSize">The number of rows in a page.</param>
    /// <param name="totalRows">The number of visible rows.</param>
    /// <param name="shift">Whether Shift is held.</param>
    public void NavigatePageUp(int pageSize, int totalRows, bool shift)
    {
        if (!_currentCell.IsValid) return;
        MoveTo(Math.Max(0, _currentCell.Row - pageSize), _currentCell.Column, shift, totalRows);
    }

    /// <summary>Moves the current cell down by one page of rows.</summary>
    public void NavigatePageDown(int pageSize, int totalRows, bool shift)
    {
        if (!_currentCell.IsValid) return;
        MoveTo(Math.Min(totalRows - 1, _currentCell.Row + pageSize), _currentCell.Column, shift, totalRows);
    }

    private void MoveTo(int row, int col, bool shift, int totalRows)
    {
        if (SelectsCells)
        {
            MoveToCell(row, col, shift);
            return;
        }

        // In Multiple mode the keyboard moves focus only: Space toggles the row (Windows list convention).
        if (Mode == KumikoSelectionMode.Multiple)
        {
            SetCurrentCell(row, col);
            return;
        }

        if (!TrySetCurrentCell(row, col)) return;
        if (totalRows > 0)
            HandleRowSelectionByKey(_currentCell.Row, shift, false);
    }

    // ── View changes ──

    /// <summary>
    /// Follow a view change: selected items keep their selection at their new rows and drop out when no
    /// longer visible; the current cell and range anchor follow their rows and columns.
    /// </summary>
    private void OnViewChanged(object? sender, KumikoViewChangedEventArgs e)
    {
        if (Source.IsVirtualActive) FollowVirtualRows(e); // #360: the items of the rows change as they are loaded
        if (e.IsStructural)
        {
            _selectableCount = -1;
            if (!SelectsCells) Change(reason: null, () =>
            {
                _rows.Clear();
                foreach (var item in _items.ToArray())
                {
                    int row = ViewRowOf(e, item, _rowOfItem[item]);
                    if (row >= 0)
                    {
                        _rowOfItem[item] = row;
                        _rows.Add(row);
                    }
                    else
                    {
                        _items.Remove(item);
                        _rowOfItem.Remove(item);
                    }
                }
            });

            _anchorRow = _anchorKey != null ? ViewRowOf(e, _anchorKey, _anchorRow) : -1;
            if (_anchorRow < 0) _anchorKey = null;
        }
        if (SelectsCells) FollowCells(e);
        FollowCurrentCell(e);
        if (SelectsCells) ReportCellChange(e: e);
    }

    private void FollowCurrentCell(KumikoViewChangedEventArgs e)
    {
        if (_currentKey == null) return;
        var previousCell = _currentCell;
        int currentRow = e.IsStructural ? ViewRowOf(e, _currentKey, _currentCell.Row) : _currentCell.Row;
        if (currentRow < 0 && Source.FindShownAncestor(_currentKey) is { } ancestor && e.GetViewRow(ancestor) is var parentRow and >= 0)
        {
            _currentKey = ancestor; // a collapsed ancestor takes the current cell, so the keyboard keeps its place (#464)
            currentRow = parentRow;
        }
        if (currentRow < 0)
        {
            _currentKey = null;
            _currentColumn = null;
            _currentCell = CellPosition.Invalid;
            CurrentCellChanged?.Invoke(this, EventArgs.Empty);
            return;
        }

        // The column moves with column reorders; if it was removed, keep the index it had (clamped).
        int column = _currentColumn != null ? IndexOfColumn(_currentColumn) : -1;
        if (column < 0)
        {
            column = Math.Clamp(_currentCell.Column, 0, Math.Max(0, Source.Columns.Count - 1));
            _currentColumn = column < Source.Columns.Count ? Source.Columns[column] : null;
        }
        // A hidden column cannot hold the current cell: the nearest visible one, right first, takes it (#335)
        if (column >= 0 && column < Source.Columns.Count && !Source.Columns[column].IsShown &&
            Source.NearestVisibleColumnIndex(column) is var visible and >= 0)
        {
            column = visible;
            _currentColumn = Source.Columns[visible];
        }
        _currentCell = new CellPosition(currentRow, column);
        if (!previousCell.Equals(_currentCell)) CurrentCellChanged?.Invoke(this, EventArgs.Empty);
    }

    // ── Internals ──

    private bool IsDataRow(int row) => row >= 0 && row < Source.RowCount && !Source.IsNonDataRow(row);

    private int IndexOfColumn(KumikoColumn column)
    {
        var columns = Source.Columns;
        for (int i = 0; i < columns.Count; i++)
        {
            if (ReferenceEquals(columns[i], column)) return i;
        }
        return -1;
    }

    private void AddRow(int row)
    {
        if (!IsSelectableRow(row)) return;
        var item = Source.GetItem(row);
        if (_items.Add(item))
        {
            _rowOfItem[item] = row;
            _rows.Add(row);
        }
    }

    private void AddRange(int fromRow, int toRow)
    {
        int start = Math.Max(0, Math.Min(fromRow, toRow));
        int end = Math.Min(Source.RowCount - 1, Math.Max(fromRow, toRow));
        for (int row = Source.NextLoadedRow(start); row <= end; row = Source.NextLoadedRow(row + 1))
            AddRow(row);
    }

    private void ToggleRow(int row)
    {
        var item = Source.GetItem(row);
        if (_items.Contains(item)) RemoveItem(item);
        else AddRow(row);
    }

    private void RemoveItem(object item)
    {
        if (!_items.Remove(item)) return;
        if (_rowOfItem.Remove(item, out int row))
            _rows.Remove(row);
    }

    private void ClearItems()
    {
        _items.Clear();
        _rowOfItem.Clear();
        _rows.Clear();
    }

    /// <summary>
    /// Apply a change to the selected items and raise <see cref="SelectionChanged"/> with its delta, after asking
    /// <see cref="SelectionChanging"/>.
    /// </summary>
    /// <param name="reason">What asked for the change; null when it follows the view and cannot be canceled.</param>
    /// <param name="change">Changes the selected items and rows.</param>
    /// <returns><c>false</c> when a handler canceled the change and the selection is as it was.</returns>
    private bool Change(KumikoSelectionChangeReason? reason, Action change)
    {
        if (_raisingChanging && reason != null)
            throw new InvalidOperationException("The selection cannot be changed from a SelectionChanging handler.");

        var before = _items.ToArray();
        // Only a change that can be taken back needs the rows it started from
        bool ask = reason != null && SelectionChanging != null;
        var rowsBefore = ask || _canSelectItem != null ? Array.ConvertAll(before, item => _rowOfItem[item]) : null;
        try
        {
            change();
        }
        catch when (rowsBefore != null && reason != null)
        {
            RestoreItems(before, rowsBefore); // CanSelectItem threw halfway
            throw;
        }

        var removed = before.Where(item => !_items.Contains(item)).ToArray();
        var beforeSet = new HashSet<object>(before, ReferenceEqualityComparer.Instance);
        var added = _items.Where(item => !beforeSet.Contains(item)).ToArray();
        if (added.Length == 0 && removed.Length == 0) return true;

        if (ask)
        {
            var rowsAdded = Array.ConvertAll(added, item => _rowOfItem[item]);
            int version = Source.ViewVersion;
            RestoreItems(before, rowsBefore!);
            if (!AllowChange(added, removed, reason!.Value)) return false;

            foreach (var item in removed) RemoveItem(item);
            for (int i = 0; i < added.Length; i++)
            {
                // A handler that edited an item may have moved the rows
                int row = version == Source.ViewVersion ? rowsAdded[i] : Source.IndexOfRowKey(added[i]);
                if (IsDataRow(row) && _items.Add(added[i]))
                {
                    _rowOfItem[added[i]] = row;
                    _rows.Add(row);
                }
            }
        }

        Source.RowDetailsOrNull?.OnSelectionChanged(added, removed); // details that follow the selection (#341)
        SelectionChanged?.Invoke(this, new KumikoSelectionChangedEventArgs(
            added, removed, _rows.Order().ToArray(), _currentCell, reason ?? KumikoSelectionChangeReason.ViewChanged));
        return true;
    }
}
