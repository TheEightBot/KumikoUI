namespace KumikoUI.Core.Models;

/// <summary>The announcements of undo and redo (#363).</summary>
public sealed partial record KumikoStrings
{
    /// <summary>The announcement when one cell was undone. <c>{0}</c> is the column header and <c>{1}</c> the restored text. Default: "Undo: {0} changed back to {1}".</summary>
    public string AnnounceUndoneCell { get; init; } = "Undo: {0} changed back to {1}";

    /// <summary>The announcement when several cells were undone. <c>{0}</c> is their number. Default: "Undo: {0} cells restored".</summary>
    public string AnnounceUndoneCells { get; init; } = "Undo: {0} cells restored";

    /// <summary>The announcement when one cell was redone. <c>{0}</c> is the column header and <c>{1}</c> the new text. Default: "Redo: {0} changed to {1}".</summary>
    public string AnnounceRedoneCell { get; init; } = "Redo: {0} changed to {1}";

    /// <summary>The announcement when several cells were redone. <c>{0}</c> is their number. Default: "Redo: {0} cells changed".</summary>
    public string AnnounceRedoneCells { get; init; } = "Redo: {0} cells changed";

    /// <summary>The announcement when an undo or redo had to leave cells alone (changed elsewhere, removed, read-only). <c>{0}</c> is their number. Default: "Cells left unchanged: {0}".</summary>
    public string AnnounceUndoSkipped { get; init; } = "Cells left unchanged: {0}";
}
