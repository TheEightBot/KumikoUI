using KumikoUI.Core.Editing;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Input;

// The new-item row (#348): reaching it, starting an item, and moving through the cells of the item being added.
public partial class KumikoInputController
{
    /// <summary>
    /// Starts adding an item in the new-item row (<see cref="KumikoSource.NewRowPosition"/>), as a tap on it does:
    /// <see cref="EditSession.BeginAddNew"/>, then the row is scrolled into view and the editor of its first editable
    /// column opens.
    /// </summary>
    /// <param name="scroll">The grid's scroll state.</param>
    /// <param name="selection">The grid's selection.</param>
    /// <param name="style">The grid's style.</param>
    /// <param name="dataSource">The grid's source.</param>
    /// <returns>Whether an item is being added now (see <see cref="EditSession.BeginAddNew"/>).</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public bool BeginAddNew(ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        ArgumentNullException.ThrowIfNull(scroll);
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(dataSource);
        return _isEnabled && BeginNewItem(null, scroll, selection, style, dataSource);
    }

    private bool BeginNewItem(char? initialCharacter, ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style,
        KumikoSource dataSource)
    {
        if (_editSession is not { } session) return false;
        if (session.IsNewItemPending) return true;
        selection.FollowRowEdits(session);
        bool started = session.BeginAddNew(dataSource);
        selection.IsEditing = session.IsEditing;
        if (started)
        {
            int first = NextNewRowColumn(session, dataSource, -1, 1);
            MoveToNewRowCell(first, openEditor: true, initialCharacter, scroll, selection, style, dataSource);
        }
        Redraw();
        return started;
    }

    /// <summary>The editable column after (before) a column in on-screen order, or -1. From -1: the first (last) one.</summary>
    private static int NextNewRowColumn(EditSession session, KumikoSource dataSource, int from, int direction)
    {
        if (session.PendingNewItem is not { } item) return -1;
        var columns = dataSource.DisplayColumns;
        int display = from >= 0 ? dataSource.ToDisplayIndex(from) : direction > 0 ? -1 : columns.Count;
        for (int d = display + direction; d >= 0 && d < columns.Count; d += direction)
        {
            var column = columns[d];
            if (IsTabStop(column, gridReadOnly: false) && column.HasWriteTarget && !column.IsChrome &&
                GetInteractiveRenderer(column) == null && !session.IsCellReadOnly(item, column))
                return dataSource.ToColumnIndex(d);
        }
        return -1;
    }

    /// <summary>
    /// Makes a cell of the item being added current and opens its editor; a Boolean cell has none, so it only gets the
    /// focus and Space or a tap toggles it.
    /// </summary>
    private void MoveToNewRowCell(int columnIndex, bool openEditor, char? initialCharacter, ScrollState scroll,
        KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        if (_editSession is not { PendingNewItem: { } item } session) return;
        selection.NewRowColumn = columnIndex;
        NewRowLayout.ScrollIntoView(dataSource, style, scroll, columnIndex);
        if (columnIndex >= 0)
        {
            var column = dataSource.Columns[columnIndex];
            if (openEditor && column.ColumnType != KumikoColumnType.Boolean)
            {
                // Popups of the editor (dropdown, calendar) stay inside the grid's visible area
                session.Viewport = new KumikoRect(0, 0, scroll.ViewportWidth, scroll.ViewportHeight);
                session.BeginEdit(NewRowLayout.RowIndex, columnIndex, column, dataSource,
                    NewRowLayout.GetCellBounds(dataSource, style, scroll, columnIndex), initialCharacter);
            }
            if (!session.IsEditing)
            {
                Announce(KumikoAnnouncements.NewRowCell(dataSource.Strings, column, columnIndex,
                    dataSource.FormatCellValue(KumikoSource.ReadItemValue(item, column), column)));
            }
        }
        selection.IsEditing = session.IsEditing;
        Redraw();
    }

    /// <summary>
    /// The keys of the new-item row, once an open editor had its chance. Returns whether the key needs no further
    /// handling here; a key left unhandled (Tab out of the row) goes to the host.
    /// </summary>
    private bool TryHandleNewRowKey(KumikoKeyEventArgs e, ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style,
        KumikoSource dataSource)
    {
        if (_editSession is not { } session || !dataSource.IsNewRowShown) return false;
        if (session.IsNewItemPending) return TryHandleNewItemKey(e, session, scroll, selection, style, dataSource);
        if (session.IsEditing) return false;
        return selection.IsNewRowCurrent
            ? TryHandlePlaceholderKey(e, scroll, selection, style, dataSource)
            : TryEnterNewRow(e, scroll, selection, style, dataSource);
    }

    private bool TryHandleNewItemKey(KumikoKeyEventArgs e, EditSession session, ScrollState scroll, KumikoSelectionModel selection,
        KumikoStyle style, KumikoSource dataSource)
    {
        int column = selection.NewRowColumn;
        bool wasEditing = session.IsEditing;
        bool isBoolean = ColumnAt(dataSource, column)?.ColumnType == KumikoColumnType.Boolean;
        var key = wasEditing ? e.Key : _keyBindings.KeyFor(e); // an open editor's keys are not remapped

        switch (key)
        {
            case KumikoKey.Enter when !wasEditing && !isBoolean && column >= 0:
            case KumikoKey.F2 when !wasEditing && !isBoolean:
                MoveToNewRowCell(column, openEditor: true, null, scroll, selection, style, dataSource);
                e.Handled = true;
                return true;

            case KumikoKey.Space or KumikoKey.F2 when !wasEditing && isBoolean:
                session.ToggleBooleanCell(NewRowLayout.RowIndex, column, dataSource.Columns[column], dataSource);
                Redraw();
                e.Handled = true;
                return true;

            case KumikoKey.Enter or KumikoKey.Tab or KumikoKey.Left or KumikoKey.Right or KumikoKey.Home or KumikoKey.End
                when !e.HasControl || key is KumikoKey.Enter or KumikoKey.Tab:
                e.Handled = true;
                if (wasEditing && !CommitNewRowCell(session, selection, dataSource)) return true;
                bool back = key == KumikoKey.Left || key == KumikoKey.Tab && e.HasShift;
                int next = key switch
                {
                    KumikoKey.Home => NextNewRowColumn(session, dataSource, -1, 1),
                    KumikoKey.End => NextNewRowColumn(session, dataSource, -1, -1),
                    _ => NextNewRowColumn(session, dataSource, column, back ? -1 : 1),
                };
                bool advances = key is KumikoKey.Enter or KumikoKey.Tab;
                if (next >= 0)
                {
                    // Enter opens the next editor whatever DismissKeyboardOnEnter says: the item is not finished
                    MoveToNewRowCell(next, openEditor: advances, null, scroll, selection, style, dataSource);
                }
                else if (advances && !back)
                {
                    // Past the last cell: the item is complete. The row stays current, ready for the next one.
                    session.CommitRowEdit(dataSource);
                    ShowNewRowAfterCommit(session, scroll, selection, style, dataSource);
                }
                else if (advances && session.LeaveRow())
                {
                    e.Handled = false; // Shift+Tab before the first cell: the host moves the focus out
                }
                Redraw();
                return true;

            case KumikoKey.Up or KumikoKey.Down or KumikoKey.PageUp or KumikoKey.PageDown or KumikoKey.Home or KumikoKey.End:
                if (session.LeaveRow())
                    return TryHandlePlaceholderKey(e, scroll, selection, style, dataSource);
                ShowNewRowAfterCommit(session, scroll, selection, style, dataSource);
                e.Handled = true;
                return true;
        }

        if (wasEditing) return false; // the editing keys every cell has
        if (e.Character is { } c && !char.IsControl(c) && !e.HasCommand && !e.HasAlt && !isBoolean && column >= 0)
            MoveToNewRowCell(column, openEditor: true, c, scroll, selection, style, dataSource);
        e.Handled = !e.HasCommand && !e.HasAlt; // nothing else acts on an item that is not a row yet
        return true;
    }

    /// <summary>Commits the open editor of the new item; false when its value was refused.</summary>
    private static bool CommitNewRowCell(EditSession session, KumikoSelectionModel selection, KumikoSource dataSource)
    {
        bool committed = session.CommitEdit(dataSource);
        selection.IsEditing = session.IsEditing;
        return committed && session.IsNewItemPending;
    }

    /// <summary>After a commit: the added row may have moved the new-item row down; a refused one shows the cell in error.</summary>
    private void ShowNewRowAfterCommit(EditSession session, ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style,
        KumikoSource dataSource)
    {
        if (!session.IsNewItemPending) selection.NewRowColumn = -1;
        selection.IsEditing = session.IsEditing;
        NewRowLayout.ScrollIntoView(dataSource, style, scroll, selection.NewRowColumn);
        Redraw();
    }

    private bool TryHandlePlaceholderKey(KumikoKeyEventArgs e, ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style,
        KumikoSource dataSource)
    {
        bool atBottom = dataSource.NewRowPosition == KumikoNewRowPosition.Bottom;
        int lastRow = dataSource.RowCount - 1;
        switch (_keyBindings.KeyFor(e))
        {
            case KumikoKey.Enter or KumikoKey.F2 or KumikoKey.Space:
                BeginNewItem(null, scroll, selection, style, dataSource);
                break;
            case KumikoKey.Up or KumikoKey.PageUp when atBottom:
                LeaveNewRowTo(lastRow, scroll, selection, style, dataSource);
                break;
            case KumikoKey.Down or KumikoKey.PageDown when !atBottom:
                LeaveNewRowTo(0, scroll, selection, style, dataSource);
                break;
            case KumikoKey.Home when atBottom && e.HasControl:
                LeaveNewRowTo(0, scroll, selection, style, dataSource);
                break;
            case KumikoKey.End when !atBottom && e.HasControl:
                LeaveNewRowTo(lastRow, scroll, selection, style, dataSource);
                break;
            case KumikoKey.Up or KumikoKey.Down or KumikoKey.PageUp or KumikoKey.PageDown or KumikoKey.Left or KumikoKey.Right
                or KumikoKey.Home or KumikoKey.End or KumikoKey.Delete or KumikoKey.Backspace:
                break; // there is nothing further that way, and no row to delete
            case KumikoKey.Escape:
                selection.LeaveNewRow();
                Redraw();
                break;
            case KumikoKey.Tab:
                return true; // unhandled: the host moves the focus out of the grid
            default:
                if (e.Character is not { } c || char.IsControl(c) || e.HasCommand || e.HasAlt) return false;
                BeginNewItem(c == ' ' ? null : c, scroll, selection, style, dataSource);
                break;
        }
        e.Handled = true;
        return true;
    }

    private void LeaveNewRowTo(int row, ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        if (row < 0) return; // no rows: the new-item row is all there is
        selection.LeaveNewRowTo(row);
        EnsureCurrentCellVisible(scroll, selection, style, dataSource.Columns, dataSource);
        Redraw();
    }

    /// <summary>The navigation keys that go past the first or last row reach the new-item row there.</summary>
    private bool TryEnterNewRow(KumikoKeyEventArgs e, ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style,
        KumikoSource dataSource)
    {
        if (e.HasShift || e.HasAlt) return false;
        var key = _keyBindings.KeyFor(e);
        bool atBottom = dataSource.NewRowPosition == KumikoNewRowPosition.Bottom;
        int rows = dataSource.RowCount;
        var current = selection.CurrentCell;
        bool enters = atBottom
            ? key == KumikoKey.Down && (rows == 0 || current.IsValid && current.Row >= rows - 1) || key == KumikoKey.End && e.HasControl
            : key == KumikoKey.Up && (rows == 0 || current.IsValid && current.Row == 0) || key == KumikoKey.Home && e.HasControl;
        if (!enters || atBottom && IsLoadMoreRowActionable(dataSource)) return false; // the load-more row comes first (#318)

        FocusNewRow(scroll, selection, style, dataSource);
        e.Handled = true;
        return true;
    }

    /// <summary>
    /// Whether Up (with no modifier) leaves the rows for what is above them: the filter row (#343), else the headers (#370).
    /// A new-item row at the top comes first on the way up. An item being added there is committed, and the key stays with
    /// it when that is refused.
    /// </summary>
    private bool IsAtTopOfRows(KumikoSelectionModel selection, KumikoSource dataSource)
    {
        if (dataSource.RowCount > 0 && !selection.IsNewRowCurrent) return selection.CurrentCell.Row == 0 && !IsNewRowOnTop(dataSource);
        if (!dataSource.IsNewRowShown || _editSession == null) return true;
        return selection.IsNewRowCurrent && (dataSource.RowCount == 0 || IsNewRowOnTop(dataSource)) &&
            _editSession.LeaveRow() && (dataSource.RowCount == 0 || IsNewRowOnTop(dataSource));
    }

    private bool IsNewRowOnTop(KumikoSource dataSource) =>
        _editSession != null && dataSource.IsNewRowShown && dataSource.NewRowPosition == KumikoNewRowPosition.Top;

    /// <summary>
    /// Goes down from the filter row or the headers to the new-item row when it is the next one: at the top, or below no
    /// rows. Returns whether it did.
    /// </summary>
    private bool TryEnterNewRowFromAbove(ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource) =>
        _editSession != null && dataSource.IsNewRowShown &&
        (dataSource.RowCount == 0 || dataSource.NewRowPosition == KumikoNewRowPosition.Top) &&
        FocusNewRow(scroll, selection, style, dataSource);

    private bool FocusNewRow(ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        bool moved = selection.MoveToNewRow();
        if (moved)
        {
            NewRowLayout.ScrollIntoView(dataSource, style, scroll, -1);
            Announce(dataSource.Strings.AnnounceNewRow);
        }
        Redraw();
        return moved;
    }

    /// <summary>A tap on the new-item row: starts an item, or goes to the tapped cell of the one being added.</summary>
    private void TapNewRow(KumikoPointerEventArgs e, KumikoHitTestResult hit, ScrollState scroll, KumikoSelectionModel selection,
        KumikoStyle style, KumikoSource dataSource)
    {
        if (_pressRegion != HitRegion.NewItemRow || _editSession is not { } session) return;
        if (!session.IsNewItemPending)
        {
            if (CommitEditBeforeViewChange(dataSource, selection) && FocusNewRow(scroll, selection, style, dataSource))
                BeginNewItem(null, scroll, selection, style, dataSource);
            return;
        }

        if (hit.Column is not { } column) return;
        if (session.IsEditing && !CommitNewRowCell(session, selection, dataSource)) return;
        if (session.PendingNewItem is not { } item || session.IsCellReadOnly(item, column) || !column.HasWriteTarget ||
            column.IsChrome || GetInteractiveRenderer(column) != null) return;

        MoveToNewRowCell(hit.ColumnIndex, openEditor: true, null, scroll, selection, style, dataSource);
        if (column.ColumnType == KumikoColumnType.Boolean && BooleanCellRenderer.GetCheckBoxHitBounds(
                NewRowLayout.GetCellBounds(dataSource, style, scroll, hit.ColumnIndex)).Contains(e.X, e.Y))
        {
            session.ToggleBooleanCell(NewRowLayout.RowIndex, hit.ColumnIndex, column, dataSource);
            Redraw();
        }
    }
}
