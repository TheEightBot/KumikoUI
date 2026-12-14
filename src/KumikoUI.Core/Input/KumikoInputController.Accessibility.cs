using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Input;

/// <summary>
/// What an assistive technology asks of the grid (#456), without pointer coordinates. Each entry point takes the steps the tap,
/// drag or key it stands for takes (the same gates, the same commit of an open edit, the same events) and returns whether the
/// grid did it. A disabled grid does nothing.
/// </summary>
public sealed partial class KumikoInputController
{
    /// <summary>How far one Grow or Shrink moves a column's edge.</summary>
    internal const float AccessibleResizeStep = 16f;

    /// <summary>Makes a cell (or a group row) current and scrolls it into view, as an arrow key landing on it does.</summary>
    internal bool FocusCell(KumikoGridEngine grid, int row, int column)
    {
        if (!_isEnabled || !IsRow(grid.Source, row) || ColumnAt(grid.Source, column) is null) return false;
        if (_editSession is { IsEditing: true } editing && editing.EditCell == new CellPosition(row, column)) return true;
        if (!CommitEditBeforeViewChange(grid.Source, grid.Selection)) return false;
        grid.Selection.SetCurrentCell(row, column);
        EnsureCurrentCellVisible(grid.Scroll, grid.Selection, grid.Style, grid.Source.Columns, grid.Source);
        Redraw();
        return true;
    }

    /// <summary>A tap on a cell: it selects the row and runs, toggles or edits what one tap on the cell would.</summary>
    internal bool ActivateCell(KumikoGridEngine grid, int row, int column)
    {
        var (source, selection, scroll, style) = (grid.Source, grid.Selection, grid.Scroll, grid.Style);
        if (!_isEnabled || !IsDataRow(source, row) || ColumnAt(source, column) is not { } col) return false;

        if (col.ColumnType == KumikoColumnType.Selection) return ToggleSelectionBox(grid, row, column);
        if (!CommitEditBeforeViewChange(source, selection)) return false;

        selection.HandleRowSelection(row, shift: false, control: false);
        selection.CurrentCell = new CellPosition(row, column);
        EnsureCurrentCellVisible(scroll, selection, style, source.Columns, source);

        object item = source.GetItem(row);
        RowTapped?.Invoke(this, new RowTappedEventArgs(row, column, item));
        if (CellTapped != null)
        {
            var bounds = CellBounds(grid, row, column);
            CellTapped(this, new KumikoCellTappedEventArgs(row, column, col, item,
                ToControl(bounds.X + bounds.Width / 2), ToControl(bounds.Y + bounds.Height / 2), 1));
        }

        // A handler may have changed the rows: what follows acts on the cell that was asked for, or not at all
        if (IsDataRow(source, row) && ReferenceEquals(source.GetItem(row), item) && ReferenceEquals(ColumnAt(source, column), col))
        {
            if (IsHyperlink(col))
                ActivateHyperlink(source, row, col);
            else if (GetInteractiveRenderer(col) is { } interactive)
                interactive.OnCellActivate(source.GetCellValue(row, col));
            else if (CanToggleBooleanCell(new CellPosition(row, column), source))
                _editSession!.ToggleBooleanCell(row, column, col, source);
            else if (col.ColumnType != KumikoColumnType.Boolean && (GetEffectiveEditTriggers(col) & EditTrigger.SingleTap) != 0)
                TryBeginEdit(selection, source, scroll, style, null);
        }
        Redraw();
        return true;
    }

    /// <summary>A click on a row's box in a selection column.</summary>
    internal bool ToggleSelectionBox(KumikoGridEngine grid, int row, int column)
    {
        if (!_isEnabled || !IsDataRow(grid.Source, row) || grid.Selection.Mode == KumikoSelectionMode.None ||
            !CommitEditBeforeViewChange(grid.Source, grid.Selection))
            return false;
        grid.Selection.SetCurrentCell(row, CurrentColumnForBoxClick(grid.Selection, grid.Source, column));
        grid.Selection.HandleCheckBoxToggle(row, shift: false);
        Redraw();
        return true;
    }

