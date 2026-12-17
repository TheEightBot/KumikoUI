using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

// The keys of the column headers and the grouping panel (#370), all of them here: each case names one action of
// KumikoInputController.HeaderFocus.cs. The keys go by the key bindings (KumikoKeyBindings.KeyFor).
public sealed partial class KumikoInputController
{
    /// <summary>
    /// The keys that reach and use the column headers and the grouping panel's chips, while
    /// <see cref="AllowHeaderKeyboardNavigation"/> is on. Returns whether the key ends here.
    /// </summary>
    private bool TryHandleHeaderKey(KumikoKeyEventArgs e, ScrollState scroll, KumikoSelectionModel selection,
        KumikoStyle style, KumikoSource dataSource)
    {
        if (!AllowHeaderKeyboardNavigation || _editSession is { IsEditing: true })
        {
            LeaveHeaders();
            return false;
        }
        if (_focusedHeader != null && dataSource.GetDisplayIndex(_focusedHeader) < 0) LeaveHeaders(); // hidden or removed
        if (_focusedChip != null && LevelOf(dataSource, _focusedChip) < 0) LeaveHeaders(); // ungrouped

        if (_focusedHeader is { } header) return HandleHeaderKey(header, e, scroll, selection, style, dataSource);
        if (_focusedChip is { } chip) return HandleChipKey(chip, e, scroll, selection, style, dataSource);
        return TryEnterHeaders(e, scroll, selection, style, dataSource);
    }

    /// <summary>The keys that work in the rows and the filter row.</summary>
    private bool TryEnterHeaders(KumikoKeyEventArgs e, ScrollState scroll, KumikoSelectionModel selection,
        KumikoStyle style, KumikoSource dataSource)
    {
        if (_filterRowEditor != null) return false;
        var column = _filterRowColumn ?? CurrentColumn(selection, dataSource);
        var key = _keyBindings.KeyFor(e);
        switch (key)
        {
            case KumikoKey.Up when e.HasCommand && !e.HasShift && !e.HasAlt:
            case KumikoKey.Up when e.Modifiers == InputModifiers.None && IsAboveRows():
                if (column == null || dataSource.GetDisplayIndex(column) < 0)
                    column = dataSource.DisplayColumns.Count > 0 ? dataSource.DisplayColumns[0] : null;
                if (column == null || !FocusColumnHeader(column, scroll, style, dataSource)) return false;
                break;

            case KumikoKey.Down when e.HasAlt && !e.HasCommand && !e.HasShift && _filterRowColumn == null &&
                                     column != null && !dataSource.IsGroupHeaderRow(selection.CurrentCell.Row):
                if (!OpenColumnFilter(column, selection.CurrentCell.Column, scroll, selection, style, dataSource)) return false;
                break;

            case KumikoKey.ContextMenu when _filterRowColumn == null:
                if (!RequestCellContextByKey(scroll, selection, style, dataSource)) return false; // the grid's own menus next
                break;

            default:
                return false;
        }
        e.Handled = true;
        return true;

        // Up leaves the filter row, or the first row when no filter row is above it
        bool IsAboveRows() => _filterRowColumn != null ||
            !(style.ShowFilterRow && NextFilterCell(null, 1, dataSource) != null) && IsAtTopOfRows(selection, dataSource);
    }

