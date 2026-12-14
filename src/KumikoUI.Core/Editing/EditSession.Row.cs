using System.ComponentModel;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Editing;

// Row edits (#351): the committed cells of a row kept or discarded together. A row edit is opened by the first cell
// value written to an item, so nothing here runs in the default Cell mode.
public sealed partial class EditSession
{
    private readonly List<KumikoCellChange> _rowChanges = new();
    private object? _rowItem;
    private KumikoSource? _rowSource;
    private IEditableObject? _rowEditable;   // the item, when BeginEdit was called on it
    private int _rowIndex = -1;              // where the item is shown now, or -1
    private bool _rowWriting;                // a cell of the row is being written: the row stays open meanwhile
    private bool _rowEnding;                 // the row is being validated, committed or canceled
    private bool _rowWarningShown;
    private CellValidationResult? _rowValidation;
    private KumikoSource? _cellSource;       // the source of a cell written without a row edit
    private KumikoColumn? _rowErrorColumn;

    /// <summary>The selection whose current cell shows where a refused row is wrong.</summary>
    internal KumikoSelectionModel? RowSelection { get; set; }

    /// <summary>
    /// What one edit transaction covers: each cell on its own (<see cref="KumikoEditCommitUnit.Cell"/>, the default), or the
    /// cells of a row together (<see cref="KumikoEditCommitUnit.Row"/>).
    /// </summary>
    /// <remarks>
    /// In <see cref="KumikoEditCommitUnit.Row"/> mode cells are still converted, validated, written and reported one by one
    /// (<see cref="CellValueChanged"/>). The first value written to an item opens a row edit:
    /// <see cref="IEditableObject.BeginEdit"/> is called once on an item that has it. The row commits
    /// (<see cref="CommitRowEdit"/>) when the current cell leaves it, before the grid sorts, filters, groups or gets other
    /// items, and on Ctrl/Cmd+Enter. Escape with no open editor cancels it (<see cref="CancelRowEdit"/>). Switching back to
    /// <see cref="KumikoEditCommitUnit.Cell"/> commits an open row edit, or cancels it when the commit is refused.
    /// </remarks>
    public KumikoEditCommitUnit EditCommitUnit
    {
        get => _rowEditMode;
        set
        {
            if (_rowEditMode == value) return;
            if (value == KumikoEditCommitUnit.Cell) EndRowEditNow();
            _rowEditMode = value;
        }
    }
    private KumikoEditCommitUnit _rowEditMode;

    /// <summary>Whether a row edit is open: a value of <see cref="RowEditItem"/> was changed and not committed with its row yet.</summary>
    public bool IsRowEditing => _rowItem != null;

    /// <summary>The item of the open row edit, or null.</summary>
    public object? RowEditItem => _rowItem;

    /// <summary>The visible row of the open row edit, or -1.</summary>
    internal int RowEditIndex => _rowItem != null ? _rowIndex : -1;

    /// <summary>The verdict that refused the open row edit and is still shown, or null.</summary>
    internal CellValidationResult? RowValidation => _rowValidation;

    /// <summary>The column <see cref="RowValidation"/> is shown at.</summary>
    internal KumikoColumn? RowErrorColumn => _rowErrorColumn;

    /// <summary>
    /// Raised before a row edit commits, with the new values in the item: set
    /// <see cref="KumikoRowValidatingEventArgs.Result"/> to an error to keep the row in edit, for rules over several
    /// cells. An edit form (<see cref="KumikoEditForm"/>) raises it too when it saves, in either
    /// <see cref="EditCommitUnit"/>.
    /// </summary>
    public event EventHandler<KumikoRowValidatingEventArgs>? RowValidating;

    /// <summary>
    /// Raised after a row edit was committed or canceled, when the session is no longer editing the row: the place to
    /// save the record. An edit form (<see cref="KumikoEditForm"/>) raises it too when it saved.
    /// </summary>
    public event EventHandler<KumikoRowEditEndedEventArgs>? RowEditEnded;

    // ── Commit and cancel ───────────────────────────────────────

