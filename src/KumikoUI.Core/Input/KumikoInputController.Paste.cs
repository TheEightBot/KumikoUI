using KumikoUI.Core.Editing;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Input;

// Pasting tab-separated text into cells (#350): Ctrl/Cmd+V outside an editor, and PasteAsync.
public sealed partial class KumikoInputController
{
    private int _pasteRequest; // the latest paste; an earlier one still waiting for the clipboard gives up

    /// <summary>
    /// Whether Ctrl/Cmd+V writes the clipboard's text into cells while no cell editor is open. It does nothing in a
    /// read-only grid or without a current cell. Default <c>false</c>. <see cref="PasteAsync"/> does not depend on it.
    /// </summary>
    public bool AllowPasting { get; set; }

    /// <summary>What a paste does when some values are refused. Default <see cref="KumikoPasteErrorBehavior.AbortAll"/>.</summary>
    public KumikoPasteErrorBehavior PasteErrorBehavior { get; set; } = KumikoPasteErrorBehavior.AbortAll;

    /// <summary>
    /// Raised before a paste writes anything, with every target cell and its converted value or error. A handler can
    /// change values, leave cells out or cancel. It is also raised when the grid itself refuses the paste
    /// (<see cref="KumikoCellsPastingEventArgs.CancelReason"/>).
    /// </summary>
    public event EventHandler<KumikoCellsPastingEventArgs>? CellsPasting;

    /// <summary>
    /// Raised once after a paste, after <see cref="EditSession.CellValueChanged"/> for each changed cell, with all changes:
    /// what an app needs to undo the paste.
    /// </summary>
    public event EventHandler<KumikoCellsPastedEventArgs>? CellsPasted;

    /// <summary>
    /// Pastes the clipboard's tab-separated text, as Ctrl/Cmd+V does but whatever <see cref="AllowPasting"/> says.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A single value fills every selected cell, or with <see cref="KumikoSelectionUnit.Row"/> the current column of the
    /// selected rows. A block is repeated over a selected range whose size is a multiple of the block's; otherwise it is
    /// written from the top left of the range, or from the current cell, down the data rows and right along the columns as
    /// displayed, and cut off at the last row and column. A block is refused when several ranges are selected. Group rows
    /// and rows that cannot be selected are passed over, and cells that cannot be edited (read-only, or refused by a
    /// <see cref="EditSession.CellBeginEdit"/> handler) keep their values.
    /// </para>
    /// <para>
    /// Text this grid copied itself stands for the values it was copied from: they are written without loss to the same
    /// column and to columns of a similar type, text columns get the text that was shown, and a line of headers
    /// (<see cref="CopyIncludesHeaders"/>) is left out. In other text the first line is always data; a number can have the
    /// currency or percent sign, or the unit, that the column's <see cref="KumikoColumn.Format"/> writes.
    /// </para>
    /// <para>
    /// Every value is converted and validated like an edit, in the source's culture, before any is written; then
    /// <see cref="CellsPasting"/> is raised and all values are written in one update of the source. A refused value stops
    /// the paste, or only its cell, as <see cref="PasteErrorBehavior"/> says. <see cref="EditSession.CellEndEdit"/> is not
    /// raised. A clipboard that answers later is ignored when the selection, the view or an edit changed in the meantime.
    /// </para>
    /// </remarks>
    /// <param name="scroll">The grid's scroll state.</param>
    /// <param name="selection">The grid's selection: the target, and afterwards the pasted range when cells are selected.</param>
    /// <param name="style">The grid's style.</param>
    /// <param name="dataSource">The data source to write to.</param>
    /// <param name="cancellationToken">Ends the wait for the clipboard: nothing is pasted, whatever it answers.</param>
    /// <returns>Whether the text was pasted: <c>false</c> in a read-only grid, without text or a target, or when the paste
    /// was canceled or refused.</returns>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was canceled.</exception>
    public Task<bool> PasteAsync(ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scroll);
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(dataSource);
        if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<bool>(cancellationToken);
        if (!CanPaste(selection, dataSource) || !CommitEditBeforeViewChange(dataSource, selection) || !CanPaste(selection, dataSource))
            return Task.FromResult(false);

