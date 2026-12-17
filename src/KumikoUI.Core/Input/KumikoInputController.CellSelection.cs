using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

/// <summary>
/// Pointer gestures and keys of the cell units (#336, <see cref="KumikoSelectionModel.Unit"/>): selecting on the press,
/// drag-select with edge autoscroll, the touch long press that extends, whole columns and rows, and the extend keys.
/// With <see cref="KumikoSelectionUnit.Row"/> nothing here runs.
/// </summary>
/// <remarks>
/// In <see cref="KumikoSelectionMode.Extended"/> mode a mouse or pen drag on the cells selects: it does not pan, and it
/// does not start a row drag (<see cref="KumikoStyle.AllowRowDragDrop"/> then works from the drag handle and by a touch
/// long press). A finger still pans, swipes and selects on the release. In the other modes a drag keeps its meaning.
/// </remarks>
public sealed partial class KumikoInputController
{
    private enum CellGesture
    {
        None,

        /// <summary>A mouse or pen press selected a cell; a move past the threshold extends from it.</summary>
        Pressed,

        /// <summary>The press would have to close an open edit that refused to: the rest of it does nothing.</summary>
        Refused,

        /// <summary>A touch long press holds a cell: moving extends from it, lifting asks for the context menu.</summary>
        Held,

        /// <summary>The range follows the pointer.</summary>
        Dragging,
    }

    private CellGesture _cellGesture;
    private CellPosition _cellGestureCell = CellPosition.Invalid; // where it started
    private float _cellDragX, _cellDragY;                         // the pointer now, for the frames that only scroll

    // Whether the drag has been over the scrolling columns (rows): a frozen pane then counts as outside them, so moving
    // onto it scrolls until there is nothing left to scroll, and only then takes its cells.
    private bool _cellDragInScrollingColumns, _cellDragInScrollingRows;

    // What the drag works on, for UpdateAutoScroll
    private (KumikoSelectionModel Selection, KumikoStyle Style, KumikoSource Source)? _cellDrag;

    /// <summary>Whether a drag is selecting cells; the hosts announce the selection when it ends.</summary>
    internal bool IsSelectingCells => _cellGesture == CellGesture.Dragging;

    /// <summary>
    /// Whether a long press holds a header or a cell, or extends a range from one: its release opens the menu or ends the
    /// range, so a host must send that release instead of canceling the press.
    /// </summary>
    internal bool HoldsLongPress => _headerLongPressColumn >= 0 || _cellGesture is CellGesture.Held or CellGesture.Dragging;

    private static bool DragSelects(KumikoSelectionModel selection) =>
        selection.SelectsCells && selection.Mode == KumikoSelectionMode.Extended;

    /// <summary>A press on a cell with a mouse or a pen selects it at once, so a drag can grow from it.</summary>
    private void BeginCellGesture(KumikoPointerEventArgs e, KumikoHitTestResult hit, KumikoSelectionModel selection, KumikoSource dataSource)
    {
        if (hit.Region != HitRegion.Cell || hit.RowIndex < 0 || e.DeviceType == KumikoPointerDeviceType.Touch ||
            hit.Column?.ColumnType == KumikoColumnType.Selection || !DragSelects(selection))
            return;

        _cellGestureCell = new CellPosition(hit.RowIndex, hit.ColumnIndex);
        if (!CommitEditBeforeViewChange(dataSource, selection, hit.RowIndex)) // a row edit goes on in its own cells (#351)
        {
            _cellGesture = CellGesture.Refused;
            return;
        }
        _cellGesture = CellGesture.Pressed;
        selection.HandleCellSelection(hit.RowIndex, hit.ColumnIndex, (e.Modifiers & InputModifiers.Shift) != 0, e.HasCommand);
        Redraw();
    }