    /// <summary>
    /// Commits the open row edit: an open cell editor is committed first, then <see cref="RowValidating"/> is raised,
    /// <see cref="IEditableObject.EndEdit"/> is called on an item that has it, and <see cref="RowEditEnded"/> is raised.
    /// </summary>
    /// <remarks>
    /// A refused row stays in edit: the current cell moves to <see cref="KumikoRowValidatingEventArgs.ErrorColumn"/>, the
    /// message is shown there and <see cref="ValidationFailed"/> reports it. An <see cref="IEditableObject.EndEdit"/> that
    /// throws (a data row that breaks a constraint) refuses the row with the exception's message.
    /// </remarks>
    /// <param name="dataSource">The source the row belongs to.</param>
    /// <returns>True when no row edit is open afterwards (also when there was none); false when the cell or the row was
    /// refused.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="dataSource"/> is null.</exception>
    public bool CommitRowEdit(KumikoSource dataSource)
    {
        ArgumentNullException.ThrowIfNull(dataSource);
        if (UsesRowEdits && _isEditing && !CommitEdit(_editDataSource ?? dataSource)) return false;
        if (_rowItem is not { } item) return true;
        if (_rowEnding) return false; // a handler of the row's own events
        var source = _rowSource!;

        _rowEnding = true;
        try
        {
            if (RowValidating != null)
            {
                var args = new KumikoRowValidatingEventArgs(item, _rowIndex, _rowChanges.ToArray());
                RowValidating.Invoke(this, args);
                if (!ReferenceEquals(_rowItem, item)) return _rowItem == null; // the handler canceled the row edit
                if (Blocks(args.Result, ref _rowWarningShown))
                {
                    RefuseRow(args.Result!, args.ErrorColumn);
                    return false;
                }
            }

            try
            {
                _rowEditable?.EndEdit();
            }
            catch (Exception ex) when (ex is not (OutOfMemoryException or InsufficientExecutionStackException))
            {
                RefuseRow(CellValidationResult.Error(ex.Message), null);
                return false;
            }
            if (_rowIsNew && !TryInsertNewItem(source, item)) return false; // EditSession.NewRow.cs (#348)
        }
        finally
        {
            _rowEnding = false;
        }

        CloseRow(source, item, committed: true);
        return true;
    }

    /// <summary>
    /// Cancels the open row edit: an open cell editor is closed, <see cref="IEditableObject.CancelEdit"/> is called on an
    /// item that has it, every cell that still differs gets its first value back (the last changed one first, as one
    /// change), and <see cref="RowEditEnded"/> is raised. No <see cref="CellValueChanged"/> is raised for the restored
    /// cells. Does nothing without an open row edit.
    /// </summary>
    /// <param name="dataSource">The source the row belongs to.</param>
    /// <exception cref="ArgumentNullException"><paramref name="dataSource"/> is null.</exception>
    public void CancelRowEdit(KumikoSource dataSource)
    {
        ArgumentNullException.ThrowIfNull(dataSource);
        if (_rowItem is not { } item) return;
        if (_isEditing) CancelEdit();
        if (!ReferenceEquals(_rowItem, item)) return; // a CellEndEdit handler ended the row
        var source = _rowSource!;

        bool wasEnding = _rowEnding;
        _rowEnding = true;
        try
        {
            RestoreItem(source, item);
        }
        finally
        {
            _rowEnding = wasEnding;
        }
        CloseRow(source, item, committed: false);
    }

    private void RestoreItem(KumikoSource source, object item)
    {
        using (source.BeginUpdate())
        {
            if (_rowEditable != null) TryCancelEdit(_rowEditable, item);

            // Items without IEditableObject, columns it does not cover (a value setter), an empty CancelEdit
            for (int i = _rowChanges.Count - 1; i >= 0; i--)
            {
                var change = _rowChanges[i];
                if (!Equals(KumikoSource.ReadItemValue(item, change.Column), change.OldValue))
                    source.TrySetItemValue(item, change.Column, change.OldValue, out _);
            }
            source.NotifyItemEdited(item);
        }
    }

    /// <summary>Forgets the row edit, then reports it: handlers see a session that is no longer editing the row.</summary>
    private void CloseRow(KumikoSource source, object item, bool committed)
    {
        var changes = _rowChanges.Where(change => !Equals(change.OldValue, change.NewValue)).ToArray();
        bool isNew = _rowIsNew;
        if (!isNew) source.HoldItem(item); // loaded again only after RowEditEnded, where the record is saved
        try
        {
            ForgetRow(source);
            ReportRowEnd(source, item, isNew, changes, committed);
        }
        finally
        {
            if (!isNew) source.LetItem(item);
        }
    }

    private void ReportRowEnd(KumikoSource source, object item, bool isNew, KumikoCellChange[] changes, bool committed)
    {
        if (committed && !isNew) _undoStack?.RecordRow(source, changes); // one step for the row (#363)
        NeedsRedraw?.Invoke(this, EventArgs.Empty);
        if (committed || !isNew || changes.Length > 0)
            EditorAnnouncementRequested?.Invoke(!committed ? source.Strings.AnnounceRowRestored
                : isNew ? source.Strings.AnnounceRowAdded : source.Strings.AnnounceRowSaved);
        RowEditEnded?.Invoke(this, new KumikoRowEditEndedEventArgs(item, committed, changes));
        if (isNew && committed) RaiseNewItemCommitted(source, item);
    }

