namespace KumikoUI.Core.Editing;

/// <summary>A cell an undo or redo left as it is.</summary>
/// <param name="Change">The change that was not made: from the value it expected in the cell to the one it would have written.</param>
/// <param name="Reason">Why it was not made.</param>
public readonly record struct KumikoUndoSkippedChange(KumikoCellChange Change, KumikoUndoSkipReason Reason);