    /// <summary>The moves of a press that selects. Returns whether the move was used.</summary>
    private bool TryMoveCellGesture(KumikoPointerEventArgs e, ScrollState scroll, KumikoSelectionModel selection,
        KumikoStyle style, KumikoSource dataSource)
    {
        if (_cellGesture == CellGesture.None) return false;
        e.Handled = true;
        if (_cellGesture == CellGesture.Refused) return true;

        if (!IsSelectingCells)
        {
            float dx = e.X - _pressOriginX, dy = e.Y - _pressOriginY;
            if (MathF.Sqrt(dx * dx + dy * dy) <= DragThreshold) return true;
            if (!DragSelects(selection)) // an event handler changed the selection's unit or mode
            {
                EndCellGesture();
                return true;
            }

            // A held cell that was selected kept the selection for the context menu: now the range starts from it
            if (_cellGesture == CellGesture.Held && selection.Anchor != _cellGestureCell)
                selection.HandleCellSelection(_cellGestureCell.Row, _cellGestureCell.Column, false, false);
            _cellGesture = CellGesture.Dragging;
            _cellDrag = (selection, style, dataSource);
            _cellDragInScrollingRows = !dataSource.IsFixedRow(_cellGestureCell.Row);
            _cellDragInScrollingColumns = ColumnAt(dataSource, _cellGestureCell.Column)?.Pane == ColumnFreezeMode.None;
        }

        (_cellDragX, _cellDragY) = (e.X, e.Y);
        ExtendToPointer(scroll);
        UpdateCellAutoScroll(scroll);
        return true;
    }

    /// <summary>The release of a press that selected. Returns whether the release is used up.</summary>
    private bool TryEndCellGesture(KumikoPointerEventArgs e, ScrollState scroll, KumikoSelectionModel selection,
        KumikoStyle style, KumikoSource dataSource)
    {
        var gesture = _cellGesture;
        if (gesture is CellGesture.None or CellGesture.Pressed) return false; // a click: the release does the rest

        var cell = _cellGestureCell;
        EndCellGesture();
        e.Handled = true;
        if (gesture == CellGesture.Dragging) AnnounceSelectedCells(selection, dataSource);
        if (gesture == CellGesture.Held)
        {
            var hit = _hitTester.HitTest(e.X, e.Y, scroll, style, dataSource.Columns, dataSource.RowCount, dataSource, e.DeviceType);
            if (hit.Region == HitRegion.Cell && hit.RowIndex == cell.Row && hit.ColumnIndex == cell.Column)
                RequestContext(KumikoContextTrigger.LongPress, e, hit, selection, dataSource, scroll, style);
        }
        Redraw();
        return true;
    }

    private void EndCellGesture()
    {
        if (IsSelectingCells) _autoScrollVelocityX = _autoScrollVelocityY = 0;
        _cellGesture = CellGesture.None;
        _cellGestureCell = CellPosition.Invalid;
        _cellDrag = null;
    }

    /// <summary>
    /// A click on a cell selects, unless the press did already. Returns <c>false</c> when the click only selects: with
    /// Shift, Ctrl or Cmd it never toggles a check box, opens an editor or runs a button.
    /// </summary>
    private bool SelectClickedCell(KumikoPointerEventArgs e, KumikoHitTestResult hit, KumikoSelectionModel selection)
    {
        bool shift = (e.Modifiers & InputModifiers.Shift) != 0;
        if (!selection.SelectsCells)
        {
            selection.HandleRowSelection(hit.RowIndex, shift, (e.Modifiers & InputModifiers.Control) != 0);
            selection.CurrentCell = new CellPosition(hit.RowIndex, hit.ColumnIndex);
            return true;
        }

        bool selectedByPress = _cellGesture == CellGesture.Pressed && _cellGestureCell == new CellPosition(hit.RowIndex, hit.ColumnIndex);
        EndCellGesture();
        if (!selectedByPress) selection.HandleCellSelection(hit.RowIndex, hit.ColumnIndex, shift, e.HasCommand);
        if (!shift && !e.HasCommand) return true;
        _lastTapToggledCell = CellPosition.Invalid;
        return false;
    }