    private void ForgetRow(KumikoSource source)
    {
        source.ViewChanged -= OnRowViewChanged;
        source.ItemsReplacing -= EndRowEditNow;
        source.NewRowHiding -= EndRowEditNow;
        source.VirtualRowsDropping -= OnVirtualRowsDropping;
        if (!_rowIsNew) source.LetItem(_rowItem!);
        if (_rowIsNew) source.InvalidateNewRowText();
        _rowIsNew = false;
        _rowChanges.Clear();
        _rowItem = null;
        _rowSource = null;
        _rowEditable = null;
        _rowIndex = -1;
        _rowWriting = false;
        _rowWarningShown = false;
        ClearRowValidation();
    }

    /// <summary>Ends the row edit where it cannot stay open: commits it, or cancels it when the commit is refused.</summary>
    internal void EndRowEditNow()
    {
        if (!UsesRowEdits || _rowEnding) return;
        if (_isEditing && !CommitEdit(_editDataSource!)) CancelEdit();
        if (_rowSource is { } source && !LeaveRow()) CancelRowEdit(source);
    }

    /// <summary>
    /// Commits the row edit when it is on another item than <paramref name="nextItem"/>: the current cell, or an edit, is
    /// about to go there. Returns false when the row was refused and the move must not happen.
    /// </summary>
    internal bool LeaveRowFor(object? nextItem) =>
        _rowItem == null || ReferenceEquals(_rowItem, nextItem) || LeaveRow();

    // ── Validation ──────────────────────────────────────────────

    /// <summary>Whether a row verdict stops the commit: an error does, a warning once (<paramref name="warningShown"/>).</summary>
    internal static bool Blocks(CellValidationResult? result, ref bool warningShown)
    {
        if (result == null) return false;
        if (!result.IsValid) return true;
        if (warningShown || result.Severity != ValidationSeverity.Warning || string.IsNullOrEmpty(result.ErrorMessage)) return false;
        return warningShown = true;
    }

    /// <summary>Raises <see cref="RowValidating"/> for an edit form about to save; null without a handler.</summary>
    internal KumikoRowValidatingEventArgs? ValidateFormRow(object item, int rowIndex, IReadOnlyList<KumikoCellChange> changes)
    {
        if (RowValidating is not { } handler) return null;
        var args = new KumikoRowValidatingEventArgs(item, rowIndex, changes);
        handler(this, args);
        return args;
    }

    /// <summary>Raises <see cref="RowEditEnded"/> for a saved edit form.</summary>
    internal void RaiseFormRowSaved(object item, IReadOnlyList<KumikoCellChange> changes) =>
        RowEditEnded?.Invoke(this, new KumikoRowEditEndedEventArgs(item, committed: true, changes));

    private void RefuseRow(CellValidationResult result, KumikoColumn? errorColumn)
    {
        var source = _rowSource!;
        var item = _rowItem!;
        int column = errorColumn != null ? IndexOfColumn(source, errorColumn) : -1;
        if (column < 0 && _rowChanges.Count > 0) column = IndexOfColumn(source, _rowChanges[^1].Column);
        if (column < 0) column = Math.Max(0, RowSelection?.CurrentCell.Column ?? 0);
        if (column >= source.Columns.Count) return;

        _rowErrorColumn = source.Columns[column];
        _rowValidation = result;
        if (_rowIsNew) { if (RowSelection != null) RowSelection.NewRowColumn = column; }
        else if (_rowIndex >= 0) RowSelection?.SetCurrentCell(_rowIndex, column);
        ValidationFailed?.Invoke(this, new CellValidationEventArgs(
            _rowIndex, column, _rowErrorColumn, item, KumikoSource.ReadItemValue(item, _rowErrorColumn), result, committed: false));
        NeedsRedraw?.Invoke(this, EventArgs.Empty);
    }

    private void ClearRowValidation()
    {
        _rowValidation = null;
        _rowErrorColumn = null;
    }

    // ── The cells of the row ────────────────────────────────────

