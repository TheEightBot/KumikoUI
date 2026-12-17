using KumikoUI.Core.Editing;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Input;

// Cutting and clearing the selected cells (#387): Ctrl/Cmd+X, the Delete key, and the methods and menu items for them.
public sealed partial class KumikoInputController
{
    /// <summary>
    /// Whether, while cells are selected (<see cref="KumikoSelectionModel.Unit"/>) and no cell editor is open, the Delete
    /// key empties them and Ctrl/Cmd+X cuts them. On Apple keyboards Command+Backspace is Delete. Default <c>true</c>; it
    /// has no effect in a read-only grid or while rows are selected. Where <see cref="AllowDeleting"/> is on and only whole
    /// rows are selected in the <see cref="KumikoSelectionUnit.RowOrCell"/> unit, the Delete key deletes the rows instead.
    /// </summary>
    public bool AllowCellClearing { get; set; } = true;

    /// <summary>
    /// Raised before cells are cleared or cut, with the value each one gets. A handler can change values, leave cells out
    /// or cancel.
    /// </summary>
    public event EventHandler<KumikoCellsClearingEventArgs>? CellsClearing;

    /// <summary>
    /// Raised once after cells were cleared or cut, after <see cref="EditSession.CellValueChanged"/> for each changed cell,
    /// with all changes: what an app needs to undo it.
    /// </summary>
    public event EventHandler<KumikoCellsClearedEventArgs>? CellsCleared;