    /// <summary>
    /// A touch long press on a cell selects it and holds it: moving the finger extends the range, lifting it asks for the
    /// context menu. Returns whether it took the long press.
    /// </summary>
    private bool TryHoldCell(KumikoPointerEventArgs e, KumikoHitTestResult hit, KumikoSelectionModel selection, KumikoSource dataSource)
    {
        if (e.DeviceType != KumikoPointerDeviceType.Touch || hit.Region != HitRegion.Cell || hit.RowIndex < 0 ||
            hit.Column?.ColumnType == KumikoColumnType.Selection || !DragSelects(selection) || !IsDataRow(dataSource, hit.RowIndex))
            return false;

        e.Handled = true;
        _cellGestureCell = new CellPosition(hit.RowIndex, hit.ColumnIndex);
        _cellGesture = CommitEditBeforeViewChange(dataSource, selection, hit.RowIndex) ? CellGesture.Held : CellGesture.Refused;
        if (_cellGesture == CellGesture.Refused) return true;

        if (!selection.IsCellSelected(hit.RowIndex, hit.ColumnIndex))
            selection.HandleCellSelection(hit.RowIndex, hit.ColumnIndex, false, false);
        RequestHaptic(KumikoHapticKind.LongPress, e.DeviceType);
        Redraw();
        return true;
    }

    // ── Dragging ──

    /// <summary>Extends the active range to the cell under the pointer, or the nearest one when it is outside the cells.</summary>
    private void ExtendToPointer(ScrollState scroll)
    {
        if (_cellDrag is not { } drag) return;
        var (selection, style, source) = drag;
        int row = RowUnderDrag(scroll, style, source), column = ColumnUnderDrag(scroll, style, source);

        // A group row cannot end a range: take the last data row on the way to it
        int anchorRow = selection.Anchor.Row;
        bool loaded = row < 0 || source.IsRowLoaded(row); // the range may end on a row that is still to come (#360)
        while (loaded && row >= 0 && row != anchorRow && source.IsNonDataRow(row)) row += anchorRow > row ? 1 : -1;
        if (row < 0 || column < 0 || loaded && !IsDataRow(source, row)) return;

        selection.ExtendActiveRange(row, column);
        Redraw();
    }

    private int RowUnderDrag(ScrollState scroll, KumikoStyle style, KumikoSource source)
    {
        float top = RowDragGeometry.DataAreaTop(style, source), scrollTop = RowDragGeometry.ScrollableTop(style, source);
        float bottom = RowDragGeometry.RowsBottom(scroll, style, source);
        _cellDragInScrollingRows |= _cellDragY >= scrollTop;
        if (_cellDragInScrollingRows && scroll.OffsetY > 0) top = scrollTop;
        return RowDragGeometry.RowAt(Math.Clamp(_cellDragY, top, Math.Max(top, bottom - 1)), scroll, style, source);
    }

    private int ColumnUnderDrag(ScrollState scroll, KumikoStyle style, KumikoSource source)
    {
        var columns = source.Columns;
        ColumnDragGeometry.ScrollingPaneBounds(columns, scroll, style, out float left, out float right);
        bool inLeftPane = _cellDragX < left, inRightPane = _cellDragX >= right;
        _cellDragInScrollingColumns |= !inLeftPane && !inRightPane;

        var pane = ColumnFreezeMode.None;
        if (inLeftPane && (!_cellDragInScrollingColumns || scroll.OffsetX <= 0)) pane = ColumnFreezeMode.Left;
        else if (inRightPane && (!_cellDragInScrollingColumns || scroll.OffsetX >= scroll.MaxOffsetX)) pane = ColumnFreezeMode.Right;
        float x = pane == ColumnFreezeMode.None ? Math.Clamp(_cellDragX, left, Math.Max(left, right - 1)) : _cellDragX;

        int column = ColumnInPane(pane, x, scroll, style, source);
        return column >= 0 || pane == ColumnFreezeMode.None ? column
            : ColumnInPane(ColumnFreezeMode.None, Math.Clamp(x, left, Math.Max(left, right - 1)), scroll, style, source);
    }

    /// <summary>The last column of a pane that starts at or left of <paramref name="x"/>, else its first; -1 without columns.</summary>
    private static int ColumnInPane(ColumnFreezeMode pane, float x, ScrollState scroll, KumikoStyle style, KumikoSource source)
    {
        int found = -1;
        for (int display = 0; display < source.DisplayColumns.Count; display++)
        {
            if (source.DisplayColumns[display].Pane != pane) continue;
            int column = source.ToColumnIndex(display);
            if (found >= 0 && ColumnDragGeometry.ScreenLeft(source.Columns, column, scroll, style) > x) break;
            found = column;
        }
        return found;
    }

