using System.ComponentModel;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Editing;

// Changing many cells of rows that are edited as a whole (#347, #350): each row is validated and ended like a row edit.
internal sealed partial class CellChangeBatch
{
    /// <summary>The cells of one item that are written.</summary>
    private sealed class RowWrite(object item)
    {
        public object Item { get; } = item;
        public List<KumikoPendingCell> Cells { get; } = new();
        /// <summary>The item while its edit is open.</summary>
        public IEditableObject? Editable { get; set; }

        public KumikoCellChange[] Changes => Cells.Where(cell => cell.Error == null)
            .Select(cell => new KumikoCellChange(cell.DataItem, cell.Column) { OldValue = cell.OldValue, NewValue = cell.Value }).ToArray();

        /// <summary>Refuses the row; the message goes to one of its cells and the others are refused with it.</summary>
        public void Refuse(CellValidationResult result, KumikoColumn? errorColumn)
        {
            Reported = Cells.Find(cell => ReferenceEquals(cell.Column, errorColumn)) ?? Cells[^1];
            foreach (var cell in Cells.Where(cell => cell.Error == null)) cell.Refuse(result);
        }

        public KumikoPendingCell? Reported { get; private set; }
    }

    private List<RowWrite>? _rows;

    /// <summary>Before the first write, while rows are edited as a whole: groups the cells by item and opens the items' edits.</summary>
    private void BeginRows(List<KumikoPendingCell> writes)
    {
        if (!session.UsesRowEdits) return;
        _rows = new();
        var byItem = new Dictionary<object, RowWrite>(ReferenceEqualityComparer.Instance);
        foreach (var cell in writes)
        {
            if (!byItem.TryGetValue(cell.DataItem, out var row))
            {
                byItem[cell.DataItem] = row = new RowWrite(cell.DataItem) { Editable = EditSession.TryBeginEdit(cell.DataItem) };
                _rows.Add(row);
            }
            row.Cells.Add(cell);
        }
    }

    /// <summary>
    /// After the writes: raises <see cref="EditSession.RowValidating"/> for every row that has changed cells, then ends the
    /// items' edits. The cells of a refused row are marked refused. Returns whether a row was refused.
    /// </summary>
    private bool EndRows(bool stopAtFirst)
    {
        if (_rows == null) return false;
        bool refused = false;
        var accepted = new List<RowWrite>();
        foreach (var row in _rows)
        {
            var changes = row.Changes;
            if (changes.Length == 0) continue; // nothing of the row is left: canceled with the refused cells
            var verdict = session.ValidateFormRow(row.Item, row.Cells[0].RowIndex, changes);
            if (verdict?.Result is { IsValid: false } result)
            {
                row.Refuse(result, verdict.ErrorColumn);
                refused = true;
                if (stopAtFirst) return true;
            }
            else accepted.Add(row);
        }

        foreach (var row in accepted)
        {
            try
            {
                row.Editable?.EndEdit();
                row.Editable = null;
            }
            catch (Exception ex) when (ex is not (OutOfMemoryException or InsufficientExecutionStackException))
            {
                row.Refuse(CellValidationResult.Error(ex.Message), null);
                refused = true;
                if (stopAtFirst) return true;
            }
        }
        return refused;
    }

    /// <summary>Cancels the items' edits that are still open: those of refused rows, or of every row when all is undone.</summary>
    private void CancelOpenRows()
    {
        if (_rows == null) return;
        foreach (var row in _rows.Where(row => row.Editable != null))
        {
            EditSession.TryCancelEdit(row.Editable!, row.Item);
            row.Editable = null;
        }
    }

    /// <summary>The cell to show for a batch that was refused: where a row's message belongs, else the first refused cell.</summary>
    private KumikoPendingCell FirstRefused(List<KumikoPendingCell> writes) =>
        _rows?.Find(row => row.Reported != null)?.Reported ?? writes.First(cell => cell.Error != null);

    /// <summary>Reports the rows that were written, as the commit of a row edit does.</summary>
    private void ReportRows()
    {
        if (_rows == null) return;
        foreach (var row in _rows)
        {
            if (row.Changes is { Length: > 0 } changes) session.RaiseFormRowSaved(row.Item, changes);
        }
    }
}
