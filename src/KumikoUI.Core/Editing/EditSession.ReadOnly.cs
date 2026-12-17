using KumikoUI.Core.Models;

namespace KumikoUI.Core.Editing;

// Per-cell read-only rules (#358): one check for every path that edits a cell.
public sealed partial class EditSession
{
    /// <summary>
    /// Decides per cell whether it is read-only: called with the row's item and the column, it returns true when that
    /// cell must not be edited (an approved invoice, a system row). <c>null</c> (the default) leaves only
    /// <see cref="IsReadOnly"/> and the column's <see cref="KumikoColumn.IsReadOnly"/>, which it adds to and cannot lift.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every path that edits honors it: the edit triggers (taps, F2, Enter, typing, Tab), <see cref="BeginEdit"/>,
    /// Boolean toggles and the fields of an edit form. Tab skips the cells it marks. It does not
    /// disable action buttons (<see cref="Rendering.IInteractiveCellRenderer"/>), which are commands, not edits, and it
    /// does not protect a row from being deleted (<see cref="Input.KumikoInputController.RowsDeleting"/> can).
    /// </para>
    /// <para>
    /// It is called at each edit attempt, so it follows changes of the item by itself. An editor that is already open is
    /// not closed when its cell becomes read-only, and its commit still goes through. With
    /// <see cref="KumikoStyle.ReadOnlyCellStyle"/> set it is also called for every visible cell of every frame: it must be
    /// cheap and allocate nothing, as <see cref="KumikoStyle.CellStyleResolver"/>. Exceptions it throws propagate.
    /// </para>
    /// </remarks>
    public Func<object, KumikoColumn, bool>? CellReadOnlyResolver
    {
        get => _cellReadOnlyResolver;
        set
        {
            if (ReferenceEquals(_cellReadOnlyResolver, value)) return;
            _cellReadOnlyResolver = value;
            NeedsRedraw?.Invoke(this, EventArgs.Empty);
        }
    }
    private Func<object, KumikoColumn, bool>? _cellReadOnlyResolver;

    /// <summary>
    /// Whether a cell cannot be edited now: the grid is read-only (<see cref="IsReadOnly"/>), the column is
    /// (<see cref="KumikoColumn.IsReadOnly"/>, or a computed column with no write-back), or
    /// <see cref="CellReadOnlyResolver"/> says so.
    /// </summary>
    /// <param name="item">The row's item.</param>
    /// <param name="column">The cell's column.</param>
    /// <returns>True when the cell is read-only.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="item"/> or <paramref name="column"/> is null.</exception>
    public bool IsCellReadOnly(object item, KumikoColumn column)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(column);
        return _isReadOnly || column.IsReadOnly || column.IsComputedReadOnly(item) || IsLockedByResolver(item, column);
    }

    /// <summary>Whether <see cref="CellReadOnlyResolver"/> marks the cell read-only; false without one.</summary>
    internal bool IsLockedByResolver(object item, KumikoColumn column) =>
        _cellReadOnlyResolver is { } resolver && resolver(item, column);

    /// <summary>Whether <see cref="CellReadOnlyResolver"/> marks the cell of a view row read-only; false without one or for a row with no item.</summary>
    internal bool IsLockedByResolver(KumikoSource dataSource, int row, KumikoColumn column) =>
        _cellReadOnlyResolver is { } resolver && !dataSource.IsNonDataRow(row) && resolver(dataSource.GetItem(row), column);
}
