using KumikoUI.Core.Editing;

namespace KumikoUI.Core.Input;

/// <summary>Reports a paste after the values were written (<see cref="KumikoInputController.CellsPasted"/>).</summary>
public sealed class KumikoCellsPastedEventArgs : EventArgs
{
    internal KumikoCellsPastedEventArgs(IReadOnlyList<KumikoCellChange> changes, IReadOnlyList<KumikoPendingCell> invalidCells)
    {
        Changes = changes;
        InvalidCells = invalidCells;
    }

    /// <summary>The cells whose value changed, in the order they were written.</summary>
    public IReadOnlyList<KumikoCellChange> Changes { get; }

    /// <summary>The cells that kept their value because the new one was refused (<see cref="KumikoPasteErrorBehavior.SkipInvalid"/>).</summary>
    public IReadOnlyList<KumikoPendingCell> InvalidCells { get; }
}
