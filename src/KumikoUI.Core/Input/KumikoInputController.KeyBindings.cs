using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

/// <summary>Remappable keys (#342): <see cref="KeyBindings"/>, <see cref="PreviewKeyDown"/> and the commands the keys run.</summary>
public sealed partial class KumikoInputController
{
    private KumikoKeyBindings _keyBindings = KumikoKeyBindings.CreateDefault();
    private readonly KumikoPreviewKeyEventArgs _previewKey = new();

    /// <summary>
    /// Which key runs which command while no cell is being edited. The default is <see cref="KumikoKeyBindings.CreateDefault"/>,
    /// the keys the grid has always handled; change the table in place or assign another. Never null.
    /// </summary>
    /// <exception cref="ArgumentNullException">The value is null.</exception>
    public KumikoKeyBindings KeyBindings
    {
        get => _keyBindings;
        set => _keyBindings = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    /// Raised for every key press before the grid acts on it, after an open popup has had its chance and before the cell
    /// editor does (<see cref="KumikoPreviewKeyEventArgs.IsEditing"/> says which). Set
    /// <see cref="KumikoPreviewKeyEventArgs.Handled"/> to take the key. Not raised for key releases.
    /// </summary>
    public event EventHandler<KumikoPreviewKeyEventArgs>? PreviewKeyDown;

    /// <summary>Raises <see cref="PreviewKeyDown"/> for a key press; true when a handler took the key.</summary>
    private bool RaisePreviewKeyDown(KumikoKeyEventArgs e, KumikoSelectionModel selection)
    {
        var handler = PreviewKeyDown;
        if (handler == null) return false;

        bool editing = _editSession is { IsEditing: true };
        var args = _previewKey;
        args.Key = e.Key;
        args.Character = e.Character;
        args.Modifiers = e.Modifiers;
        args.IsEditing = editing;
        args.CurrentCell = selection.CurrentCell;
        args.Command = !editing && _keyBindings.TryGetCommandFor(e, out var command) ? command : KumikoKeyCommand.None;
        args.Handled = false;
        try
        {
            handler(this, args);
        }
        finally
        {
            args.CurrentCell = default; // do not keep the handler's view of the grid alive between keys
        }
        if (!args.Handled) return false;

        e.Handled = true;
        return true;
    }

    /// <summary>
    /// The key handling for a key outside an edit (or that an editor left alone): finds the command bound to it and runs
    /// it; an unbound key goes to typing.
    /// </summary>
    private void HandleNormalModeKey(
        KumikoKeyEventArgs e, ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style,
        KumikoSource dataSource, int totalRows, int pageSize)
    {
        bool isBound = _keyBindings.TryGetCommandFor(e, out var command);
        if (TryHandleUndoKey(command, e, scroll, selection, style, dataSource)) return;    // Ctrl/Cmd+Z, Y (#363)
        if (TryHandleRowEditKey(e, scroll, selection, style, dataSource)) return; // Ctrl/Cmd+Enter, Escape (#351)
        if (TryHandleRowDetailsKey(command, e, selection, dataSource)) return; // Alt+Down, Alt+Up, the chevron (#341)
        TryLoadMoreFromKey(e, selection, dataSource); // past the last row: the load-more row (#318)

        if (TryHandleCellSelectionKey(command, isBound, e, scroll, selection, style, dataSource)) return; // #336
        if (TryHandleTreeKey(command, e, scroll, selection, style, dataSource)) return; // KumikoInputController.Tree.cs
        if (isBound)
            ExecuteKeyCommand(KumikoKeyBindings.WithoutFeature(command), e, scroll, selection, style, dataSource, totalRows, pageSize);
        else
            HandleUnboundKey(e, scroll, selection, style, dataSource);
    }

    /// <summary>
    /// Runs <paramref name="command"/> for the key event <paramref name="e"/>, setting <see cref="KumikoKeyEventArgs.Handled"/>
    /// as the key was handled before keys could be remapped: a command that has nothing to do leaves the key to the host.
    /// </summary>
    private void ExecuteKeyCommand(
        KumikoKeyCommand command, KumikoKeyEventArgs e, ScrollState scroll, KumikoSelectionModel selection,
        KumikoStyle style, KumikoSource dataSource, int totalRows, int pageSize)
    {
        // Group header row: left, right, Enter and Space expand and collapse the group
        if (command is KumikoKeyCommand.MoveLeft or KumikoKeyCommand.ExtendLeft or KumikoKeyCommand.MoveRight or
                KumikoKeyCommand.ExtendRight or KumikoKeyCommand.Activate or KumikoKeyCommand.ToggleSelection &&
            selection.CurrentCell.IsValid && dataSource.IsGroupHeaderRow(selection.CurrentCell.Row))
        {
            int groupRow = selection.CurrentCell.Row;
            var groupInfo = dataSource.GetGroupHeaderInfo(groupRow);
            if (groupInfo != null)
            {
                switch (command)
                {
                    case KumikoKeyCommand.MoveRight or KumikoKeyCommand.ExtendRight:
                        // Expand group
                        if (!groupInfo.IsExpanded && CommitEditBeforeViewChange(dataSource, selection))
                        {
                            dataSource.ToggleGroupExpansion(groupRow);
                            Redraw();
                        }
                        break;
                    case KumikoKeyCommand.MoveLeft or KumikoKeyCommand.ExtendLeft:
                        // Collapse group
                        if (groupInfo.IsExpanded && CommitEditBeforeViewChange(dataSource, selection))
                        {
                            dataSource.ToggleGroupExpansion(groupRow);
                            Redraw();
                        }
                        break;
                    default:
                        // Toggle expand/collapse
                        if (CommitEditBeforeViewChange(dataSource, selection))
                            dataSource.ToggleGroupExpansion(groupRow);
                        Redraw();
                        break;
                }
                e.Handled = true;
                return;
            }
        }

        switch (command)
        {
            case KumikoKeyCommand.None:
                break;
            case KumikoKeyCommand.Undo or KumikoKeyCommand.Redo or KumikoKeyCommand.ClearFilters or
                KumikoKeyCommand.FocusFilterRow or KumikoKeyCommand.SelectAllCells:
                HandleUnboundKey(e, scroll, selection, style, dataSource); // the feature is off or has nothing to do
                break;
            case KumikoKeyCommand.Activate:
                // Enter on an interactive cell (action buttons) runs its default control, without an editor.
                if (TryActivateCurrentHyperlink(selection, dataSource))
                {
                    e.Handled = true;
                    Redraw();
                    break;
                }

                if (selection.CurrentCell.IsValid &&
                    InteractiveRendererAt(dataSource, selection.CurrentCell) is { } interactive)
                {
                    var activated = dataSource.GetCellValue(selection.CurrentCell.Row, dataSource.Columns[selection.CurrentCell.Column]);
                    e.Handled = interactive.OnCellActivate(activated);
                    Redraw();
                    break;
                }

                // Enter on an editable Boolean cell toggles it: a check box has no editor to open (#179).
                if (TryToggleCurrentBooleanCell(selection, dataSource))
                {
                    e.Handled = true;
                    break;
                }

                // Enter opens the editor of the current cell, like F2 (column- or grid-level F2Key trigger).
                // Otherwise it is left unhandled, so the page's default button still works.
                if (_editSession != null && selection.CurrentCell.IsValid &&
                    (GetEffectiveEditTriggers(ColumnAt(dataSource, selection.CurrentCell.Column)) & EditTrigger.F2Key) != 0)
                {
                    e.Handled = TryBeginEdit(selection, dataSource, scroll, style, null);
                }
                break;
            case KumikoKeyCommand.BeginEdit:
                // F2 on an editable Boolean cell toggles it, like Enter: there is no editor to open (#179).
                if (TryToggleCurrentBooleanCell(selection, dataSource))
                {
                    e.Handled = true;
                    break;
                }

                // F2 → begin editing the current cell (honors column- and grid-level F2Key flag)
                if (_editSession != null && selection.CurrentCell.IsValid)
                {
                    int f2Col = selection.CurrentCell.Column;
                    var f2Column = f2Col >= 0 && f2Col < dataSource.Columns.Count
                        ? dataSource.Columns[f2Col] : null;
                    if ((GetEffectiveEditTriggers(f2Column) & EditTrigger.F2Key) != 0)
                    {
                        TryBeginEdit(selection, dataSource, scroll, style, null);
                        e.Handled = true;
                    }
                }
                break;
            case KumikoKeyCommand.MoveUp:
            case KumikoKeyCommand.ExtendUp:
                selection.NavigateUp(totalRows, command == KumikoKeyCommand.ExtendUp);
                FinishKeyNavigation(e, scroll, selection, style, dataSource);
                break;
            case KumikoKeyCommand.MoveDown:
            case KumikoKeyCommand.ExtendDown:
                selection.NavigateDown(totalRows, command == KumikoKeyCommand.ExtendDown);
                FinishKeyNavigation(e, scroll, selection, style, dataSource);
                break;
            case KumikoKeyCommand.MoveLeft:
            case KumikoKeyCommand.ExtendLeft:
                selection.NavigateLeft(command == KumikoKeyCommand.ExtendLeft);
                FinishKeyNavigation(e, scroll, selection, style, dataSource);
                break;
            case KumikoKeyCommand.MoveRight:
            case KumikoKeyCommand.ExtendRight:
                selection.NavigateRight(command == KumikoKeyCommand.ExtendRight);
                FinishKeyNavigation(e, scroll, selection, style, dataSource);
                break;
            case KumikoKeyCommand.MoveRowStart:
            case KumikoKeyCommand.ExtendRowStart:
            case KumikoKeyCommand.MoveFirstCell:
            case KumikoKeyCommand.ExtendFirstCell:
                selection.NavigateHome(totalRows,
                    command is KumikoKeyCommand.ExtendRowStart or KumikoKeyCommand.ExtendFirstCell,
                    command is KumikoKeyCommand.MoveFirstCell or KumikoKeyCommand.ExtendFirstCell);
                FinishKeyNavigation(e, scroll, selection, style, dataSource);
                break;
            case KumikoKeyCommand.MoveRowEnd:
            case KumikoKeyCommand.ExtendRowEnd:
            case KumikoKeyCommand.MoveLastCell:
            case KumikoKeyCommand.ExtendLastCell:
                selection.NavigateEnd(totalRows,
                    command is KumikoKeyCommand.ExtendRowEnd or KumikoKeyCommand.ExtendLastCell,
                    command is KumikoKeyCommand.MoveLastCell or KumikoKeyCommand.ExtendLastCell);
                FinishKeyNavigation(e, scroll, selection, style, dataSource);
                break;
            case KumikoKeyCommand.MovePageUp:
            case KumikoKeyCommand.ExtendPageUp:
                selection.NavigatePageUp(pageSize, totalRows, command == KumikoKeyCommand.ExtendPageUp);
                FinishKeyNavigation(e, scroll, selection, style, dataSource);
                break;
            case KumikoKeyCommand.MovePageDown:
            case KumikoKeyCommand.ExtendPageDown:
                selection.NavigatePageDown(pageSize, totalRows, command == KumikoKeyCommand.ExtendPageDown);
                FinishKeyNavigation(e, scroll, selection, style, dataSource);
                break;
            case KumikoKeyCommand.SelectAll:
                selection.SelectAll();
                Redraw();
                e.Handled = true;
                break;
            case KumikoKeyCommand.OpenContextMenu:
                e.Handled = TryOpenRowMenuFromKeyboard(scroll, selection, style, dataSource) // #331
                    || TryOpenColumnMenuFromKeyboard(scroll, selection, style, dataSource);
                break;
            case KumikoKeyCommand.DeleteRows:
                e.Handled = TryHandleDeleteKey(scroll, selection, style, dataSource); // #328
                break;
            case KumikoKeyCommand.Copy:
                // Copies the selected rows; with nothing selected the key is left to the host.
                if (CopySelection(selection, dataSource))
                    e.Handled = true;
                break;
            case KumikoKeyCommand.Cut:
                if (TryHandleCutKey(scroll, selection, style, dataSource)) e.Handled = true; // #387
                else HandleUnboundKey(e, scroll, selection, style, dataSource);
                break;
            case KumikoKeyCommand.Paste:
                if (TryHandlePasteKey(scroll, selection, style, dataSource)) e.Handled = true; // #350
                else HandleUnboundKey(e, scroll, selection, style, dataSource);
                break;
            case KumikoKeyCommand.ClearSelection:
                // Clears the selection and the current cell; with nothing to clear the key is left to the host.
                if (selection.CurrentCell.IsValid || selection.HasSelection)
                {
                    selection.Clear(KumikoSelectionChangeReason.Keyboard);
                    Redraw();
                    e.Handled = true;
                }
                break;
            case KumikoKeyCommand.NextTabStop:
            case KumikoKeyCommand.PreviousTabStop:
                // Moves to the next tab stop (the previous one) and edits it when the column's edit triggers allow.
                // With no current cell, or past the last (first) tab stop, the key is left unhandled so the host
                // moves focus out of the grid: Tab is never a keyboard trap.
                if (selection.CurrentCell.IsValid &&
                    MoveToNextTabStop(selection, dataSource, scroll, style, command == KumikoKeyCommand.PreviousTabStop ? -1 : 1))
                {
                    BeginEditAfterTab(selection, dataSource, scroll, style);
                    Redraw();
                    e.Handled = true;
                }
                else if (command == KumikoKeyCommand.NextTabStop)
                {
                    TryFocusPager(e, dataSource); // #345
                }
                break;
            case KumikoKeyCommand.ToggleSelection:
                // Toggles the box of a selection column's cell (Shift a range); the current Boolean cell; on any other
                // cell it toggles the row's selection.
                if (!e.HasControl && !e.HasShift && TryActivateCurrentHyperlink(selection, dataSource))
                {
                    e.Handled = true; // Space on a hyperlink cell opens the link (#375)
                    Redraw();
                }
                else if (!e.HasControl && TryToggleCurrentSelectionCell(selection, dataSource, e.HasShift))
                {
                    e.Handled = true;
                }
                else if (!e.HasControl && !e.HasShift && CanToggleBooleanCell(selection.CurrentCell, dataSource))
                {
                    var current = selection.CurrentCell;
                    _editSession!.ToggleBooleanCell(current.Row, current.Column, dataSource.Columns[current.Column], dataSource);
                    Redraw();
                    e.Handled = true;
                }
                else if (selection.CurrentCell.IsValid)
                {
                    selection.HandleRowSelectionByKey(selection.CurrentCell.Row, false, true);
                    Redraw();
                    e.Handled = true;
                }
                break;
        }
    }

    /// <summary>After a key moved the current cell: scroll it into view, redraw and take the key.</summary>
    private void FinishKeyNavigation(
        KumikoKeyEventArgs e, ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        EnsureCurrentCellVisible(scroll, selection, style, dataSource.Columns, dataSource);
        Redraw();
        e.Handled = true;
    }

    /// <summary>
    /// The command of a shortcut that also works while a cell is edited (Control, Alt or Meta held); without an edit, of
    /// every key.
    /// </summary>
    private KumikoKeyCommand CommandAlsoDuringEdit(KumikoKeyEventArgs e) =>
        (e.HasCommand || e.HasAlt || _editSession is not { IsEditing: true }) && _keyBindings.TryGetCommandFor(e, out var command)
            ? command
            : KumikoKeyCommand.None;

    /// <summary>A key that is not bound: typing may start an edit with it.</summary>
    private void HandleUnboundKey(
        KumikoKeyEventArgs e, ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        // A typed space on an editable Boolean cell is Space: hosts that capture the keyboard through a
        // hidden text box (Uno's proxy TextBox, MAUI's Entry) can deliver it as text, not as Space (#179).
        if (e.Character == ' ' && !e.HasControl && !e.HasAlt && !e.HasShift &&
            TryToggleCurrentBooleanCell(selection, dataSource))
        {
            e.Handled = true;
            return;
        }

        // Typing trigger: printable character starts editing
        if (_editSession != null && e.Character.HasValue && selection.CurrentCell.IsValid &&
            !e.HasControl && !e.HasAlt)
        {
            int typingCol = selection.CurrentCell.Column;
            var typingColumn = typingCol >= 0 && typingCol < dataSource.Columns.Count
                ? dataSource.Columns[typingCol] : null;
            if ((GetEffectiveEditTriggers(typingColumn) & EditTrigger.Typing) != 0)
            {
                char c = e.Character.Value;
                if (!char.IsControl(c))
                {
                    TryBeginEdit(selection, dataSource, scroll, style, c);
                    e.Handled = true;
                }
            }
        }
    }
}