    /// <summary>
    /// Empties the selected cells, as the Delete key does but whatever <see cref="AllowCellClearing"/> says: each cell gets
    /// its column's <see cref="KumikoColumn.ClearValue"/>.
    /// </summary>
    /// <remarks>
    /// The values are validated like edits, <see cref="CellsClearing"/> is raised, and all are written in one update of the
    /// source. A refused value stops everything, or only its cell, as <see cref="PasteErrorBehavior"/> says. Cells that
    /// cannot be edited keep their value.
    /// </remarks>
    /// <param name="scroll">The grid's scroll state.</param>
    /// <param name="selection">The selection whose cells are cleared.</param>
    /// <param name="style">The grid's style.</param>
    /// <param name="dataSource">The data source to write to.</param>
    /// <returns>Whether cells were cleared: <c>false</c> while rows are selected, in a read-only grid, or when it was
    /// canceled or refused.</returns>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    public bool ClearSelectedCells(ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        ArgumentNullException.ThrowIfNull(scroll);
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(dataSource);
        return CanClearCells(selection) && CommitEditBeforeViewChange(dataSource, selection) && CanClearCells(selection) &&
            ClearCells(null, scroll, selection, style, dataSource);
    }

    /// <summary>
    /// Copies the selected cells as <see cref="CopySelection"/> does and then empties the cells that were copied, as
    /// Ctrl/Cmd+X does but whatever <see cref="AllowCellClearing"/> says. Nothing is emptied when neither a
    /// <see cref="ClipboardCopyRequested"/> handler nor the <see cref="Clipboard"/> took the text.
    /// </summary>
    /// <remarks>
    /// Pasting in this grid brings the exact values back, whatever their text shows (see <see cref="PasteAsync"/>). A cell
    /// that a paste could not restore keeps its value and is in <see cref="KumikoCellsClearingEventArgs.SkippedCells"/>:
    /// its present value is one that the validation refuses, or it changed after it was copied. Another app gets the text only, and so does this grid when a
    /// <see cref="ClipboardCopyRequested"/> handler puts something else on the clipboard.
    /// </remarks>
    /// <param name="scroll">The grid's scroll state.</param>
    /// <param name="selection">The selection to cut.</param>
    /// <param name="style">The grid's style.</param>
    /// <param name="dataSource">The data source to write to.</param>
    /// <returns>Whether cells were cut, or will be as soon as a clipboard that answers later
    /// (<see cref="IKumikoClipboard.SetTextAsync"/>) has the text, unless the selection, the view or an edit changes first.
    /// After <c>false</c> the text can be on the clipboard all the same, when the clearing was canceled or refused.</returns>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    public bool CutSelection(ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        ArgumentNullException.ThrowIfNull(scroll);
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(dataSource);
        if (!CanClearCells(selection) || !CommitEditBeforeViewChange(dataSource, selection) || !CanClearCells(selection)) return false;
        var selected = selection.CellSelection.State;
        if (CellBlock.ToCopy(selection) is not { } block || FormatSelection(selection, dataSource, CopyIncludesHeaders) is not { } copy) return false;

        if (!OfferCopy(copy))
        {
            if (Clipboard is not { } clipboard) return false;
            var taken = clipboard.SetTextAsync(copy.Text);
            if (!taken.IsCompleted)
            {
                ReportFailure(CutWhenTakenAsync(taken, new CutCells(block, copy), scroll, selection, style, dataSource));
                return true;
            }
            if (!taken.IsCompletedSuccessfully || !taken.Result) return false;
        }
        _ownCopy = copy;

        // A copy handler may have changed the view or the selection: the block's rows would be other items now
        return ReferenceEquals(selected, selection.CellSelection.State) &&
            ClearCells(new CutCells(block, copy), scroll, selection, style, dataSource);
    }

    private async Task CutWhenTakenAsync(
        Task<bool> taken, CutCells cut, ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        bool stays = await StaysAsync(taken, selection, dataSource);
        if (!taken.IsCompletedSuccessfully || !taken.Result) return;
        _ownCopy = cut.Copy;
        if (stays && CanClearCells(selection)) ClearCells(cut, scroll, selection, style, dataSource);
    }

    /// <summary>The cells of a cut and what was copied of them.</summary>
    private sealed record CutCells(CellBlock Block, OwnCopy Copy);

    /// <summary>Whether there are selected cells that could be cleared. The new-item row (#348) is not among them: while it is
    /// current, the cells that are still selected are not what the user looks at.</summary>
    private bool CanClearCells(KumikoSelectionModel selection) =>
        _editSession != null && !GridReadOnly && !selection.IsNewRowCurrent && selection.SelectsCells && !selection.CellSelection.IsEmpty;

    /// <summary>Whether the Delete key clears cells.</summary>
    private bool CanClearByKey(KumikoSelectionModel selection) => AllowCellClearing && CanClearCells(selection);

    private bool TryHandleCutKey(
        ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        if (!CanClearByKey(selection) || (Clipboard == null && ClipboardCopyRequested == null)) return false;
        CutSelection(scroll, selection, style, dataSource);
        return true;
    }

    /// <summary>Clears the cells of <paramref name="cut"/>, or every selected cell when it is null.</summary>
    private bool ClearCells(CutCells? cut, ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        long count = cut?.Block.CellCount ?? selection.CellSelection.CellCount;
        string? refusal = count > CellChangeBatch.MaxCells ? dataSource.Strings.TooManyCells : null;
        var batch = new CellChangeBatch(_editSession!, dataSource);
        if (refusal == null) CollectCells(batch, cut, selection, dataSource);

        var clearing = new KumikoCellsClearingEventArgs(batch.Cells, batch.SkippedCells, cut != null, refusal);
        CellsClearing?.Invoke(this, clearing);
        if (refusal != null) Announce(refusal);
        if (refusal != null || clearing.Cancel) return false;

        if (batch.Write(PasteErrorBehavior) is { } refused)
        {
            ShowRefusal(refused, scroll, selection, style, dataSource);
            return false;
        }

        int cleared = batch.Cells.Count(cell => cell is { Skip: false, Error: null });
        Announce(KumikoAnnouncements.CellsCleared(dataSource.Strings, cleared, dataSource.Culture));
        CellsCleared?.Invoke(this, new KumikoCellsClearedEventArgs(batch.Changes, batch.InvalidCells, cut != null));
        Redraw();
        return cleared > 0;
    }

    private static void CollectCells(CellChangeBatch batch, CutCells? cut, KumikoSelectionModel selection, KumikoSource dataSource)
    {
        var indexes = new Dictionary<KumikoColumn, int>();
        for (int i = 0; i < dataSource.Columns.Count; i++) indexes[dataSource.Columns[i]] = i;

        if (cut != null)
        {
            foreach (int row in cut.Block.Rows)
            {
                if (cut.Copy.ValuesOf(row) is not { } copied) continue;
                for (int c = 0; c < copied.Length; c++)
                    batch.AddCleared(row, indexes[cut.Block.Columns[c]], cut.Block.Columns[c], new PasteField(string.Empty, cut.Block.Columns[c], copied[c]));
            }
            return;
        }

        var state = selection.CellSelection.State!;
        foreach (var (row, columns) in state.Rows())
        {
            foreach (int display in columns.ToArray())
                batch.AddCleared(row, indexes[state.View.Columns[display]], state.View.Columns[display]);
        }
    }
}
