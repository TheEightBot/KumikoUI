using KumikoUI.Core.Input;

namespace KumikoUI.Maui;

/// <summary>
/// Cell pointer events (#397): <see cref="CellPointerEntered"/> and <see cref="CellPointerExited"/> report what a mouse
/// or pen pointer hovers. Core tracks the target (see <see cref="KumikoInputController.CellPointerEntered"/>); this
/// host re-surfaces the events.
/// </summary>
public partial class KumikoDataGrid
{
    /// <summary>
    /// Raised when a mouse or pen pointer moves onto a cell, a header, a group row or a summary row, after
    /// <see cref="CellPointerExited"/> for the one it left. A finger never hovers, so touch raises nothing, and a
    /// move inside one cell raises nothing. Hover must never be the only way to reach an action: keyboards and
    /// screen readers do not hover.
    /// </summary>
    public event EventHandler<KumikoCellPointerEventArgs>? CellPointerEntered
    {
        add => _inputController.CellPointerEntered += value;
        remove => _inputController.CellPointerEntered -= value;
    }

    /// <summary>
    /// Raised when the pointer leaves what <see cref="CellPointerEntered"/> reported: onto another target, out of the
    /// grid, onto a popup, or when the grid is disabled.
    /// </summary>
    public event EventHandler<KumikoCellPointerEventArgs>? CellPointerExited
    {
        add => _inputController.CellPointerExited += value;
        remove => _inputController.CellPointerExited -= value;
    }

    /// <summary>
    /// What the pointer is over: its region, row and column, or <see cref="KumikoHitTestResult.Empty"/> when it is
    /// over nothing or outside the grid.
    /// </summary>
    public KumikoHitTestResult HoveredHit => _inputController.HoveredHit;
}