    /// <summary>Selects a row: instead of the others, or added to or taken out of the selection.</summary>
    internal bool SelectRow(KumikoGridEngine grid, int row, KumikoSemanticActions how)
    {
        var selection = grid.Selection;
        if (!_isEnabled || !IsDataRow(grid.Source, row) || selection.Mode == KumikoSelectionMode.None ||
            !CommitEditBeforeViewChange(grid.Source, selection))
            return false;
        object item = grid.Source.GetItem(row);
        switch (how)
        {
            case KumikoSemanticActions.AddToSelection: selection.Select(item); break;
            case KumikoSemanticActions.RemoveFromSelection: selection.Deselect(item); break;
            default: selection.SetSelectedItems([item]); break;
        }
        Redraw();
        return true;
    }

    /// <summary>Toggles an editable Boolean cell.</summary>
    internal bool ToggleCell(KumikoGridEngine grid, int row, int column)
    {
        var cell = new CellPosition(row, column);
        if (!_isEnabled || !CanToggleBooleanCell(cell, grid.Source) || !CommitEditBeforeViewChange(grid.Source, grid.Selection))
            return false;
        grid.Selection.SetCurrentCell(row, column);
        _editSession!.ToggleBooleanCell(row, column, grid.Source.Columns[column], grid.Source);
        Redraw();
        return true;
    }

    /// <summary>Whether an editor can open on a cell.</summary>
    internal bool CanEditCell(KumikoSource source, int row, int column) =>
        IsDataRow(source, row) && ColumnAt(source, column) is { } col && col.ColumnType != KumikoColumnType.Boolean &&
        CanEditFromRowMenu(col) && !_editSession!.IsCellReadOnly(source.GetItem(row), col);

    /// <summary>Whether a Boolean cell can be toggled.</summary>
    internal bool CanToggleCell(KumikoSource source, int row, int column) =>
        CanToggleBooleanCell(new CellPosition(row, column), source);

    /// <summary>Opens the editor of a cell, as F2 does. True when it is open afterwards.</summary>
    internal bool BeginEditCell(KumikoGridEngine grid, int row, int column)
    {
        if (!_isEnabled || !CanEditCell(grid.Source, row, column)) return false;
        if (_editSession!.IsEditing && _editSession.EditCell == new CellPosition(row, column)) return true;
        return FocusCell(grid, row, column) && TryBeginEdit(grid.Selection, grid.Source, grid.Scroll, grid.Style, null);
    }

    /// <summary>
    /// Types a value into a cell and commits it. A value the editor cannot take, or one validation refuses, is not written:
    /// the first closes the editor again when this call opened it, the second leaves it open with its message.
    /// </summary>
    internal bool SetCellText(KumikoGridEngine grid, int row, int column, string? text, double number)
    {
        bool wasEditing = _editSession is { IsEditing: true } open && open.EditCell == new CellPosition(row, column);
        if (!BeginEditCell(grid, row, column) || _editSession?.ActiveEditor is not { } editor) return false;
        if (!SetEditorText(editor, text, number, grid.Source))
        {
            if (!wasEditing) CancelCellEdit(grid);
            return false;
        }
        return CommitCellEdit(grid);
    }

    /// <summary>Writes a value into an open editor as the user's own edit. False when the editor cannot take it.</summary>
    private static bool SetEditorText(DrawnComponent editor, string? text, double number, KumikoSource source)
    {
        var culture = source.Comparer.Culture;
        switch (editor)
        {
            case ITextInputSession session:
                return DrawnSemanticItem.ReplaceText(session, text ?? number.ToString(culture));
            case DrawnNumericUpDown numeric:
                if (numeric.IsReadOnly) return false;
                if (text != null && !double.TryParse(text, System.Globalization.NumberStyles.Any, culture, out number)) return false;
                numeric.Value = number;
                return true;
            case DrawnComboBox combo when text != null:
                for (int i = 0; i < combo.Items.Count; i++)
                {
                    if (!SameText(combo.Items[i].DisplayText, text)) continue;
                    combo.SelectedIndex = i;
                    return true;
                }
                return false;
            case DrawnScrollPicker picker when text != null:
                for (int i = 0; i < picker.Items.Count; i++)
                {
                    if (!SameText(picker.Items[i], text)) continue;
                    picker.SelectedIndex = i;
                    return true;
                }
                return false;
            case DrawnDatePicker picker when text != null:
                if (string.IsNullOrWhiteSpace(text))
                {
                    picker.SelectedDate = null;
                    return true;
                }
                if (!DateTime.TryParse(text, culture, System.Globalization.DateTimeStyles.None, out var date) ||
                    date.Date < picker.MinDate?.Date || date.Date > picker.MaxDate?.Date)
                    return false;
                picker.SelectedDate = date;
                return true;
            default:
                return false;
        }

        bool SameText(string a, string b) => culture.CompareInfo.Compare(a, b, System.Globalization.CompareOptions.IgnoreCase) == 0;
    }

