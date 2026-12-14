using KumikoUI.Core.Models;

namespace KumikoUI.Core.Editing;

// Undo and redo of committed edits (#363): writing a step of the KumikoUndoStack and reporting it.
public sealed partial class EditSession
{
    /// <summary>The undo history of the committed edits. Set <see cref="KumikoUndoStack.IsEnabled"/> to use it.</summary>
    public KumikoUndoStack UndoStack => _undoStack ??= new KumikoUndoStack(this);
    private KumikoUndoStack? _undoStack;

    /// <summary>
    /// Commits what is open, so it is the step that is undone. False when that was refused, or when nothing can be undone
    /// now: a read-only grid, or an item being added, which Escape drops.
    /// </summary>
    internal bool TryCloseBeforeUndo(KumikoSource source)
    {
        if (_isReadOnly || IsNewItemPending || _rowEnding || _isCommitting) return false;
        if (_isEditing && !CommitEdit(_editDataSource ?? source)) return false;
        if (_isEditing) CancelEdit(); // a CellEndEdit handler started another edit
        return LeaveRow();
    }

    /// <summary>
    /// Writes a step's old values (for a redo its new ones) as one change of the view. Every cell is checked before the
    /// first one is written, so a validator that throws leaves the items alone.
    /// </summary>
    internal (KumikoCellChange[] Changes, KumikoUndoSkippedChange[] Skipped) ApplyStep(
        KumikoSource source, KumikoUndoStack.Step step, bool redo)
    {
        var skipped = new List<KumikoUndoSkippedChange>();
        var allowed = new List<KumikoCellChange>(step.Changes.Length);
        var present = source.FindSourceItems(step.Changes.Select(change => change.DataItem));
        foreach (var recorded in step.Changes)
        {
            var change = redo ? recorded : recorded with { OldValue = recorded.NewValue, NewValue = recorded.OldValue };
            if (WhyNotApplied(source, change, present, validate: redo) is { } reason)
                skipped.Add(new KumikoUndoSkippedChange(change, reason));
            else
                allowed.Add(change);
        }

        // Undone from the last change to the first, for setters that depend on each other
        if (!redo) allowed.Reverse();
        var written = new List<KumikoCellChange>(allowed.Count);
        using (source.BeginUpdate())
        {
            foreach (var change in allowed)
            {
                if (source.TrySetItemValue(change.DataItem, change.Column, change.NewValue, out _)) written.Add(change);
                else skipped.Add(new KumikoUndoSkippedChange(change, KumikoUndoSkipReason.Refused));
            }
            if (redo)
            {
                // The items' own rules, with every value in place
                for (int i = written.Count - 1; i >= 0; i--)
                {
                    var change = written[i];
                    if (ValidateItem(change.DataItem, change.Column) is not { IsValid: false }) continue;
                    source.TrySetItemValue(change.DataItem, change.Column, change.OldValue, out _);
                    written.RemoveAt(i);
                    skipped.Add(new KumikoUndoSkippedChange(change, KumikoUndoSkipReason.Refused));
                }
            }
        }
        if (!redo) written.Reverse();
        // What the items hold now: a setter may round, or depend on the cells written after it
        for (int i = 0; i < written.Count; i++)
            written[i] = written[i] with { NewValue = KumikoSource.ReadItemValue(written[i].DataItem, written[i].Column) };
        return (written.ToArray(), skipped.ToArray());
    }

    private KumikoUndoSkipReason? WhyNotApplied(KumikoSource source, KumikoCellChange change, HashSet<object> present, bool validate)
    {
        if (!present.Contains(change.DataItem)) return KumikoUndoSkipReason.ItemRemoved;
        int column = IndexOfColumn(source, change.Column);
        if (column < 0) return KumikoUndoSkipReason.ColumnRemoved;
        if (IsCellReadOnly(change.DataItem, change.Column)) return KumikoUndoSkipReason.ReadOnly;
        if (!Equals(KumikoSource.ReadItemValue(change.DataItem, change.Column), change.OldValue)) return KumikoUndoSkipReason.ValueChanged;
        if (!validate) return null;
        if (CellValidator?.Invoke(source.IndexOfItem(change.DataItem), column, change.NewValue) is { IsValid: false } ||
            ValidateAnnotations(change.DataItem, change.Column, change.NewValue, source.Strings) is { IsValid: false })
            return KumikoUndoSkipReason.Refused;
        return null;
    }

    /// <summary>Makes the first changed cell current, raises <see cref="CellValueChanged"/> for each one, and announces the step.</summary>
    internal void ReportStep(KumikoSource source, KumikoCellChange[] changes, int skipped, bool redo)
    {
        if (changes.Length > 0)
        {
            var first = changes[0];
            int row = source.IndexOfItem(first.DataItem);
            // Not while a background rebuild is pending: expanding would do it here, on the UI thread
            if (row < 0 && source.GroupDescriptions.Count > 0 && !source.IsViewUpdatePending) row = source.ExpandToItem(first.DataItem);
            int column = IndexOfColumn(source, first.Column);
            if (row >= 0 && column >= 0) RowSelection?.SetCurrentCell(row, column);
            NeedsRedraw?.Invoke(this, EventArgs.Empty);
        }
        EditorAnnouncementRequested?.Invoke(KumikoAnnouncements.UndoApplied(source, changes, skipped, redo));

        foreach (var change in changes)
        {
            CellValueChanged?.Invoke(this, new CellValueChangedEventArgs(
                source.IndexOfItem(change.DataItem), IndexOfColumn(source, change.Column), change.Column, change.OldValue, change.NewValue)
            {
                DataItem = change.DataItem,
            });
        }
    }
}
