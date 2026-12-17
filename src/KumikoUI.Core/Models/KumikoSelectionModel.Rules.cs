namespace KumikoUI.Core.Models;

// Which rows can be selected, and canceling a change before it is applied (#357).
public sealed partial class KumikoSelectionModel
{
    private Func<object, bool>? _canSelectItem;

    // How many rows of the view CanSelectItem accepts, for CheckAllState: counted once per view and rule, not per read.
    private int _selectableCount = -1;

    // SelectionChanging is being raised: the selection cannot be changed from inside it.
    private bool _raisingChanging;

    /// <summary>
    /// Decides which items can be selected: it gets a data item and returns <c>false</c> for one that must never join
    /// the selection (a locked or archived record, say). <c>null</c>, the default, lets every data row be selected.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every way to select asks it: taps, Ctrl and Shift selection, the keyboard, Ctrl+A, a selection column's boxes,
    /// the methods of this class and bound view-model properties. A rejected item is skipped without an error, so a
    /// range or a select-all takes the rows that can be selected and leaves the rest. A click or a navigation key that
    /// lands on a rejected row moves the current cell there, so it can be read and edited, and leaves the selection
    /// as it was.
    /// </para>
    /// <para>
    /// Setting it drops the selected items it rejects. When the state it reads changes later, call
    /// <see cref="RefreshSelectability"/>: until then, items that are selected already stay selected. Keep it fast: a
    /// select-all calls it once per row.
    /// </para>
    /// </remarks>
    public Func<object, bool>? CanSelectItem
    {
        get => _canSelectItem;
        set
        {
            _canSelectItem = value;
            RefreshSelectability();
        }
    }

    /// <summary>
    /// Raised before the selection changes, with the items that would be added and removed. Set
    /// <see cref="KumikoSelectionChangingEventArgs.Cancel"/> to keep the selection: <see cref="SelectionChanged"/> is
    /// then not raised and bound properties keep their values. The selection still has its old content while the
    /// event is raised.
    /// </summary>
    /// <remarks>
    /// Not raised when items leave the selection because they left the view (filtered out, removed, or inside a
    /// collapsed group), nor by <see cref="RefreshSelectability"/>: those changes cannot be refused. Canceling does not
    /// stop the current cell from moving to a clicked or navigated row, but a canceled <see cref="Clear()"/> or bound
    /// <c>SelectedItem</c> leaves the current cell too. The selection cannot be changed from a handler; that throws an
    /// <see cref="InvalidOperationException"/>.
    /// </remarks>
    public event EventHandler<KumikoSelectionChangingEventArgs>? SelectionChanging;

    /// <summary>
    /// Asks <see cref="CanSelectItem"/> again about the selected items and drops those it now rejects, raising one
    /// <see cref="SelectionChanged"/> when any was dropped. Call it after the state the function reads changed. Nothing
    /// is added to the selection, and <see cref="SelectionChanging"/> is not raised.
    /// </summary>
    /// <remarks>
    /// When <see cref="Unit"/> selects cells, a range keeps covering the rows the function rejects, as it covers group
    /// rows: their cells are not selected, and are again once the function accepts them.
    /// </remarks>
    public void RefreshSelectability()
    {
        _selectableCount = -1;
        SelectabilityVersion++;
        if (SelectsCells)
        {
            _cellView = null;
            _cellState = null;
            ReportCellChange();
            return;
        }
        if (_canSelectItem == null || _items.Count == 0) return;

        var rejected = _items.Where(item => !IsSelectable(item)).ToArray();
        if (rejected.Length == 0) return;
        Change(reason: null, () =>
        {
            foreach (var item in rejected) RemoveItem(item);
        });
    }

    /// <summary>Goes up when <see cref="CanSelectItem"/> is set or <see cref="RefreshSelectability"/> is called.</summary>
    internal int SelectabilityVersion { get; private set; }

    /// <summary>Whether <see cref="CanSelectItem"/> lets <paramref name="item"/> join the selection.</summary>
    internal bool IsSelectable(object item) => _canSelectItem == null || _canSelectItem(item);

    /// <summary>Whether <paramref name="row"/> is a data row whose item can be selected.</summary>
    internal bool IsSelectableRow(int row) =>
        IsDataRow(row) && (_canSelectItem == null || _canSelectItem(Source.GetItem(row)));

    /// <summary>The number of data rows of the view that can be selected. Cheap unless the view or the rule changed.</summary>
    private int SelectableRowCount
    {
        get
        {
            if (_canSelectItem == null) return Source.DataRowCount;
            if (_selectableCount < 0)
            {
                int count = 0;
                int rows = Source.RowCount;
                for (int row = 0; row < rows; row++)
                {
                    if (IsSelectableRow(row)) count++;
                }
                _selectableCount = count;
            }
            return _selectableCount;
        }
    }

    /// <summary>
    /// What a context menu does to the selection on a data row that is not selected: the row becomes the selection, or,
    /// when it cannot be selected, nothing stays selected, so the menu's commands never act on rows elsewhere.
    /// </summary>
    internal void SelectForContextMenu(int row, int column, KumikoSelectionChangeReason reason)
    {
        if (SelectsCells)
        {
            if (column < 0 ? IsRowSelected(row) : IsCellSelected(row, column)) return;
            if (!IsSelectableRow(row)) ChangeRanges(reason, Array.Empty<KumikoCellRange>(), ExtendTarget.ActiveRange);
            else if (column < 0) ApplyWholeRowSelection(row, false, false, reason); // the row's drag handle
            else if (IsVisibleCell(new CellPosition(row, column))) ApplyCellSelection(row, column, false, false, reason);
            return;
        }
        if (IsRowSelected(row)) return;
        if (_canSelectItem != null && !IsSelectableRow(row))
            SetSelectedItems(Array.Empty<object>(), reason);
        else
            ApplyRowSelection(row, shift: false, control: false, tap: true, reason);
    }

    /// <summary>
    /// Asks the <see cref="SelectionChanging"/> handlers about a change. The selection must have its old content.
    /// </summary>
    /// <returns>Whether the change may go on.</returns>
    private bool AllowChange(object[] added, object[] removed, KumikoSelectionChangeReason reason)
    {
        if (SelectionChanging is not { } handler) return true;
        var args = new KumikoSelectionChangingEventArgs(added, removed, reason);
        _raisingChanging = true;
        try { handler(this, args); }
        finally { _raisingChanging = false; }
        return !args.Cancel;
    }

    /// <summary>Puts back the selection <paramref name="items"/> with their rows.</summary>
    private void RestoreItems(object[] items, int[] rows)
    {
        ClearItems();
        for (int i = 0; i < items.Length; i++)
        {
            _items.Add(items[i]);
            _rowOfItem[items[i]] = rows[i];
            _rows.Add(rows[i]);
        }
    }
}
