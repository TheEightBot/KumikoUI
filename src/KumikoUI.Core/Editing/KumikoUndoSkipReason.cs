namespace KumikoUI.Core.Editing;

/// <summary>Why <see cref="KumikoUndoStack.Undo"/> or <see cref="KumikoUndoStack.Redo"/> left a cell as it is.</summary>
public enum KumikoUndoSkipReason
{
    /// <summary>The item is no longer in the collection.</summary>
    ItemRemoved,

    /// <summary>The column is no longer one of the grid's columns.</summary>
    ColumnRemoved,

    /// <summary>The cell is read-only now (<see cref="EditSession.IsCellReadOnly"/>).</summary>
    ReadOnly,

    /// <summary>The cell holds another value than the recorded change left in it: something else changed it since.</summary>
    ValueChanged,

    /// <summary>The value was refused: it could not be written or, for a redo, a validator refused it.</summary>
    Refused,
}