    /// <summary>Commits the open edit. False when there is none or the value was refused.</summary>
    internal bool CommitCellEdit(KumikoGridEngine grid) =>
        _editSession is { IsEditing: true } && CommitEditBeforeViewChange(grid.Source, grid.Selection);

    /// <summary>Cancels the open edit.</summary>
    internal bool CancelCellEdit(KumikoGridEngine grid)
    {
        if (_editSession is not { IsEditing: true }) return false;
        _editSession.CancelEdit();
        grid.Selection.IsEditing = false;
        Redraw();
        return true;
    }

    /// <summary>A tap on a column header: sorts, or checks all rows in a selection column.</summary>
    internal bool ActivateHeader(KumikoGridEngine grid, int column)
    {
        var (source, selection) = (grid.Source, grid.Selection);
        if (!_isEnabled || ColumnAt(source, column) is not { } col) return false;
        if (col.ColumnType == KumikoColumnType.Selection)
        {
            if (!selection.HasCheckAll || !CommitEditBeforeViewChange(source, selection) || !selection.ToggleCheckAll()) return false;
            CheckAllToggled?.Invoke(this, new KumikoCheckAllToggledEventArgs(selection.CheckAllState == true));
            Redraw();
            return true;
        }

        var bounds = HeaderBounds(col, grid.Scroll, grid.Style, source);
        return ActivateColumnHeader(col, column, InputModifiers.None, bounds.X + col.Width / 2, bounds.Y + bounds.Height / 2, selection, source);
    }

    /// <summary>Sorts by a column as a tap on its header does, also when the tap selects the column instead.</summary>
    internal bool SortByHeader(KumikoGridEngine grid, int column)
    {
        if (!_isEnabled || !AllowSorting || ColumnAt(grid.Source, column) is not { AllowSorting: true, IsChrome: false } col ||
            !CommitEditBeforeViewChange(grid.Source, grid.Selection)) return false;
        grid.Source.ToggleSort(col);
        var bounds = HeaderBounds(col, grid.Scroll, grid.Style, grid.Source);
        HeaderTapped?.Invoke(this, new KumikoHeaderTappedEventArgs(column, col, ToControl(bounds.X + col.Width / 2),
            ToControl(bounds.Y + bounds.Height / 2), InputModifiers.None));
        Redraw();
        return true;
    }

    /// <summary>A tap on a header's filter icon.</summary>
    internal bool OpenColumnFilter(KumikoGridEngine grid, int column)
    {
        if (!_isEnabled || ColumnAt(grid.Source, column) is not { } col || !CanFilter(col) ||
            !CommitEditBeforeViewChange(grid.Source, grid.Selection))
            return false;
        KumikoScroller.ScrollToColumn(grid.Scroll, grid.Source, grid.Style, column);
        ShowFilterPopup(col, column, grid.Scroll, grid.Style, grid.Source);
        return true;
    }

    /// <summary>Whether a column's filter popup can open.</summary>
    internal bool CanFilter(KumikoColumn column) =>
        AllowFiltering && column.AllowFiltering && column.ColumnType != KumikoColumnType.Selection;

    /// <summary>The column menu, or a row's menu when <paramref name="row"/> is not negative; only while the menu is on.</summary>
    internal bool ShowMenuFor(KumikoGridEngine grid, int row, int column)
    {
        if (!_isEnabled) return false;
        if (row < 0)
        {
            if (!IsColumnMenuEnabled || ColumnAt(grid.Source, column) is not { } col) return false;
            KumikoScroller.ScrollToColumn(grid.Scroll, grid.Source, grid.Style, column);
            return ShowColumnMenu(col, grid.Scroll, grid.Selection, grid.Style, grid.Source);
        }
        return IsRowMenuEnabled && FocusCell(grid, row, column) &&
               TryOpenRowMenuFromKeyboard(grid.Scroll, grid.Selection, grid.Style, grid.Source);
    }

