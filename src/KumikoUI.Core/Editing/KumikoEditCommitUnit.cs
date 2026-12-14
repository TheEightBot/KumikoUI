namespace KumikoUI.Core.Editing;

/// <summary>What one edit transaction covers: each cell on its own, or the cells of a row together (#351).</summary>
public enum KumikoEditCommitUnit
{
    /// <summary>Every cell commits on its own (the default).</summary>
    Cell,

    /// <summary>
    /// The edited cells of a row are kept or discarded together: the first committed cell opens a row edit, leaving the
    /// row commits it after <see cref="EditSession.RowValidating"/>, and Escape takes all of them back.
    /// </summary>
    Row,
}