    /// <summary>
    /// The speed the grid scrolls at while the pointer is near or beyond the edge of the scrolling cells: the bands of a
    /// row drag (<see cref="ScrollSettings.AutoScrollEdgeSize"/>), moved mostly outside the cells for a mouse or a pen so
    /// that selecting along the last visible row or column does not scroll. A finger cannot leave the screen, so its
    /// bands stay inside.
    /// </summary>
    private void UpdateCellAutoScroll(ScrollState scroll)
    {
        if (_cellDrag is not { } drag) return;
        var (_, style, source) = drag;
        float shift = _pressDeviceType == KumikoPointerDeviceType.Touch ? 0 : _inertialScroller.Settings.AutoScrollEdgeSize * 0.75f;
        ColumnDragGeometry.ScrollingPaneBounds(source.Columns, scroll, style, out float left, out float right);
        _autoScrollVelocityX = _cellDragInScrollingColumns
            ? ComputeAutoScrollVelocity(_cellDragX, left - shift, right + shift, scroll.OffsetX, scroll.MaxOffsetX) : 0;
        _autoScrollVelocityY = _cellDragInScrollingRows
            ? ComputeAutoScrollVelocity(_cellDragY, RowDragGeometry.ScrollableTop(style, source) - shift,
                RowDragGeometry.RowsBottom(scroll, style, source) + shift, scroll.OffsetY, scroll.MaxOffsetY) : 0;
    }

    /// <summary>One frame of autoscroll during a drag-select: scrolls and extends to the cell now under the pointer.</summary>
    private bool StepCellAutoScroll(ScrollState scroll, float seconds)
    {
        float oldX = scroll.OffsetX, oldY = scroll.OffsetY;
        scroll.ScrollBy(_autoScrollVelocityX * seconds, _autoScrollVelocityY * seconds);
        bool moved = scroll.OffsetX != oldX || scroll.OffsetY != oldY;
        if (moved) ExtendToPointer(scroll);
        UpdateCellAutoScroll(scroll); // 0 at the content edge
        return moved && IsAutoScrolling;
    }

    // ── Headers and the row strip ──

    /// <summary>Whether a click on the header above the row strip selects everything.</summary>
    private static bool HasSelectAllCorner(KumikoSelectionModel selection) =>
        selection.SelectsCells && selection.Mode is KumikoSelectionMode.Extended or KumikoSelectionMode.Multiple;

    /// <summary>
    /// The release of a click on the corner above the row strip (everything is selected) or on the strip (the row is).
    /// </summary>
    private bool TryHandleStripRelease(KumikoPointerEventArgs e, KumikoHitTestResult hit, KumikoSelectionModel selection, KumikoSource dataSource)
    {
        if (!selection.SelectsCells || hit.Region is not (HitRegion.SelectAllCorner or HitRegion.RowDragHandle)) return false;
        e.Handled = true;
        if (_pressRegion != hit.Region || _pressRowIndex != hit.RowIndex ||
            !CommitEditBeforeViewChange(dataSource, selection, hit.Region == HitRegion.RowDragHandle ? hit.RowIndex : -1))
            return true;

        if (hit.Region == HitRegion.SelectAllCorner)
        {
            selection.SelectAll();
            AnnounceSelectedCells(selection, dataSource);
        }
        else selection.HandleRowSelection(hit.RowIndex, (e.Modifiers & InputModifiers.Shift) != 0, e.HasCommand);
        Redraw();
        return true;
    }

    /// <summary>Selects the column of a clicked header when <see cref="KumikoSelectionModel.HeaderClickAction"/> says so, instead of sorting.</summary>
    private static bool TrySelectClickedColumn(int columnIndex, InputModifiers modifiers, KumikoSelectionModel selection)
    {
        if (!selection.SelectsCells || selection.HeaderClickAction != KumikoHeaderClickAction.SelectColumn) return false;
        selection.HandleColumnSelection(columnIndex, (modifiers & InputModifiers.Shift) != 0,
            (modifiers & (InputModifiers.Control | InputModifiers.Meta)) != 0);
        return true;
    }

