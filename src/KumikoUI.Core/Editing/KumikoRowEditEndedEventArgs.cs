namespace KumikoUI.Core.Editing;

/// <summary>Data for <see cref="EditSession.RowEditEnded"/>: a row edit was committed or canceled.</summary>
public sealed class KumikoRowEditEndedEventArgs : EventArgs
{
    /// <summary>Creates the event data.</summary>
    /// <param name="dataItem">The row's item.</param>
    /// <param name="committed">Whether the changes were kept.</param>
    /// <param name="changes">The changed cells.</param>
    /// <exception cref="ArgumentNullException"><paramref name="dataItem"/> or <paramref name="changes"/> is null.</exception>
    public KumikoRowEditEndedEventArgs(object dataItem, bool committed, IReadOnlyList<KumikoCellChange> changes)
    {
        ArgumentNullException.ThrowIfNull(dataItem);
        ArgumentNullException.ThrowIfNull(changes);
        DataItem = dataItem;
        Committed = committed;
        Changes = changes;
    }

    /// <summary>The row's item.</summary>
    public object DataItem { get; }

    /// <summary>True when the changes were kept, false when they were taken back.</summary>
    public bool Committed { get; }

    /// <summary>
    /// The cells the row edit changed, one entry per column; for a canceled edit, the changes that were taken back. Empty
    /// when every cell was changed back to its first value.
    /// </summary>
    public IReadOnlyList<KumikoCellChange> Changes { get; }
}