    /// <summary>
    /// Called before a cell value is written: in row mode it opens the row edit of <paramref name="item"/>, or goes on
    /// with it. Pair it with <see cref="EndRowWrite"/>. Returns whether the row edit was opened here.
    /// </summary>
    private bool BeginRowWrite(KumikoSource source, object item)
    {
        if (!UsesRowEdits)
        {
            _cellSource = source;
            return false;
        }
        _rowWriting = true;
        if (_rowItem != null) return false;
        OpenRow(source, item, isNew: false);
        return true;
    }

    /// <summary>Opens the row edit of <paramref name="item"/>; <paramref name="isNew"/> for one that is being added (#348).</summary>
    private void OpenRow(KumikoSource source, object item, bool isNew)
    {
        _rowItem = item;
        _rowSource = source;
        _rowIsNew = isNew;
        _rowIndex = isNew ? -1 : source.IndexOfRowKey(item);
        source.ViewChanged += OnRowViewChanged;
        source.ItemsReplacing += EndRowEditNow;
        source.NewRowHiding += EndRowEditNow;
        source.VirtualRowsDropping += OnVirtualRowsDropping;
        if (!isNew) source.HoldItem(item);
        _rowEditable = TryBeginEdit(item);
    }

    /// <summary>Opens the edit of an item that has one; null for other items, and when it threw.</summary>
    internal static IEditableObject? TryBeginEdit(object item)
    {
        if (item is not IEditableObject editable) return null;
        try
        {
            editable.BeginEdit();
            return editable;
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or InsufficientExecutionStackException))
        {
            System.Diagnostics.Trace.TraceWarning($"KumikoUI: BeginEdit of {item.GetType().FullName} threw: {ex.Message}");
            return null;
        }
    }

    /// <summary>Cancels an item's edit; what it throws is traced.</summary>
    internal static void TryCancelEdit(IEditableObject editable, object item)
    {
        try
        {
            editable.CancelEdit();
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or InsufficientExecutionStackException))
        {
            System.Diagnostics.Trace.TraceWarning($"KumikoUI: CancelEdit of {item.GetType().FullName} threw: {ex.Message}");
        }
    }

    /// <summary>
    /// The write is over: records the change, or closes a row edit opened for a value that was refused
    /// (<paramref name="opened"/>, <paramref name="written"/> false) as if it had never been.
    /// </summary>
    private void EndRowWrite(bool opened, bool written, object item, KumikoColumn column, object? oldValue, object? newValue)
    {
        _rowWriting = false;
        if (_rowItem == null)
        {
            if (written) _undoStack?.RecordCell(_cellSource!, item, column, oldValue); // a step of its own (#363)
            return;
        }
        if (written)
        {
            int index = _rowChanges.FindIndex(change => ReferenceEquals(change.Column, column));
            if (index >= 0) _rowChanges[index] = _rowChanges[index] with { NewValue = newValue };
            else _rowChanges.Add(new KumikoCellChange(item, column) { OldValue = oldValue, NewValue = newValue });
            _rowWarningShown = false;
            ClearRowValidation();
            if (_rowIsNew) _rowSource!.InvalidateNewRowText();
        }
        else if (opened)
        {
            var source = _rowSource!;
            if (_rowEditable != null) TryCancelEdit(_rowEditable, item);
            ForgetRow(source);
        }
    }

    /// <summary>After a cell's events: a write that took the row out of the view (a filter it no longer passes) ends the row edit.</summary>
    private void AfterRowWrite()
    {
        if (_rowIsNew) _rowSource!.InvalidateNewRowText(); // a handler may have set other properties
        else if (_rowItem != null && _rowIndex < 0 && !_rowWriting) EndRowOutOfView();
    }

    private void OnRowViewChanged(object? sender, KumikoViewChangedEventArgs e)
    {
        if (_rowItem == null || _rowIsNew || !e.IsStructural) return;
        _rowIndex = e.GetViewRow(_rowItem);
        if (_rowIndex < 0 && !_rowWriting && !_rowEnding) EndRowOutOfView();
    }

    /// <summary>
    /// The item left the view. One that is still in the collection (filtered out, in a collapsed group) commits, or is
    /// restored when that is refused; one that was removed from outside is restored.
    /// </summary>
    private void EndRowOutOfView()
    {
        if (_rowSource!.ContainsSourceItem(_rowItem!)) EndRowEditNow();
        else CancelRowEdit(_rowSource);
    }

    // ── Rendering ───────────────────────────────────────────────

    /// <summary>The refused row's message at its cell, while no editor is open there.</summary>
    internal void DrawRowValidation(IDrawingContext ctx, KumikoRect cellBounds)
    {
        if (!_isEditing && _rowValidation is { } validation) DrawValidation(ctx, cellBounds, validation);
    }
}
