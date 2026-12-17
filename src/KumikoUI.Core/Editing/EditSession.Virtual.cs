namespace KumikoUI.Core.Editing;

// Edits of a virtual source's rows (#360).
public sealed partial class EditSession
{
    /// <summary>
    /// The row being edited is about to go, because of another sort, filter or page size, fewer rows or another source: the
    /// edit commits while the item is still a row, or is canceled when the commit is refused.
    /// </summary>
    private void OnVirtualRowsDropping(int firstRow)
    {
        if (_isCommitting || _rowEnding) return;
        if (_isEditing && _editDataSource!.VirtualRowOf(_editItem!) >= firstRow && !CommitEdit(_editDataSource)) CancelEdit();
        if (_rowSource is { } source && !_rowIsNew && source.VirtualRowOf(_rowItem!) >= firstRow && !LeaveRow()) CancelRowEdit(source);
    }
}
