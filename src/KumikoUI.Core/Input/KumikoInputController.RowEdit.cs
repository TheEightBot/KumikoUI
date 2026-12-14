using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

// Row edits (#351): the keys that commit and cancel them, and the commit before the view changes or the row is left.
public partial class KumikoInputController
{
    /// <summary>
    /// The row edit's keys, once an open editor had its chance: Ctrl/Cmd+Enter commits the cell and the row, and Escape
    /// with no open editor cancels the row edit. Returns whether the key was one of them.
    /// </summary>
    private bool TryHandleRowEditKey(
        KumikoKeyEventArgs e, ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        if (_editSession is not { UsesRowEdits: true } session)
            return TryHandleNewRowKey(e, scroll, selection, style, dataSource); // KumikoInputController.NewRow.cs (#348)

        if (CommandAlsoDuringEdit(e) == KumikoKeyCommand.CommitRow && (session.IsEditing || session.IsRowEditing))
        {
            bool wasNew = session.IsNewItemPending;
            bool committed = session.CommitRowEdit(dataSource);
            if (wasNew) ShowNewRowAfterCommit(session, scroll, selection, style, dataSource);
            else if (!committed)
                EnsureCurrentCellVisible(scroll, selection, style, dataSource.Columns, dataSource);
        }
        else if (_keyBindings.KeyFor(e) == KumikoKey.Escape && session is { IsEditing: false, IsRowEditing: true })
        {
            session.CancelRowEdit(dataSource);
            selection.NewRowColumn = -1;
        }
        else
        {
            return TryHandleNewRowKey(e, scroll, selection, style, dataSource);
        }

        selection.IsEditing = session.IsEditing;
        Redraw();
        e.Handled = true;
        return true;
    }

    /// <summary>
    /// Commits an open row edit before a gesture. <paramref name="targetRow"/> is the row a gesture on a cell is about: a
    /// row edit of that very row stays open. Returns false when the row was refused and the gesture must be skipped.
    /// </summary>
    private bool CommitRowEditBefore(KumikoSource dataSource, KumikoSelectionModel selection, int targetRow)
    {
        if (_editSession is not { IsRowEditing: true } session) return true;
        bool committed = session.LeaveRowFor(targetRow >= 0 ? dataSource.GetRowKey(targetRow) : null);
        selection.IsEditing = session.IsEditing;
        Redraw();
        return committed;
    }
}