    /// <summary>
    /// Where a column would go when moved by one place on screen within its pane, as an index into
    /// <see cref="KumikoSource.Columns"/>; -1 when it cannot move.
    /// </summary>
    internal static int MoveTarget(KumikoSource source, int column, int direction)
    {
        if (ColumnAt(source, column) is not { AllowReorder: true } col) return -1;
        int display = source.GetDisplayIndex(col);
        int target = display + direction;
        var shown = source.DisplayColumns;
        return display < 0 || target < 0 || target >= shown.Count || shown[target].FreezeMode != col.FreezeMode
            ? -1
            : source.ToColumnIndex(target);
    }

    /// <summary>Moves a column by one place, as dropping its dragged header there does.</summary>
    internal bool MoveColumn(KumikoGridEngine grid, int column, int direction)
    {
        var source = grid.Source;
        int to = _isEnabled ? MoveTarget(source, column, direction) : -1;
        if (to < 0 || !CommitEditBeforeViewChange(source, grid.Selection)) return false;

        var col = source.Columns[column];
        int before = source.GetDisplayIndex(col);
        // The host applies the move, so it can keep its own column list in step; without one the source does
        if (ColumnReordered != null) ColumnReordered(this, new KumikoColumnReorderedEventArgs(column, to, col));
        else source.ReorderColumn(column, to);
        Redraw();
        return source.GetDisplayIndex(col) != before;
    }

    /// <summary>Makes a column wider or narrower by one step, as dragging its edge does.</summary>
    internal bool ResizeColumn(KumikoGridEngine grid, int column, int direction)
    {
        if (!_isEnabled || ColumnAt(grid.Source, column) is not { } col || !KumikoHitTester.IsResizable(col)) return false;
        float width = Math.Max(col.MinWidth, Math.Min(col.Width + direction * AccessibleResizeStep, col.MaxWidth));
        if (Math.Abs(width - col.Width) < 0.01f) return false;
        col.ApplyUserWidth(width);
        ColumnResized?.Invoke(this, new ColumnResizedEventArgs(column, col));
        Redraw();
        return true;
    }

    /// <summary>Whether rows can be dragged, and the row can move one place in <paramref name="direction"/>.</summary>
    internal static bool CanMoveRow(KumikoSource source, KumikoStyle style, int row, int direction) =>
        (style.AllowRowDragDrop || style.ShowRowDragHandle) && source.CanDragRows && IsDataRow(source, row) && IsDataRow(source, row + direction);

    /// <summary>Moves a row by one place, as dropping the dragged row there does.</summary>
    internal bool MoveRow(KumikoGridEngine grid, int row, int direction)
    {
        var source = grid.Source;
        if (!_isEnabled || !CanMoveRow(source, grid.Style, row, direction) ||
            !CommitEditBeforeViewChange(source, grid.Selection))
            return false;
        object item = source.GetItem(row);
        FinishRowReorder(row, row + direction, source);
        Redraw();
        return row + direction < source.RowCount && ReferenceEquals(source.GetItem(row + direction), item);
    }

    /// <summary>Expands or collapses a group, as a tap on its header does. False when it already is.</summary>
    internal bool SetGroupExpanded(KumikoGridEngine grid, int row, bool expanded)
    {
        var source = grid.Source;
        if (!_isEnabled || source.GetGroupHeaderInfo(row) is not { } group || group.IsExpanded == expanded ||
            !CommitEditBeforeViewChange(source, grid.Selection))
            return false;
        int rowsBefore = source.RowCount;
        ToggleTappedGroup(source, grid.Scroll, grid.Style, row);
        if (CanAnimate(grid.Style)) _animations.StartGroupToggle(row, source.RowCount - rowsBefore);
        Redraw();
        return true;
    }

    /// <summary>A tap on a group panel chip: reverses the group's order, or removes the grouping.</summary>
    internal bool ActivateChip(KumikoGridEngine grid, int group, bool remove)
    {
        if (!_isEnabled || group < 0 || group >= grid.Source.GroupDescriptions.Count ||
            !CommitEditBeforeViewChange(grid.Source, grid.Selection))
            return false;
        ApplyChipTap(remove ? HitRegion.GroupPanelChipRemove : HitRegion.GroupPanelChip, group, grid.Selection, grid.Source);
        return true;
    }

    /// <summary>Whether the load-more row is a button now.</summary>
    internal static bool CanLoadMore(KumikoSource source) => IsLoadMoreRowActionable(source);

