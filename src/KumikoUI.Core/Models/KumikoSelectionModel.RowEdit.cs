namespace KumikoUI.Core.Models;

// Row edits (#351): the current cell leaves a row that is being edited only once the row committed.
public sealed partial class KumikoSelectionModel
{
    private Editing.EditSession? _rowEdit;

    /// <summary>Lets <paramref name="session"/>'s row edits hold the current cell in their row. Cheap to repeat.</summary>
    internal void FollowRowEdits(Editing.EditSession session)
    {
        if (ReferenceEquals(_rowEdit, session)) return;
        _rowEdit = session;
        session.RowSelection = this;
    }

    /// <summary>
    /// Commits an open row edit when the current cell is about to go to another row. Returns false when it was refused:
    /// the current cell is then on the cell in error. The commit may move rows, so <paramref name="row"/> follows its key.
    /// </summary>
    private bool CommitRowEditBeforeLeaving(ref int row)
    {
        if (_rowEdit is not { IsRowEditing: true } session) return true;
        var key = row >= 0 ? Source.GetRowKey(row) : null;
        if (ReferenceEquals(key, session.RowEditItem)) return true;
        if (!session.LeaveRowFor(key)) return false;
        if (key != null && row >= 0) row = Source.IndexOfRowKey(key);
        return true;
    }
}
