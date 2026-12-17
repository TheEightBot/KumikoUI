using KumikoUI.Core.Editing;

namespace KumikoUI.Core.Input;

/// <summary>Reports cells that were cleared (<see cref="KumikoInputController.CellsCleared"/>).</summary>
public sealed class KumikoCellsClearedEventArgs : EventArgs
{
    internal KumikoCellsClearedEventArgs(
        IReadOnlyList<KumikoCellChange> changes, IReadOnlyList<KumikoPendingCell> invalidCells, bool isCut)
    {
        Changes = changes;
        InvalidCells = invalidCells;
        IsCut = isCut;
    }

    /// <summary>The cells whose value changed, in the order they were written.</summary>
    public IReadOnlyList<KumikoCellChange> Changes { get; }

    /// <summary>The cells that kept their value because an empty one was refused (<see cref="KumikoPasteErrorBehavior.SkipInvalid"/>).</summary>
    public IReadOnlyList<KumikoPendingCell> InvalidCells { get; }

    /// <summary>Whether the cells were cut rather than cleared.</summary>
    public bool IsCut { get; }
}
