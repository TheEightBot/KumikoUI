using KumikoUI.Core.Components;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Input;

public sealed partial class KumikoInputController
{
    private OwnCopy? _ownCopy; // what this grid last put on the clipboard

    /// <summary>
    /// The system clipboard, supplied by the host. Used by <see cref="CopySelection"/> (Ctrl/Cmd+C), by copy,
    /// cut and paste in the active cell editor and by the filter popup's search box. <c>null</c> (the default)
    /// turns all of them off.
    /// </summary>
    public IKumikoClipboard? Clipboard { get; set; }

    /// <summary>
    /// Whether Ctrl/Cmd+C writes a first row with the visible columns' headers. Default <c>false</c>, which
    /// is what spreadsheets do for a plain copy and what pasting back into cells expects; set <c>true</c> to
    /// paste into a spreadsheet as a table with a header row.
    /// </summary>
    public bool CopyIncludesHeaders { get; set; }

    /// <summary>
    /// How copied text that a spreadsheet would run as a formula is written: text starting with <c>=</c>, <c>+</c>,
    /// <c>-</c>, <c>@</c>, a tab or a carriage return. Default <see cref="Export.KumikoFormulaInjection.None"/>: the text is
    /// copied as it is shown, and a spreadsheet can run it. With <see cref="Export.KumikoFormulaInjection.Prefix"/> it gets
    /// a leading apostrophe; numbers, dates and headers are not altered, and a paste into this grid still brings back the
    /// text without it. Set it where the rows hold text from people you do not trust.
    /// </summary>
    public Export.KumikoFormulaInjection CopyFormulaInjection { get; set; } = Export.KumikoFormulaInjection.None;

    /// <summary>
    /// Raised when the selected rows or cells are about to be copied, with their tab-separated text (see
    /// <see cref="KumikoTsvFormatter"/>). A handler that puts the text somewhere itself sets
    /// <see cref="ClipboardTextEventArgs.Handled"/> to keep <see cref="Clipboard"/> from also taking it.
    /// </summary>
    public event EventHandler<ClipboardTextEventArgs>? ClipboardCopyRequested;

    /// <summary>
    /// Copies the selected rows as tab-separated text: the visible columns in display order, each cell as its
    /// display text, the header row first when <see cref="CopyIncludesHeaders"/> is set. The text goes to
    /// <see cref="ClipboardCopyRequested"/> and then, if no handler took it, to <see cref="Clipboard"/>.
    /// </summary>
    /// <remarks>
    /// When cells are selected (<see cref="KumikoSelectionModel.Unit"/>), the selected cells are copied as one block.
    /// Several ranges are copied together when every selected row has the same columns selected; otherwise only the
    /// active range is. Group rows, the selection column and rows that cannot be selected are left out. The grid also keeps
    /// the values of its last copy: <see cref="PasteAsync"/> writes those, with every digit and time of day the text does
    /// not show, as long as the clipboard holds that text.
    /// </remarks>
    /// <param name="selection">The selection to copy.</param>
    /// <param name="dataSource">The data source the selection belongs to.</param>
    /// <returns><c>true</c> when the text was handed over; <c>false</c> with no selected rows, no taker or no data.</returns>
    public bool CopySelection(KumikoSelectionModel selection, KumikoSource dataSource) =>
        CopyRows(selection, dataSource, CopyIncludesHeaders);

    /// <summary>
    /// <see cref="CopySelection"/> with the header row decided by the caller (the row menu's two copy items), whatever
    /// <see cref="CopyIncludesHeaders"/> says.
    /// </summary>
    internal bool CopyRows(KumikoSelectionModel selection, KumikoSource dataSource, bool includeHeaders)
    {
        if (FormatSelection(selection, dataSource, includeHeaders) is not { } copy) return false;

        bool taken = OfferCopy(copy) || Clipboard?.TrySetText(copy.Text) == true;
        if (taken) _ownCopy = copy;
        return taken;
    }

    /// <summary>The selected rows or cells as text, with their values; null when there is nothing to copy.</summary>
    private OwnCopy? FormatSelection(KumikoSelectionModel selection, KumikoSource dataSource, bool includeHeaders)
    {
        if (!selection.HasSelection) return null;

        var block = selection.SelectsCells ? CellBlock.ToCopy(selection) : null;
        if (selection.SelectsCells && block == null) return null;
        var columns = block?.Columns ?? KumikoTsvFormatter.ColumnsOf(dataSource);
        var copy = new OwnCopy(columns, includeHeaders);
        copy.Text = KumikoTsvFormatter.FormatAscending(
            dataSource, block?.Rows ?? selection.SelectedRows.Order(), columns, includeHeaders, copy,
            guardFormulas: CopyFormulaInjection == Export.KumikoFormulaInjection.Prefix);
        return copy.Text.Length == 0 ? null : copy;
    }

    /// <summary>Whether a handler of <see cref="ClipboardCopyRequested"/> put the text somewhere itself.</summary>
    private bool OfferCopy(OwnCopy copy)
    {
        var args = new ClipboardTextEventArgs(copy.Text);
        ClipboardCopyRequested?.Invoke(this, args);
        return args.Handled;
    }

    private void WireEditorClipboard(EditSession? session)
    {
        if (session == null) return;
        session.ClipboardCopyRequested += OnEditorCopyRequested;
        session.ClipboardPasteRequested += OnEditorPasteRequested;
    }

    private void UnwireEditorClipboard(EditSession? session)
    {
        if (session == null) return;
        session.ClipboardCopyRequested -= OnEditorCopyRequested;
        session.ClipboardPasteRequested -= OnEditorPasteRequested;
    }

    private void WireSearchClipboard(DrawnFilterPopup popup)
    {
        popup.SearchCopyRequested += OnEditorCopyRequested;
        popup.SearchPasteRequested += (_, e) =>
            ReadClipboardForPaste(e, popup, static (p, text) => p.PasteSearchText(text), static p => p.SearchTextInput);
    }

    private void OnEditorCopyRequested(object? sender, ClipboardTextEventArgs e)
    {
        if (Clipboard is { } clipboard && clipboard.TrySetText(e.Text))
            e.Handled = true;
    }

    private void OnEditorPasteRequested(object? sender, ClipboardRequestEventArgs e)
    {
        if (_editSession is not { } session) return;
        ReadClipboardForPaste(e, session, static (s, text) => s.PasteText(text), static s => s.ActiveTextInput);
    }

    /// <summary>
    /// Answers a paste request from the clipboard: a text that is ready goes straight into the request; a
    /// clipboard that is still reading marks the request pending and pastes when it completes, provided the
    /// same text surface still has the keyboard (the user did not move on in the meantime).
    /// </summary>
    private void ReadClipboardForPaste<T>(ClipboardRequestEventArgs e, T owner, Action<T, string?> paste, Func<T, ITextInputSession?> surface)
    {
        if (Clipboard is not { } clipboard) return;

        Task<string?> read;
        try { read = clipboard.GetTextAsync(); }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or UnauthorizedAccessException or InvalidOperationException or NotSupportedException or TaskCanceledException) { return; }

        if (read.IsCompletedSuccessfully)
        {
            e.Text = read.Result;
            return;
        }
        if (read.IsFaulted || read.IsCanceled) return;

        e.IsPending = true;
        var expected = surface(owner);
        read.ContinueWith(
            t =>
            {
                if (t.IsCompletedSuccessfully && ReferenceEquals(surface(owner), expected))
                    paste(owner, t.Result);
            },
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            SynchronizationContext.Current is not null
                ? TaskScheduler.FromCurrentSynchronizationContext()
                : TaskScheduler.Current);
    }
}
