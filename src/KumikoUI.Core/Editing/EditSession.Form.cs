using KumikoUI.Core.Models;

namespace KumikoUI.Core.Editing;

// Form edit mode (#364): the record's form instead of a cell editor, and the form model the hosts show.
public sealed partial class EditSession
{
    /// <summary>
    /// How an edit trigger edits: in the cell (<see cref="KumikoEditMode.InCell"/>, the default) or in a form built from
    /// the columns (<see cref="KumikoEditMode.Form"/>). In form mode <see cref="BeginEdit"/> opens no editor and raises
    /// <see cref="EditFormRequested"/> instead; Boolean cells still toggle in place. Switching to form mode commits an
    /// edit that is open (or cancels it when the commit is refused).
    /// </summary>
    public KumikoEditMode EditMode
    {
        get => _editMode;
        set
        {
            if (_editMode == value) return;
            _editMode = value;
            if (value == KumikoEditMode.Form && _isEditing && (_editDataSource == null || !CommitEdit(_editDataSource)))
                CancelEdit();
            if (value == KumikoEditMode.Form) EndRowEditNow(); // EditSession.Row.cs
        }
    }
    private KumikoEditMode _editMode;

    /// <summary>
    /// Raised in <see cref="KumikoEditMode.Form"/> mode when an edit trigger (a double tap, Enter, F2, typing, the row
    /// menu's Edit) fires on a data row of an editable grid: the host opens the form for
    /// <see cref="KumikoEditFormRequestedEventArgs.DataItem"/> (<see cref="CreateEditForm"/>).
    /// </summary>
    public event EventHandler<KumikoEditFormRequestedEventArgs>? EditFormRequested;

    /// <summary>
    /// Builds the form model for <paramref name="item"/>: one field per visible column the form can edit or show, in
    /// on-screen order, validated with <see cref="CellValidator"/> on commit. Every field is read-only in a read-only
    /// grid (<see cref="IsReadOnly"/>). Save or cancel every form you create: an open one keeps the row of a
    /// <see cref="KumikoSource.VirtualSource"/> loaded. See <see cref="KumikoEditForm"/>.
    /// </summary>
    /// <param name="dataSource">The grid's source: its columns, culture and strings, and the items the form writes to.</param>
    /// <param name="item">The record to edit, or the new record to add.</param>
    /// <param name="isNewItem">True for a new record: it is added to the items source when the form saves, and not
    /// before.</param>
    /// <returns>The form.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="dataSource"/> or <paramref name="item"/> is null.</exception>
    public KumikoEditForm CreateEditForm(KumikoSource dataSource, object item, bool isNewItem = false)
    {
        ArgumentNullException.ThrowIfNull(dataSource);
        ArgumentNullException.ThrowIfNull(item);
        return new KumikoEditForm(this, dataSource, item, isNewItem);
    }

    private void RequestEditForm(int rowIndex, int columnIndex, KumikoColumn column, KumikoSource dataSource)
    {
        if (rowIndex < 0 || rowIndex >= dataSource.RowCount || dataSource.IsNonDataRow(rowIndex)) return;
        if (dataSource.GetItem(rowIndex) is not { } item) return;
        EditFormRequested?.Invoke(this, new KumikoEditFormRequestedEventArgs(rowIndex, columnIndex, column, item, dataSource));
    }

    /// <summary>Reports a value a form wrote, like an in-cell commit does.</summary>
    internal void RaiseFormValueChanged(CellValueChangedEventArgs e) => CellValueChanged?.Invoke(this, e);
}
