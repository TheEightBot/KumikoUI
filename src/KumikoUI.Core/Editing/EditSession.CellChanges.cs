using KumikoUI.Core.Components;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Editing;

// Changing many cells without an editor (#350): the session's rules for one cell, used by CellChangeBatch.
public sealed partial class EditSession
{
    /// <summary>
    /// Whether a value can be written to a cell without its editor: the cell is not read-only and has somewhere to write, and
    /// no <see cref="CellBeginEdit"/> handler cancels.
    /// </summary>
    internal bool CanChangeCell(int row, int columnIndex, KumikoColumn column, object item, KumikoSource dataSource, out object? value)
    {
        value = null;
        if (!column.HasWriteTarget || IsCellReadOnly(item, column)) return false;
        if (column.IsChrome || column.ColumnType is KumikoColumnType.Image or KumikoColumnType.ProgressBar) return false;
        if (column is { EditorFactory: null, EditorDescriptor: null } &&
            (column.ColumnType is KumikoColumnType.Template or KumikoColumnType.Hyperlink or KumikoColumnType.Sparkline ||
             column.CustomCellRenderer is Rendering.IInteractiveCellRenderer)) return false;
        if (column.WritesToPropertyPath && !column.ResolvePath(item.GetType()).CanWrite(item)) return false;

        value = dataSource.GetCellValue(row, column);
        if (CellBeginEdit is not { } handlers) return true;
        var args = new CellBeginEditEventArgs(row, columnIndex, column, value, item);
        handlers(this, args);
        return !args.Cancel;
    }

    /// <summary>What <see cref="CellValidator"/> and the property's validation attributes say about a converted value.</summary>
    internal CellValidationResult? CheckValue(int row, int columnIndex, object item, KumikoColumn column, object? value, KumikoStrings strings)
    {
        var result = CellValidator?.Invoke(row, columnIndex, value);
        if (result is { IsValid: false }) return result;
        result = MoreSevere(result, ValidateAnnotations(item, column, value, strings));
        return result is { IsValid: true, ErrorMessage: null or "" } ? null : result;
    }

    /// <summary>Reports written cells one by one, as a commit does, each on the row it is on now.</summary>
    internal void RaiseValuesChanged(IReadOnlyList<KumikoCellChange> changes, KumikoSource dataSource)
    {
        if (CellValueChanged is not { } handlers) return;
        var columnIndexes = new Dictionary<KumikoColumn, int>();
        foreach (var change in changes)
        {
            if (!columnIndexes.TryGetValue(change.Column, out int column))
                columnIndexes[change.Column] = column = IndexOfColumn(dataSource, change.Column);
            handlers(this, new CellValueChangedEventArgs(
                dataSource.IndexOfRowKey(change.DataItem), column, change.Column, change.OldValue, change.NewValue)
                { DataItem = change.DataItem });
        }
    }

    /// <summary>Records the changes as one step of <see cref="UndoStack"/>; nothing while undo is not in use.</summary>
    internal void RecordChanges(IReadOnlyList<KumikoCellChange> changes, KumikoSource dataSource) =>
        _undoStack?.RecordRow(dataSource, changes);

    /// <summary>
    /// Reports a value that was refused outside an editor. An editor that is open on the cell takes its text and shows the
    /// message, as if the user had typed it there.
    /// </summary>
    internal void ReportRefusal(Input.KumikoPendingCell cell)
    {
        var refusal = cell.Validation ?? CellValidationResult.Error(string.Empty);
        if (IsCellBeingEdited(cell.RowIndex, cell.ColumnIndex))
        {
            if (cell.Text != null && _activeEditor is DrawnTextBox textBox)
            {
                textBox.SelectAll();
                textBox.PasteText(cell.Text);
            }
            CurrentValidation = refusal;
        }
        ValidationFailed?.Invoke(this, new CellValidationEventArgs(cell.RowIndex, cell.ColumnIndex, cell.Column, cell.DataItem,
            cell.Value ?? cell.Text, refusal, committed: false));
        NeedsRedraw?.Invoke(this, EventArgs.Empty);
    }
}
