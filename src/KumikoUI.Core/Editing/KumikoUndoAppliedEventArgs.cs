namespace KumikoUI.Core.Editing;

/// <summary>The data of <see cref="KumikoUndoStack.Applied"/>: what one undo or redo changed, and what it could not.</summary>
public sealed class KumikoUndoAppliedEventArgs : EventArgs
{
    /// <summary>Creates the event data.</summary>
    /// <param name="isRedo">True for a redo, false for an undo.</param>
    /// <param name="name">The step's name, or null.</param>
    /// <param name="changes">The cells that changed.</param>
    /// <param name="skipped">The cells that were left as they are.</param>
    /// <exception cref="ArgumentNullException"><paramref name="changes"/> or <paramref name="skipped"/> is null.</exception>
    public KumikoUndoAppliedEventArgs(bool isRedo, string? name, IReadOnlyList<KumikoCellChange> changes,
        IReadOnlyList<KumikoUndoSkippedChange> skipped)
    {
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(skipped);
        IsRedo = isRedo;
        Name = name;
        Changes = changes;
        Skipped = skipped;
    }

    /// <summary>True for <see cref="KumikoUndoStack.Redo"/>, false for <see cref="KumikoUndoStack.Undo"/>.</summary>
    public bool IsRedo { get; }

    /// <summary>The name given to <see cref="KumikoUndoStack.BeginGroup"/>, or null.</summary>
    public string? Name { get; }

    /// <summary>
    /// The cells that changed, as they changed now: for an undo <see cref="KumikoCellChange.OldValue"/> is the undone
    /// value and <see cref="KumikoCellChange.NewValue"/> the restored one.
    /// </summary>
    public IReadOnlyList<KumikoCellChange> Changes { get; }

    /// <summary>The cells that were left as they are, each with the reason. They are no longer part of the step.</summary>
    public IReadOnlyList<KumikoUndoSkippedChange> Skipped { get; }
}