    private bool HandleHeaderKey(KumikoColumn column, KumikoKeyEventArgs e, ScrollState scroll,
        KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        var columns = dataSource.DisplayColumns;
        int display = dataSource.GetDisplayIndex(column), index = IndexOfColumn(dataSource.Columns, column);
        var key = _keyBindings.KeyFor(e);
        switch (key)
        {
            case KumikoKey.Left when e.HasCommand:
                MoveFocusedColumn(-1, scroll, selection, style, dataSource);
                break;
            case KumikoKey.Right when e.HasCommand:
                MoveFocusedColumn(1, scroll, selection, style, dataSource);
                break;
            case KumikoKey.Left:
                if (display > 0) FocusColumnHeader(columns[display - 1], scroll, style, dataSource);
                break;
            case KumikoKey.Right:
                if (display < columns.Count - 1) FocusColumnHeader(columns[display + 1], scroll, style, dataSource);
                break;
            case KumikoKey.Home:
                FocusColumnHeader(columns[0], scroll, style, dataSource);
                break;
            case KumikoKey.End:
                FocusColumnHeader(columns[^1], scroll, style, dataSource);
                break;

            case KumikoKey.Down when e.HasAlt:
                OpenColumnFilter(column, index, scroll, selection, style, dataSource);
                break;
            case KumikoKey.Down:
                LeaveHeaders();
                if (style.ShowFilterRow && HasFilterCell(column, dataSource)) FocusFilterRow(column, scroll, style, dataSource);
                else ReturnToRows();
                break;
            case KumikoKey.Escape:
                LeaveHeaders();
                ReturnToRows();
                break;
            case KumikoKey.Up:
                FocusChip(0, style, dataSource);
                break;

            case KumikoKey.Enter or KumikoKey.Space when column.ColumnType == KumikoColumnType.Selection:
                ActivateSelectionHeader(selection, dataSource);
                break;
            case KumikoKey.Enter or KumikoKey.Space:
                var bounds = HeaderBounds(column, scroll, style, dataSource);
                ActivateColumnHeader(column, index, e.Modifiers, bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2,
                    selection, dataSource);
                break;
            case KumikoKey.ContextMenu:
                e.Handled = RequestHeaderContextByKey(column, scroll, selection, style, dataSource);
                return true;

            default:
                return EndKeyOnHeaders(key, e);
        }
        e.Handled = true;
        return true;

        // The current cell takes the keys again; with none yet, the first row's cell of this column
        void ReturnToRows()
        {
            if (selection.CurrentCell.IsValid || selection.IsNewRowCurrent ||
                TryEnterNewRowFromAbove(scroll, selection, style, dataSource) || dataSource.RowCount == 0) return;
            selection.CurrentCell = new CellPosition(0, index);
            EnsureCurrentCellVisible(scroll, selection, style, dataSource.Columns, dataSource);
        }
    }

    private bool HandleChipKey(GroupDescription chip, KumikoKeyEventArgs e, ScrollState scroll,
        KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        int level = LevelOf(dataSource, chip), last = dataSource.GroupDescriptions.Count - 1;
        var key = _keyBindings.KeyFor(e);
        switch (key)
        {
            case KumikoKey.Left or KumikoKey.Right when e.HasCommand:
                int to = level + (key == KumikoKey.Left ? -1 : 1);
                if (to < 0 || to > last || !CommitEditBeforeViewChange(dataSource, selection)) break;
                dataSource.MoveGroupDescription(level, to);
                AnnounceGroupedBy(chip, dataSource);
                Redraw();
                break;
            case KumikoKey.Left:
                FocusChip(level - 1, style, dataSource);
                break;
            case KumikoKey.Right:
                FocusChip(level + 1, style, dataSource);
                break;
            case KumikoKey.Home:
                FocusChip(0, style, dataSource);
                break;
            case KumikoKey.End:
                FocusChip(last, style, dataSource);
                break;

            case KumikoKey.Enter or KumikoKey.Space:
                ApplyChipTap(HitRegion.GroupPanelChip, level, selection, dataSource);
                break;
            case KumikoKey.Delete or KumikoKey.Backspace:
                ApplyChipTap(HitRegion.GroupPanelChipRemove, level, selection, dataSource);
                if (LevelOf(dataSource, chip) < 0 && !FocusChip(Math.Min(level, last - 1), style, dataSource))
                    FocusCurrentHeader();
                break;

            case KumikoKey.Down:
                FocusCurrentHeader();
                break;
            case KumikoKey.Escape:
                LeaveHeaders();
                break;
            case KumikoKey.Up:
                break; // nothing above

            default:
                return EndKeyOnHeaders(key, e);
        }
        e.Handled = true;
        return true;

        void FocusCurrentHeader()
        {
            var column = CurrentColumn(selection, dataSource);
            if (column == null || dataSource.GetDisplayIndex(column) < 0)
                column = dataSource.DisplayColumns.Count > 0 ? dataSource.DisplayColumns[0] : null;
            if (column == null || !FocusColumnHeader(column, scroll, style, dataSource)) LeaveHeaders();
        }
    }

    /// <summary>
    /// A key with no meaning on a header or a chip. Tab leaves them and goes on from the current cell, as it does in the
    /// rows; shortcuts stay shortcuts; nothing else reaches the rows (typing would edit the current cell).
    /// </summary>
    private bool EndKeyOnHeaders(KumikoKey key, KumikoKeyEventArgs e)
    {
        if (key == KumikoKey.Tab)
        {
            LeaveHeaders();
            return false;
        }
        if (key is KumikoKey.PageUp or KumikoKey.PageDown) e.Handled = true; // the rows stay, and so does the page
        return e.Handled || !e.HasCommand && !e.HasAlt || e.Key is KumikoKey.Delete or KumikoKey.Backspace;
    }
}
