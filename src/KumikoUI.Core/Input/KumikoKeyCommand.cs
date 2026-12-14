namespace KumikoUI.Core.Input;

/// <summary>
/// What a key does in the grid when no cell is being edited: a command that a <see cref="KumikoShortcut"/> is bound to
/// in <see cref="KumikoKeyBindings"/>. Values are only ever appended.
/// </summary>
public enum KumikoKeyCommand
{
    /// <summary>Binds a key to nothing: the grid does nothing with it and leaves it unhandled, so the page can use it.</summary>
    None,

    /// <summary>Moves the current cell up one row.</summary>
    MoveUp,
    /// <summary>Moves the current cell down one row.</summary>
    MoveDown,
    /// <summary>Moves the current cell one column to the left.</summary>
    MoveLeft,
    /// <summary>Moves the current cell one column to the right.</summary>
    MoveRight,
    /// <summary>Moves the current cell to the first column of its row.</summary>
    MoveRowStart,
    /// <summary>Moves the current cell to the last column of its row.</summary>
    MoveRowEnd,
    /// <summary>Moves the current cell to the first column of the first row.</summary>
    MoveFirstCell,
    /// <summary>Moves the current cell to the last column of the last row.</summary>
    MoveLastCell,
    /// <summary>Moves the current cell up one page of rows.</summary>
    MovePageUp,
    /// <summary>Moves the current cell down one page of rows.</summary>
    MovePageDown,

    /// <summary>Moves up one row and extends the selection.</summary>
    ExtendUp,
    /// <summary>Moves down one row and extends the selection.</summary>
    ExtendDown,
    /// <summary>Moves one column to the left and extends the selection.</summary>
    ExtendLeft,
    /// <summary>Moves one column to the right and extends the selection.</summary>
    ExtendRight,
    /// <summary>Moves to the first column of the row and extends the selection.</summary>
    ExtendRowStart,
    /// <summary>Moves to the last column of the row and extends the selection.</summary>
    ExtendRowEnd,
    /// <summary>Moves up one page of rows and extends the selection.</summary>
    ExtendPageUp,
    /// <summary>Moves down one page of rows and extends the selection.</summary>
    ExtendPageDown,

    /// <summary>
    /// Moves to the next tab stop, and edits it when the column's edit triggers allow. With no current cell, or past
    /// the last tab stop, the key is left unhandled so the page can move focus out of the grid.
    /// </summary>
    NextTabStop,
    /// <summary>The same toward the previous tab stop.</summary>
    PreviousTabStop,

    /// <summary>
    /// Enter outside an edit: runs the default control of an interactive cell, toggles a Boolean cell, opens the editor
    /// when the edit triggers include F2 (<see cref="Editing.EditTrigger.F2Key"/>), and expands or collapses a group
    /// header. Otherwise the key is left unhandled.
    /// </summary>
    Activate,
    /// <summary>F2: toggles a Boolean cell or opens the editor of the current cell.</summary>
    BeginEdit,
    /// <summary>
    /// Space: toggles the box of a selection column's cell, a Boolean cell, or the row's selection; on a group header
    /// it expands or collapses the group.
    /// </summary>
    ToggleSelection,
    /// <summary>Selects every row.</summary>
    SelectAll,
    /// <summary>Copies the selected rows to the clipboard; with nothing selected the key is left unhandled.</summary>
    Copy,
    /// <summary>Clears the selection and the current cell; with nothing to clear the key is left unhandled.</summary>
    ClearSelection,

    /// <summary>
    /// Deletes the selected rows when <see cref="KumikoInputController.AllowDeleting"/> is on and the grid is writable;
    /// otherwise the key is left unhandled.
    /// </summary>
    DeleteRows,
    /// <summary>Opens the row menu, else the column menu, of the current cell from the keyboard.</summary>
    OpenContextMenu,

    /// <summary>Moves to the first column of the first row and extends the selection.</summary>
    ExtendFirstCell,
    /// <summary>Moves to the last column of the last row and extends the selection.</summary>
    ExtendLastCell,

    /// <summary>
    /// Cuts the selected cells (<see cref="KumikoInputController.CutSelection"/>) when
    /// <see cref="KumikoInputController.AllowCellClearing"/> is on; with nothing to cut the key is left unhandled.
    /// </summary>
    Cut,
    /// <summary>
    /// Pastes the clipboard's text into the cells (<see cref="KumikoInputController.PasteAsync"/>) when
    /// <see cref="KumikoInputController.AllowPasting"/> is on; otherwise the key is left unhandled.
    /// </summary>
    Paste,
}