    private void AnnounceSelectedCells(KumikoSelectionModel selection, KumikoSource dataSource)
    {
        long count = selection.CellSelection.CellCount;
        if (count > 1) Announce(KumikoAnnouncements.CellsSelected(dataSource.Strings, count, dataSource.Culture));
    }

    // ── Keys ──

    /// <summary>
    /// The keys that only mean something, or something else, when cells are selected: Ctrl (Cmd) with an arrow, Home or
    /// End, Ctrl+Space, Shift+Space and Cmd+A. Every other key goes its usual way.
    /// </summary>
    private bool TryHandleCellSelectionKey(KumikoKeyCommand command, bool isBound, KumikoKeyEventArgs e, ScrollState scroll,
        KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        if (!selection.SelectsCells) return false;

        var current = selection.CurrentCell;
        bool onGroupRow = current.IsValid && dataSource.IsNonDataRow(current.Row);
        switch (command)
        {
            case KumikoKeyCommand.SelectAll or KumikoKeyCommand.SelectAllCells when !e.HasAlt:
                selection.SelectAll();
                AnnounceSelectedCells(selection, dataSource);
                break;
            case KumikoKeyCommand.MoveFirstRow or KumikoKeyCommand.MoveLastRow or KumikoKeyCommand.ExtendFirstRow or
                KumikoKeyCommand.ExtendLastRow when current.IsValid:
                selection.NavigateToEdgeRow(last: command is KumikoKeyCommand.MoveLastRow or KumikoKeyCommand.ExtendLastRow,
                    command is KumikoKeyCommand.ExtendFirstRow or KumikoKeyCommand.ExtendLastRow);
                EnsureCurrentCellVisible(scroll, selection, style, dataSource.Columns, dataSource);
                break;
            case KumikoKeyCommand.MoveFirstColumn or KumikoKeyCommand.MoveLastColumn or KumikoKeyCommand.ExtendFirstColumn or
                KumikoKeyCommand.ExtendLastColumn when current.IsValid && !onGroupRow:
                selection.NavigateToEdgeColumn(last: command is KumikoKeyCommand.MoveLastColumn or KumikoKeyCommand.ExtendLastColumn,
                    command is KumikoKeyCommand.ExtendFirstColumn or KumikoKeyCommand.ExtendLastColumn);
                EnsureCurrentCellVisible(scroll, selection, style, dataSource.Columns, dataSource);
                break;
            // Command+Home and Command+End are the ends of the grid here, as Ctrl+Home and Ctrl+End are everywhere
            case KumikoKeyCommand.MoveRowStart or KumikoKeyCommand.ExtendRowStart when e.HasCommand && !e.HasAlt:
                selection.NavigateHome(dataSource.RowCount, command == KumikoKeyCommand.ExtendRowStart, true);
                EnsureCurrentCellVisible(scroll, selection, style, dataSource.Columns, dataSource);
                break;
            case KumikoKeyCommand.MoveRowEnd or KumikoKeyCommand.ExtendRowEnd when e.HasCommand && !e.HasAlt:
                selection.NavigateEnd(dataSource.RowCount, command == KumikoKeyCommand.ExtendRowEnd, true);
                EnsureCurrentCellVisible(scroll, selection, style, dataSource.Columns, dataSource);
                break;
            default:
                // A host that captures the keyboard through a text box can deliver Space as text
                bool isSpaceText = !isBound && e.Character == ' ' && !e.HasAlt;
                bool columns = command == KumikoKeyCommand.SelectColumns || isSpaceText && e.HasControl;
                bool rows = command == KumikoKeyCommand.SelectRows || isSpaceText && e.HasShift;
                if ((!columns && !rows) || !current.IsValid || onGroupRow || selection.Mode != KumikoSelectionMode.Extended)
                    return false;
                if (!columns && ColumnAt(dataSource, current.Column)?.ColumnType == KumikoColumnType.Selection)
                    return false; // Shift+Space on a check box selects up to it
                selection.WidenActiveRange(columns);
                AnnounceSelectedCells(selection, dataSource);
                break;
        }

        Redraw();
        e.Handled = true;
        return true;
    }
}