    /// <summary>A tap on the load-more row.</summary>
    internal bool ActivateLoadMore(KumikoGridEngine grid)
    {
        if (!_isEnabled || !IsLoadMoreRowActionable(grid.Source)) return false;
        TapLoadMoreRow(grid.Source);
        return true;
    }

    /// <summary>Runs one button of an action-button cell.</summary>
    internal bool ActivateCellButton(KumikoGridEngine grid, int row, int column, int button)
    {
        if (!_isEnabled || !IsDataRow(grid.Source, row) ||
            ColumnAt(grid.Source, column) is not { } col || GetInteractiveRenderer(col) is not ActionButtonsCellRenderer cell ||
            button < 0 || button >= cell.Buttons.Count || !FocusCell(grid, row, column))
            return false;
        bool ran = ActionButtonPainter.TryInvoke(cell.Buttons[button], grid.Source.GetCellValue(row, col));
        Redraw();
        return ran;
    }

    /// <summary>The cells an action-button column draws its buttons in, as drawn.</summary>
    internal static KumikoRect InteractiveBounds(KumikoGridEngine grid, int row, int column) =>
        GetInteractiveCellBounds(row, column, grid.Scroll, grid.Style, grid.Source);

    /// <summary>The action buttons a column's cells show, or null.</summary>
    internal static ActionButtonsCellRenderer? ActionButtonsOf(KumikoColumn column) =>
        GetInteractiveRenderer(column) as ActionButtonsCellRenderer;

    /// <summary>Scrolls the rows by one page. False at the end.</summary>
    internal bool ScrollPage(KumikoGridEngine grid, int direction)
    {
        if (!_isEnabled) return false;
        var scroll = grid.Scroll;
        float page = KumikoScroller.GetScrollableRowsViewportHeight(scroll, grid.Style, grid.Source);
        float before = scroll.OffsetY;
        scroll.ScrollBy(0, direction * Math.Max(grid.Style.RowHeight, page - grid.Style.RowHeight));
        if (InertialScroller.IsZero(scroll.OffsetY - before)) return false;
        Redraw();
        return true;
    }

    internal static bool IsHyperlink(KumikoColumn column) => GetInteractiveRenderer(column) is HyperlinkCellRenderer;

    /// <summary>Expands or collapses the node of a row. False when it is as asked for already, or a handler canceled.</summary>
    internal bool SetTreeRowExpanded(KumikoGridEngine grid, int row, bool expanded) =>
        _isEnabled && SetTreeRowExpanded(row, expanded, grid.Selection, grid.Style, grid.Source);

    /// <summary>Clears the filters as the filter panel's button does.</summary>
    internal bool ClearFilters(KumikoGridEngine grid)
    {
        if (!_isEnabled || !CanClearFromPanel(grid.Style, grid.Source)) return false;
        ClearFiltersFromPanel(grid.Selection, grid.Source);
        return !grid.Source.IsFiltered;
    }

    // ── Filter row ───────────────────────────────────────────────

    /// <summary>A tap on a cell of the filter row: opens its editor, or goes on to the next Boolean filter.</summary>
    internal bool ActivateFilterRowCell(KumikoGridEngine grid, int column)
    {
        var (scroll, selection, style, source) = (grid.Scroll, grid.Selection, grid.Style, grid.Source);
        if (!_isEnabled || ColumnAt(source, column) is not { } col || !HasFilterCell(col, source) ||
            !CommitEditBeforeViewChange(source, selection) || !FocusFilterRow(col, scroll, style, source)) return false;
        if (FilterRowCells.KindOf(col, AllowFiltering) != FilterRowCellKind.Boolean)
            return BeginFilterRowEdit(col, scroll, selection, style, source);
        ToggleBooleanFilter(col, source);
        return true;
    }

    /// <summary>Filters by a text as if it had been typed into the filter row's cell. False when it is no value for the column.</summary>
    internal bool SetFilterRowText(KumikoGridEngine grid, int column, string? text, double number)
    {
        if (!_isEnabled || ColumnAt(grid.Source, column) is not { } col ||
            !BeginFilterRowEdit(col, grid.Scroll, grid.Selection, grid.Style, grid.Source) || _filterRowEditor is not { } editor) return false;
        if (!SetEditorText(editor, text, number, grid.Source))
        {
            EndFilterRowEdit(apply: false, grid.Source);
            return false;
        }
        _filterRowEdited = true;
        if (!ApplyFilterRowEditor(grid.Source)) return false; // stays open with its error
        EndFilterRowEdit(apply: false, grid.Source);
        return true;
    }

