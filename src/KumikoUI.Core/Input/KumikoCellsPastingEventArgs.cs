using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

/// <summary>Reports a paste before anything is written (<see cref="KumikoInputController.CellsPasting"/>).</summary>
public sealed class KumikoCellsPastingEventArgs : EventArgs
{
    internal KumikoCellsPastingEventArgs(IReadOnlyList<KumikoPendingCell> cells, IReadOnlyList<KumikoCellInfo> skippedCells,
        int clippedRows, int clippedColumns, string? cancelReason)
    {
        Cells = cells;
        SkippedCells = skippedCells;
        ClippedRows = clippedRows;
        ClippedColumns = clippedColumns;
        CancelReason = cancelReason;
        Cancel = cancelReason != null;
    }

    /// <summary>The cells to write, row by row, each with its value or error. Their values can be changed.</summary>
    public IReadOnlyList<KumikoPendingCell> Cells { get; }

    /// <summary>The cells in the target that are not written because they cannot be edited.</summary>
    public IReadOnlyList<KumikoCellInfo> SkippedCells { get; }

    /// <summary>The rows of the clipboard that do not fit below the target.</summary>
    public int ClippedRows { get; }

    /// <summary>The columns of the clipboard that do not fit to the right of the target.</summary>
    public int ClippedColumns { get; }

    /// <summary>Set to <c>true</c> to write nothing. It is already set when <see cref="CancelReason"/> is.</summary>
    public bool Cancel { get; set; }

    /// <summary>
    /// Why the grid refused the paste as a whole, for example a block of cells pasted into several ranges; <c>null</c>
    /// otherwise. A refused paste has no <see cref="Cells"/>, so clearing <see cref="Cancel"/> does not bring it back.
    /// </summary>
    public string? CancelReason { get; }
}
