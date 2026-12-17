using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

/// <summary>Reports cells about to be cleared (<see cref="KumikoInputController.CellsClearing"/>).</summary>
public sealed class KumikoCellsClearingEventArgs : EventArgs
{
    internal KumikoCellsClearingEventArgs(
        IReadOnlyList<KumikoPendingCell> cells, IReadOnlyList<KumikoCellInfo> skippedCells, bool isCut, string? cancelReason)
    {
        Cells = cells;
        SkippedCells = skippedCells;
        IsCut = isCut;
        CancelReason = cancelReason;
        Cancel = cancelReason != null;
    }

    /// <summary>The cells to clear, row by row, each with the value it gets. The values can be changed.</summary>
    public IReadOnlyList<KumikoPendingCell> Cells { get; }

    /// <summary>The selected cells that keep their value because they cannot be edited.</summary>
    public IReadOnlyList<KumikoCellInfo> SkippedCells { get; }

    /// <summary>Whether the cells are cut: their text is on the clipboard already.</summary>
    public bool IsCut { get; }

    /// <summary>Set to <c>true</c> to clear nothing. It is already set when <see cref="CancelReason"/> is.</summary>
    public bool Cancel { get; set; }

    /// <summary>
    /// Why the grid itself refused (too many cells), or <c>null</c>. Then there are no <see cref="Cells"/>, and clearing
    /// <see cref="Cancel"/> changes nothing.
    /// </summary>
    public string? CancelReason { get; }
}
