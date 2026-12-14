using KumikoUI.Core.Input;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno;

/// <summary>
/// Pasting into cells (#350): <see cref="AllowPasting"/> lets Ctrl/Cmd+V write the clipboard's tab-separated text into
/// cells, and <see cref="PasteAsync"/> does the same from code. The rules live in Core
/// (<see cref="KumikoInputController.PasteAsync"/>); this file is the dependency-property surface.
/// </summary>
public partial class KumikoDataGrid
{
    /// <summary>Identifies the <see cref="AllowPasting"/> dependency property.</summary>
    public static readonly DependencyProperty AllowPastingProperty =
        DependencyProperty.Register(
            nameof(AllowPasting), typeof(bool), typeof(KumikoDataGrid),
            new PropertyMetadata(false, (d, e) => ((KumikoDataGrid)d)._inputController.AllowPasting = (bool)e.NewValue));

    /// <summary>
    /// Whether Ctrl/Cmd+V pastes tab-separated text, as spreadsheets and the grid itself copy it, into the cells while no
    /// cell editor is open: from the current cell on, or into the selected cells. It does nothing in a read-only grid.
    /// <see cref="PasteAsync"/> works whatever this is. Default: false.
    /// </summary>
    public bool AllowPasting
    {
        get => (bool)GetValue(AllowPastingProperty);
        set => SetValue(AllowPastingProperty, value);
    }

    /// <summary>Identifies the <see cref="PasteErrorBehavior"/> dependency property.</summary>
    public static readonly DependencyProperty PasteErrorBehaviorProperty =
        DependencyProperty.Register(
            nameof(PasteErrorBehavior), typeof(KumikoPasteErrorBehavior), typeof(KumikoDataGrid),
            new PropertyMetadata(KumikoPasteErrorBehavior.AbortAll, (d, e) =>
                ((KumikoDataGrid)d)._inputController.PasteErrorBehavior = (KumikoPasteErrorBehavior)e.NewValue));

    /// <summary>
    /// What a change of many cells does when some of the new values are refused: write nothing and show the first one in
    /// its editor (<see cref="KumikoUI.Core.Input.KumikoPasteErrorBehavior.AbortAll"/>, the default), or write the others.
    /// </summary>
    public KumikoPasteErrorBehavior PasteErrorBehavior
    {
        get => (KumikoPasteErrorBehavior)GetValue(PasteErrorBehaviorProperty);
        set => SetValue(PasteErrorBehaviorProperty, value);
    }

    /// <summary>
    /// Raised before a paste writes anything, with every target cell and its converted value or error. Change the values,
    /// leave cells out or set <see cref="KumikoCellsPastingEventArgs.Cancel"/>. It re-surfaces
    /// <see cref="KumikoInputController.CellsPasting"/>.
    /// </summary>
    public event EventHandler<KumikoCellsPastingEventArgs>? CellsPasting
    {
        add => _inputController.CellsPasting += value;
        remove => _inputController.CellsPasting -= value;
    }

    /// <summary>
    /// Raised once after a paste with every changed cell, its old and its new value: what an app needs to undo it. It
    /// re-surfaces <see cref="KumikoInputController.CellsPasted"/>.
    /// </summary>
    public event EventHandler<KumikoCellsPastedEventArgs>? CellsPasted
    {
        add => _inputController.CellsPasted += value;
        remove => _inputController.CellsPasted -= value;
    }

    /// <summary>
    /// Pastes the clipboard's text into the cells as Ctrl/Cmd+V does, whatever <see cref="AllowPasting"/> says, for a
    /// button or a menu. An open edit is committed first. See <see cref="KumikoInputController.PasteAsync"/> for the
    /// rules.
    /// </summary>
    /// <param name="cancellationToken">Ends the wait for the clipboard: nothing is pasted, whatever it answers.</param>
    /// <returns>Whether cells were pasted: false without text or a target, in a read-only grid, or when the paste was
    /// canceled or refused.</returns>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public async Task<bool> PasteAsync(CancellationToken cancellationToken = default)
    {
        bool pasted = await _inputController.PasteAsync(_scroll, _selection, _style, _dataSource, cancellationToken);
        Invalidate();
        return pasted;
    }
}
