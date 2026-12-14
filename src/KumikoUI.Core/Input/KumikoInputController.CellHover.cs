using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

// Cell pointer events (#397): CellPointerEntered and CellPointerExited as the hovered target changes.
public partial class KumikoInputController
{
    private bool _hasCellHover;
    private HitRegion _hoverRegion;
    private int _hoverRow = -1;
    private int _hoverColumnIndex = -1;
    private KumikoColumn? _hoverColumn;
    private object? _hoverItem;
    private float _hoverPointerX, _hoverPointerY; // where the pointer last was, for an exit with no event of its own

    /// <summary>
    /// Raised when a mouse or pen pointer moves onto a cell, a header, a group row or a summary row, after
    /// <see cref="CellPointerExited"/> for the one it left. Not raised for touch, which never hovers, nor while a
    /// button is held (a drag, a resize or a pan pauses the tracking; the release resumes it). A move inside one cell
    /// raises nothing. The target is re-checked when the pointer moves and after a wheel scroll; a rebuild of the rows,
    /// or scrolling that is not the wheel (inertia, a scroll bar, code), takes effect at the pointer's next move.
    /// Hover must never be the only way to reach an action: keyboards and screen readers do not hover.
    /// </summary>
    public event EventHandler<KumikoCellPointerEventArgs>? CellPointerEntered;

    /// <summary>
    /// Raised when the pointer moves off what <see cref="CellPointerEntered"/> reported: onto another target, out of
    /// the grid, onto a popup, or when the grid is disabled. The arguments describe the target it left, with the
    /// pointer's position now.
    /// </summary>
    public event EventHandler<KumikoCellPointerEventArgs>? CellPointerExited;

    /// <summary>
    /// What the pointer is over, from the last hover: its <see cref="KumikoHitTestResult.Region"/>, row and column
    /// (<see cref="KumikoHitTestResult.Empty"/> when it is over nothing or outside the grid). It follows the target
    /// <see cref="CellPointerEntered"/> reported last.
    /// </summary>
    public KumikoHitTestResult HoveredHit => _hasCellHover
        ? new KumikoHitTestResult { Region = _hoverRegion, RowIndex = _hoverRow, ColumnIndex = _hoverColumnIndex, Column = _hoverColumn }
        : KumikoHitTestResult.Empty;

    /// <summary>
    /// The pointer rests at (<paramref name="x"/>, <paramref name="y"/>) over <paramref name="region"/>: raises
    /// exit and enter when the target changed. Compares the data item too, so a rebuild that puts another item under a
    /// still pointer counts as a change. Allocates only when the target changes and a handler is attached.
    /// </summary>
    private void UpdateCellHover(HitRegion region, int rowIndex, int columnIndex, KumikoColumn? column,
        float x, float y, KumikoPointerDeviceType deviceType, KumikoSource dataSource)
    {
        _hoverPointerX = x;
        _hoverPointerY = y;
        if (deviceType == KumikoPointerDeviceType.Touch || !_isEnabled || _isResizingColumn)
        {
            EndCellHover(x, y, deviceType);
            return;
        }

        HitRegion target;
        int row = rowIndex;
        object? item = null;
        switch (region)
        {
            case HitRegion.Cell or HitRegion.RowDragHandle or HitRegion.TreeExpander or HitRegion.RowDetailsToggle:
                target = HitRegion.Cell;
                if (rowIndex >= 0 && rowIndex < dataSource.RowCount && !dataSource.IsNonDataRow(rowIndex))
                    item = dataSource.GetItem(rowIndex);
                break;
            case HitRegion.HeaderCell or HitRegion.HeaderFilterIcon or HitRegion.HeaderMenuButton or HitRegion.HeaderResizeGrip:
                target = HitRegion.HeaderCell;
                row = -1;
                break;
            case HitRegion.GroupHeaderRow or HitRegion.GroupChevron:
                target = HitRegion.GroupHeaderRow;
                columnIndex = -1;
                column = null;
                break;
            case HitRegion.GroupSummaryRow or HitRegion.TableSummaryRow:
                target = region;
                break;
            default:
                EndCellHover(x, y, deviceType);
                return;
        }

        if (_hasCellHover && _hoverRegion == target && _hoverRow == row && _hoverColumnIndex == columnIndex &&
            ReferenceEquals(_hoverItem, item))
            return; // still resting on the same cell

        var left = _hasCellHover ? TakeCellHover(x, y, deviceType) : null;
        _hasCellHover = true;
        _hoverRegion = target;
        _hoverRow = row;
        _hoverColumnIndex = columnIndex;
        _hoverColumn = column;
        _hoverItem = item;
        if (left != null) CellPointerExited?.Invoke(this, left);
        CellPointerEntered?.Invoke(this, new KumikoCellPointerEventArgs(target, row, columnIndex, column, item, ToControl(x), ToControl(y), deviceType));
    }

    /// <summary>The pointer left the grid, a popup took it, the grid was disabled or a touch began: exit what was hovered.</summary>
    private void EndCellHover(float x, float y, KumikoPointerDeviceType deviceType)
    {
        if (!_hasCellHover) return;
        var left = TakeCellHover(x, y, deviceType);
        _hasCellHover = false;
        _hoverItem = null;
        _hoverColumn = null;
        if (left != null) CellPointerExited?.Invoke(this, left);
    }

    /// <summary>The arguments for the hovered target's exit, or null when nobody listens (nothing is allocated then).</summary>
    private KumikoCellPointerEventArgs? TakeCellHover(float x, float y, KumikoPointerDeviceType deviceType) =>
        CellPointerExited == null
            ? null
            : new KumikoCellPointerEventArgs(_hoverRegion, _hoverRow, _hoverColumnIndex, _hoverColumn, _hoverItem, ToControl(x), ToControl(y), deviceType);
}
