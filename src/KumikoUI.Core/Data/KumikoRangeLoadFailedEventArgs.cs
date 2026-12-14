namespace KumikoUI.Core.Data;

/// <summary>Event data for <see cref="Models.KumikoSource.RangeLoadFailed"/>: a request to an <see cref="IKumikoVirtualSource"/> failed (#360).</summary>
public sealed class KumikoRangeLoadFailedEventArgs : EventArgs
{
    /// <summary>Creates the event data.</summary>
    /// <param name="start">The first row of the range.</param>
    /// <param name="count">The rows of the range; 0 when reading the row count failed.</param>
    /// <param name="error">The exception.</param>
    /// <exception cref="ArgumentNullException"><paramref name="error"/> is <c>null</c>.</exception>
    public KumikoRangeLoadFailedEventArgs(int start, int count, Exception error)
    {
        ArgumentNullException.ThrowIfNull(error);
        Start = start;
        Count = count;
        Error = error;
    }

    /// <summary>The index of the first row that was asked for. Pass it to <see cref="Models.KumikoSource.InvalidateRange"/> to retry.</summary>
    public int Start { get; }

    /// <summary>How many rows were asked for; 0 when it was the row count that could not be read.</summary>
    public int Count { get; }

    /// <summary>What the source threw.</summary>
    public Exception Error { get; }

    /// <summary>The message the grid announces to screen readers. Null (the default) announces the localized standard text.</summary>
    public string? ErrorText { get; set; }
}