    // ── New-item row ─────────────────────────────────────────────

    /// <summary>Starts an item in the new-item row, as a tap on it does.</summary>
    internal bool ActivateNewRow(KumikoGridEngine grid)
    {
        var (scroll, selection, style, source) = (grid.Scroll, grid.Selection, grid.Style, grid.Source);
        return _isEnabled && _editSession is { IsNewItemPending: false } && source.IsNewRowShown &&
               CommitEditBeforeViewChange(source, selection) && FocusNewRow(scroll, selection, style, source) &&
               BeginNewItem(null, scroll, selection, style, source);
    }

    /// <summary>Whether a cell of the item being added takes a value.</summary>
    internal bool CanEditNewRowCell(KumikoSource source, KumikoColumn column) =>
        _editSession is { PendingNewItem: { } item } session && !session.IsCellReadOnly(item, column) && column.HasWriteTarget &&
        !column.IsChrome && GetInteractiveRenderer(column) == null;

    /// <summary>Goes to a cell of the item being added, and opens its editor or toggles its box.</summary>
    internal bool ActivateNewRowCell(KumikoGridEngine grid, int column, bool openEditor, bool toggle)
    {
        var (scroll, selection, style, source) = (grid.Scroll, grid.Selection, grid.Style, grid.Source);
        if (!_isEnabled || _editSession is not { IsNewItemPending: true } session || ColumnAt(source, column) is not { } col ||
            !CanEditNewRowCell(source, col)) return false;
        if (session.IsEditing)
        {
            if (session.EditCell == new CellPosition(NewRowLayout.RowIndex, column)) return true;
            if (!CommitNewRowCell(session, selection, source)) return false;
        }
        MoveToNewRowCell(column, openEditor, null, scroll, selection, style, source);
        if (toggle && col.ColumnType == KumikoColumnType.Boolean)
        {
            session.ToggleBooleanCell(NewRowLayout.RowIndex, column, col, source);
            Redraw();
        }
        return true;
    }

    /// <summary>Puts a text into a cell of the item being added.</summary>
    internal bool SetNewRowText(KumikoGridEngine grid, int column, string? text, double number)
    {
        if (!ActivateNewRowCell(grid, column, openEditor: true, toggle: false) || _editSession is not { ActiveEditor: { } editor } session) return false;
        if (SetEditorText(editor, text, number, grid.Source)) return CommitNewRowCell(session, grid.Selection, grid.Source);
        CancelCellEdit(grid);
        return false;
    }

    /// <summary>Commits the open cell of the item being added, which goes on being entered.</summary>
    internal bool CommitNewRowCell(KumikoGridEngine grid) =>
        _editSession is { IsNewItemPending: true, IsEditing: true } session && CommitNewRowCell(session, grid.Selection, grid.Source);

    /// <summary>Adds the item being entered. False when it was refused.</summary>
    internal bool CommitNewRow(KumikoGridEngine grid)
    {
        if (!_isEnabled || _editSession is not { IsNewItemPending: true } session) return false;
        if (session.IsEditing && !CommitNewRowCell(session, grid.Selection, grid.Source)) return false;
        bool added = session.CommitRowEdit(grid.Source);
        ShowNewRowAfterCommit(session, grid.Scroll, grid.Selection, grid.Style, grid.Source);
        return added;
    }

    /// <summary>Drops the item being entered.</summary>
    internal bool CancelNewRow(KumikoGridEngine grid)
    {
        if (_editSession is not { IsNewItemPending: true } session) return false;
        session.CancelRowEdit(grid.Source);
        grid.Selection.IsEditing = session.IsEditing;
        Redraw();
        return !session.IsNewItemPending;
    }

    /// <summary>Asks for a frame after the accessibility tree scrolled or closed something itself.</summary>
    internal void RequestRedraw() => Redraw();

    private static KumikoRect CellBounds(KumikoGridEngine grid, int row, int column) =>
        GetCellScreenBounds(row, column, grid.Scroll, grid.Style, grid.Source.Columns,
            KumikoGridGeometry.Compute(grid.Style, grid.Source).GroupPanelHeight,
            KumikoGridGeometry.Compute(grid.Style, grid.Source).TopBandsHeight, grid.Source);

    private static bool IsRow(KumikoSource source, int row) => row >= 0 && row < source.RowCount;
}
