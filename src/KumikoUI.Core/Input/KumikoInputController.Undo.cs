using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

// Undo and redo of committed edits (#363).
public partial class KumikoInputController
{
    /// <summary>
    /// Undoes the last step of the edit session's history (<see cref="KumikoUndoStack.Undo"/>) and scrolls the first
    /// restored cell into view, as Ctrl/Cmd+Z does.
    /// </summary>
    /// <param name="scroll">The grid's scroll state.</param>
    /// <param name="selection">The grid's selection.</param>
    /// <param name="style">The grid's style.</param>
    /// <param name="dataSource">The grid's source.</param>
    /// <returns>Whether a cell changed. Always false while the grid is disabled.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public bool Undo(ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource) =>
        ApplyHistory(redo: false, scroll, selection, style, dataSource);

    /// <summary>
    /// Redoes the last undone step (<see cref="KumikoUndoStack.Redo"/>) and scrolls the first changed cell into view, as
    /// Ctrl/Cmd+Y and Ctrl/Cmd+Shift+Z do.
    /// </summary>
    /// <param name="scroll">The grid's scroll state.</param>
    /// <param name="selection">The grid's selection.</param>
    /// <param name="style">The grid's style.</param>
    /// <param name="dataSource">The grid's source.</param>
    /// <returns>Whether a cell changed. Always false while the grid is disabled.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public bool Redo(ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource) =>
        ApplyHistory(redo: true, scroll, selection, style, dataSource);

    private bool ApplyHistory(bool redo, ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        ArgumentNullException.ThrowIfNull(scroll);
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(dataSource);
        if (!_isEnabled || _editSession is not { } session) return false;

        selection.FollowRowEdits(session); // the stack makes the first changed cell current
        bool changed = redo ? session.UndoStack.Redo() : session.UndoStack.Undo();
        selection.IsEditing = session.IsEditing;
        if (changed) EnsureCurrentCellVisible(scroll, selection, style, dataSource.Columns, dataSource);
        Redraw();
        return changed;
    }

    /// <summary>
    /// Ctrl/Cmd+Z undoes; Ctrl/Cmd+Y and Ctrl/Cmd+Shift+Z redo, with no editor open (an editor keeps the keys for its
    /// text). Returns whether it was one of them; with nothing to undo it is left unhandled for the host.
    /// </summary>
    private bool TryHandleUndoKey(KumikoKeyCommand command, KumikoKeyEventArgs e, ScrollState scroll, KumikoSelectionModel selection,
        KumikoStyle style, KumikoSource dataSource)
    {
        if (command is not (KumikoKeyCommand.Undo or KumikoKeyCommand.Redo) || _editSession is not { UndoStack.IsEnabled: true } session)
            return false;
        bool redo = command == KumikoKeyCommand.Redo;
        // Skipped cells are reported too, so a step that changed nothing is still handled
        bool any = redo ? session.UndoStack.CanRedo : session.UndoStack.CanUndo || session.IsRowEditing;
        ApplyHistory(redo, scroll, selection, style, dataSource);
        e.Handled = any;
        return true;
    }
}
