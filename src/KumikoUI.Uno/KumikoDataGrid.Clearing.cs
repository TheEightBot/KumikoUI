using KumikoUI.Core.Input;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

/// <summary>
/// Cutting and clearing the selected cells (#387): the Delete key and Ctrl/Cmd+X while cells are selected, and
/// <see cref="ClearSelectedCells"/> and <see cref="CutSelection"/> from code. The flow lives in Core
/// (<see cref="KumikoInputController.ClearSelectedCells"/>); this file is the dependency-property surface.
/// </summary>
public partial class KumikoDataGrid
{
    /// <summary>Identifies the <see cref="AllowCellClearing"/> dependency property.</summary>
    public static readonly DependencyProperty AllowCellClearingProperty =
        DependencyProperty.Register(
            nameof(AllowCellClearing), typeof(bool), typeof(KumikoDataGrid),
            new PropertyMetadata(true, (d, e) => ((KumikoDataGrid)d)._inputController.AllowCellClearing = (bool)e.NewValue));

    /// <summary>
    /// Whether, while cells are selected (<see cref="GridSelectionUnit"/>) and no cell editor is open, the Delete key
    /// (Command+Backspace on Apple keyboards) empties them and Ctrl/Cmd+X cuts them. Default: true; it has no effect in a
    /// read-only grid or while rows are selected. With <see cref="AllowDeleting"/> on and only whole rows selected in the
    /// <see cref="KumikoUI.Core.Models.KumikoSelectionUnit.RowOrCell"/> unit, the Delete key deletes the rows instead.
    /// </summary>
    public bool AllowCellClearing
    {
        get => (bool)GetValue(AllowCellClearingProperty);
        set => SetValue(AllowCellClearingProperty, value);
    }

    /// <summary>
    /// Raised before cells are cleared or cut, with the value each one gets. Change the values, leave cells out or set
    /// <see cref="KumikoCellsClearingEventArgs.Cancel"/>. It re-surfaces <see cref="KumikoInputController.CellsClearing"/>.
    /// </summary>
    public event EventHandler<KumikoCellsClearingEventArgs>? CellsClearing
    {
        add => _inputController.CellsClearing += value;
        remove => _inputController.CellsClearing -= value;
    }

    /// <summary>
    /// Raised once after cells were cleared or cut with every changed cell, its old and its new value: what an app needs
    /// to undo it. It re-surfaces <see cref="KumikoInputController.CellsCleared"/>.
    /// </summary>
    public event EventHandler<KumikoCellsClearedEventArgs>? CellsCleared
    {
        add => _inputController.CellsCleared += value;
        remove => _inputController.CellsCleared -= value;
    }

    /// <summary>
    /// Empties the selected cells as the Delete key does, whatever <see cref="AllowCellClearing"/> says: each gets its
    /// column's <see cref="KumikoUI.Core.Models.KumikoColumn.ClearValue"/>. An open edit is committed first.
    /// </summary>
    /// <returns>Whether cells were cleared: false while rows are selected, in a read-only grid, or when it was canceled or
    /// refused.</returns>
    public bool ClearSelectedCells()
    {
        bool cleared = _inputController.ClearSelectedCells(_scroll, _selection, _style, _dataSource);
        Invalidate();
        return cleared;
    }

    /// <summary>
    /// Copies the selected cells and then empties the ones that were copied, as Ctrl/Cmd+X does, whatever
    /// <see cref="AllowCellClearing"/> says. Nothing is emptied when the clipboard did not take the text.
    /// </summary>
    /// <returns>Whether cells were cut: false while rows are selected, in a read-only grid, without a clipboard, or when the
    /// clearing was canceled or refused.</returns>
    public bool CutSelection()
    {
        bool cut = _inputController.CutSelection(_scroll, _selection, _style, _dataSource);
        Invalidate();
        return cut;
    }
}