        int request = ++_pasteRequest;
        if (StartClipboardRead(Clipboard!) is not { } read) return Task.FromResult(false);
        return read.IsCompletedSuccessfully
            ? Task.FromResult(Paste(read.Result, scroll, selection, style, dataSource))
            : PasteWhenReadAsync(read, request, scroll, selection, style, dataSource, cancellationToken);
    }

    private async Task<bool> PasteWhenReadAsync(
        Task<string?> read, int request, ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource,
        CancellationToken cancellationToken)
    {
        bool stays = await StaysAsync(read, selection, dataSource, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return stays && request == _pasteRequest && CanPaste(selection, dataSource) &&
            Paste(await read, scroll, selection, style, dataSource);
    }

    /// <summary>
    /// Waits for the clipboard. False when it failed, or when the selection, the view or an edit changed in the meantime, so
    /// the answer no longer belongs to what the user sees.
    /// </summary>
    private async Task<bool> StaysAsync(Task clipboard, KumikoSelectionModel selection, KumikoSource dataSource,
        CancellationToken cancellationToken = default)
    {
        bool stale = false;
        void OnSelectionChanged(object? sender, EventArgs e) => stale = true;
        void OnViewChanged(object? sender, KumikoViewChangedEventArgs e) => stale |= e.IsStructural;

        selection.SelectionChanged += OnSelectionChanged;
        selection.CurrentCellChanged += OnSelectionChanged;
        dataSource.ViewChanged += OnViewChanged;
        try { await clipboard.WaitAsync(cancellationToken); }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested && IsClipboardFailure(ex)) { return false; }
        finally
        {
            selection.SelectionChanged -= OnSelectionChanged;
            selection.CurrentCellChanged -= OnSelectionChanged;
            dataSource.ViewChanged -= OnViewChanged;
        }
        return !stale && _editSession is { IsEditing: false, IsRowEditing: false };
    }

    // Nobody awaits what a key or a menu started: what a handler throws goes to the UI thread, as from any other event
    private static async void ReportFailure(Task started) => await started;

    private bool TryHandlePasteKey(
        ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        if (!AllowPasting || !CanPaste(selection, dataSource)) return false;
        var paste = PasteAsync(scroll, selection, style, dataSource);
        if (paste.IsFaulted) paste.GetAwaiter().GetResult();
        else if (!paste.IsCompleted) ReportFailure(paste);
        return true;
    }

    private bool CanPaste(KumikoSelectionModel selection, KumikoSource dataSource) =>
        Clipboard != null && _editSession != null && !GridReadOnly && !selection.IsNewRowCurrent &&
        ((selection.SelectsCells && !selection.CellSelection.IsEmpty) || IsDataCell(selection.CurrentCell, dataSource));

    private static bool IsDataCell(CellPosition cell, KumikoSource dataSource) =>
        cell.IsValid && cell.Row < dataSource.RowCount && !dataSource.IsNonDataRow(cell.Row);

    private bool Paste(string? text, ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        var block = PasteBlock.Create(text, _ownCopy, dataSource);
        if (block.Height == 0) return false;

        var batch = new CellChangeBatch(_editSession!, dataSource);
        var plan = PastePlan.Create(block, selection, dataSource);
        if (plan.RefusedBecause == null) plan.Fill(batch, block, dataSource);

        var pasting = new KumikoCellsPastingEventArgs(batch.Cells, batch.SkippedCells, plan.ClippedRows, plan.ClippedColumns, plan.RefusedBecause);
        CellsPasting?.Invoke(this, pasting);
        if (plan.RefusedBecause != null)
        {
            Announce(plan.RefusedBecause);
            return false;
        }
        if (pasting.Cancel) return false;

        var keys = plan.SelectsResult ? plan.Rows.ConvertAll(dataSource.GetRowKey) : null;
        int viewVersion = dataSource.ViewVersion;
        if (batch.Write(PasteErrorBehavior) is { } refused)
        {
            ShowRefusal(refused, scroll, selection, style, dataSource);
            return false;
        }

        if (keys != null)
            selection.SetSelectedRanges(plan.ResultRanges(viewVersion == dataSource.ViewVersion ? plan.Rows : keys.ConvertAll(RowOf)));
        int pasted = batch.Cells.Count(cell => cell is { Skip: false, Error: null });
        Announce(KumikoAnnouncements.CellsPasted(dataSource.Strings, pasted, dataSource.Culture));
        CellsPasted?.Invoke(this, new KumikoCellsPastedEventArgs(batch.Changes, batch.InvalidCells));
        Redraw();
        return pasted > 0;

        int RowOf(object? key) => key == null ? -1 : dataSource.IndexOfRowKey(key);
    }

    /// <summary>Moves to the cell whose value was refused and opens its editor with the message, so the user sees which and why.</summary>
    private void ShowRefusal(
        KumikoPendingCell refused, ScrollState scroll, KumikoSelectionModel selection, KumikoStyle style, KumikoSource dataSource)
    {
        if (dataSource.IndexOfRowKey(refused.DataItem) == refused.RowIndex)
        {
            selection.CurrentCell = new CellPosition(refused.RowIndex, refused.ColumnIndex);
            if (_editSession!.EditMode == KumikoEditMode.InCell) TryBeginEdit(selection, dataSource, scroll, style, null);
            else EnsureCurrentCellVisible(scroll, selection, style, dataSource.Columns, dataSource);
        }
        _editSession!.ReportRefusal(refused);
        Redraw();
    }

    /// <summary>Starts reading the clipboard; null when it refuses at once.</summary>
    private static Task<string?>? StartClipboardRead(IKumikoClipboard clipboard)
    {
        try
        {
            var read = clipboard.GetTextAsync();
            return read.IsFaulted || read.IsCanceled ? null : read;
        }
        catch (Exception ex) when (IsClipboardFailure(ex)) { return null; }
    }

    private static bool IsClipboardFailure(Exception ex) =>
        ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException or InvalidOperationException or
            NotSupportedException or OperationCanceledException;
}
