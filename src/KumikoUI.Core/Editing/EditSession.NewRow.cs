using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Editing;

// The item being added in the new-item row (#348): a row edit (EditSession.Row.cs) of an item that is not in the
// collection yet. Its cells have the row index -1 (NewRowLayout.RowIndex).
public sealed partial class EditSession
{
    private bool _rowIsNew;   // the open row edit is of an item being added

    /// <summary>
    /// Raised when an item is about to be added in the new-item row: a handler supplies it
    /// (<see cref="KumikoAddingNewItemEventArgs.NewItem"/>) with its initial values, or cancels.
    /// </summary>
    public event EventHandler<KumikoAddingNewItemEventArgs>? AddingNewItem;

    /// <summary>
    /// Raised after an item was added to the collection, by the new-item row (after <see cref="RowEditEnded"/>) or by an
    /// edit form for a new record.
    /// </summary>
    public event EventHandler<KumikoNewItemCommittedEventArgs>? NewItemCommitted;

    /// <summary>Whether an item is being added: it is in edit and not in the collection yet.</summary>
    public bool IsNewItemPending => _rowIsNew;

    /// <summary>The item being added (also <see cref="RowEditItem"/>), or null.</summary>
    public object? PendingNewItem => _rowIsNew ? _rowItem : null;

    /// <summary>Whether edits belong to a row edit: in row mode, and always while an item is being added.</summary>
    internal bool UsesRowEdits => _rowEditMode == KumikoEditCommitUnit.Row || _rowIsNew;

    /// <summary>Raised when <see cref="IsReadOnly"/> changed.</summary>
    internal event Action? IsReadOnlyChanged;

    /// <summary>
    /// Starts adding an item in the new-item row (<see cref="KumikoSource.NewRowPosition"/>): an open edit and an open row
    /// edit commit, <see cref="AddingNewItem"/> supplies the item, and a row edit of it opens, in either
    /// <see cref="EditCommitUnit"/>. No cell editor opens; the hosts' <c>BeginAddNew</c> opens the first one.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The item is not in the collection until <see cref="CommitRowEdit"/> accepted it: its cells are validated one by one
    /// as any other cell's, then <see cref="RowValidating"/>, <see cref="System.ComponentModel.IEditableObject.EndEdit"/>,
    /// the insertion at the end of the collection, <see cref="RowEditEnded"/> and <see cref="NewItemCommitted"/> follow.
    /// <see cref="CancelRowEdit"/> drops it. Leaving the row commits it, or drops it when nothing was entered. Events and
    /// <see cref="CellValidator"/> report its cells with the row index -1.
    /// </para>
    /// <para>In <see cref="KumikoEditMode.Form"/> mode <see cref="EditFormRequested"/> is raised for the item instead.</para>
    /// </remarks>
    /// <param name="dataSource">The grid's source.</param>
    /// <returns>Whether an item is being added now. False when the new-item row is not shown, an open edit was refused, the
    /// event was canceled, there is no item, or a form was requested.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="dataSource"/> is null.</exception>
    public bool BeginAddNew(KumikoSource dataSource)
    {
        ArgumentNullException.ThrowIfNull(dataSource);
        if (_rowIsNew) return true;
        if (_isReadOnly || _rowEnding || !dataSource.IsNewRowShown) return false;
        if (_isEditing && !CommitEdit(_editDataSource ?? dataSource)) return false;
        if (_isEditing) CancelEdit(); // a CellEndEdit handler started another edit
        if (!LeaveRow()) return false;

        var args = new KumikoAddingNewItemEventArgs();
        AddingNewItem?.Invoke(this, args);
        if (args.Cancel || (args.NewItem ?? dataSource.CreateNewItem()) is not { } item) return false;
        if (_rowItem != null || _isEditing || _isReadOnly || !dataSource.IsNewRowShown) return false; // the handler changed the grid

        if (EditMode == KumikoEditMode.Form)
        {
            RequestNewItemForm(dataSource, item);
            return false;
        }

        if (RowSelection is { } selection && !selection.MoveToNewRow()) return false;
        OpenRow(dataSource, item, isNew: true);
        NeedsRedraw?.Invoke(this, EventArgs.Empty);
        return true;
    }

    private void RequestNewItemForm(KumikoSource dataSource, object item)
    {
        if (dataSource.Columns.Count == 0) return;
        int column = Math.Max(0, dataSource.ToColumnIndex(0));
        EditFormRequested?.Invoke(this, new KumikoEditFormRequestedEventArgs(
            NewRowLayout.RowIndex, column, dataSource.Columns[column], item, dataSource)
        {
            IsNewItem = true,
        });
    }

    /// <summary>
    /// Ends the row edit because something else is about to happen: commits it, or drops a new item nothing was entered
    /// in. Returns false when it was refused and stays open.
    /// </summary>
    internal bool LeaveRow()
    {
        if (_rowSource is not { } source) return true;
        if (_rowIsNew && !_rowEnding)
        {
            if (_isEditing && !CommitEdit(_editDataSource ?? source)) return false;
            if (!_rowIsNew) return true; // a handler ended it
            if (_rowChanges.TrueForAll(change => Equals(change.OldValue, change.NewValue)))
            {
                CancelRowEdit(source);
                return !_rowIsNew;
            }
        }
        return CommitRowEdit(source);
    }

    /// <summary>Adds the new item to the collection; a collection that refuses it refuses the row, which goes on being edited.</summary>
    private bool TryInsertNewItem(KumikoSource source, object item)
    {
        // A handler that added the item itself must not get it twice
        if (source.LastSourceIndexOf(item) >= 0 || source.TryAddItem(item)) return true;
        try { _rowEditable?.BeginEdit(); }
        catch (Exception ex) when (ex is not (OutOfMemoryException or InsufficientExecutionStackException))
        {
            System.Diagnostics.Trace.TraceWarning($"KumikoUI: BeginEdit of {item.GetType().FullName} threw: {ex.Message}");
        }
        RefuseRow(CellValidationResult.Error(source.Strings.EditFormCannotAdd), null);
        return false;
    }

    internal void RaiseNewItemCommitted(KumikoSource source, object item) =>
        NewItemCommitted?.Invoke(this, new KumikoNewItemCommittedEventArgs(item, source.LastSourceIndexOf(item)));

    // ── Cells by row index, the new item's included ─────────────

    /// <summary>The item of a cell that may be edited: a data row's, or the one being added for the row index -1.</summary>
    private bool TryGetRowItem(KumikoSource dataSource, int rowIndex, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out object? item)
    {
        if (rowIndex == NewRowLayout.RowIndex) item = PendingNewItem;
        else if (rowIndex < 0 || rowIndex >= dataSource.RowCount || dataSource.IsNonDataRow(rowIndex)) item = null;
        else item = dataSource.GetItem(rowIndex);
        return item != null;
    }

    private object? RowKeyAt(KumikoSource dataSource, int rowIndex) =>
        rowIndex == NewRowLayout.RowIndex ? PendingNewItem : dataSource.GetRowKey(rowIndex);
}
