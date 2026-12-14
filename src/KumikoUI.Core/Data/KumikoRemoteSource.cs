using KumikoUI.Core.Models;

namespace KumikoUI.Core.Data;

/// <summary>
/// An <see cref="IKumikoRemoteSource"/> made of delegates (#359), so a remote source is a lambda over the app's own API
/// client: <c>new KumikoRemoteSource(KumikoRemoteCapabilities.Sort | KumikoRemoteCapabilities.TotalCount, (request, ct) => api.QueryAsync(request, ct))</c>.
/// Supplying a distinct-values delegate adds <see cref="KumikoRemoteCapabilities.DistinctValues"/>.
/// </summary>
public sealed class KumikoRemoteSource : IKumikoRemoteSource, IKumikoDistinctValuesSource
{
    private readonly Func<KumikoRemoteRequest, CancellationToken, Task<KumikoRemoteResult>> _query;
    private readonly Func<string, KumikoQuery, CancellationToken, Task<KumikoDistinctValuesResult>>? _distinctValues;

    /// <summary>Creates a source.</summary>
    /// <param name="capabilities">What <paramref name="query"/> does on the server.</param>
    /// <param name="query">Runs one request (see <see cref="IKumikoRemoteSource.QueryAsync"/>).</param>
    /// <param name="distinctValues">
    /// Lists a property's distinct values (see <see cref="IKumikoDistinctValuesSource.GetDistinctValuesAsync"/>); null
    /// when the server cannot.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="query"/> is null.</exception>
    public KumikoRemoteSource(
        KumikoRemoteCapabilities capabilities,
        Func<KumikoRemoteRequest, CancellationToken, Task<KumikoRemoteResult>> query,
        Func<string, KumikoQuery, CancellationToken, Task<KumikoDistinctValuesResult>>? distinctValues = null)
    {
        ArgumentNullException.ThrowIfNull(query);
        _query = query;
        _distinctValues = distinctValues;
        Capabilities = distinctValues != null
            ? capabilities | KumikoRemoteCapabilities.DistinctValues
            : capabilities & ~KumikoRemoteCapabilities.DistinctValues;
    }

    /// <inheritdoc />
    public KumikoRemoteCapabilities Capabilities { get; }

    /// <inheritdoc />
    public Task<KumikoRemoteResult> QueryAsync(KumikoRemoteRequest request, CancellationToken cancellationToken) =>
        _query(request, cancellationToken);

    /// <inheritdoc />
    /// <exception cref="NotSupportedException">No distinct-values delegate was supplied.</exception>
    public Task<KumikoDistinctValuesResult> GetDistinctValuesAsync(string propertyName, KumikoQuery query,
        CancellationToken cancellationToken) =>
        _distinctValues is { } values
            ? values(propertyName, query, cancellationToken)
            : throw new NotSupportedException("This remote source lists no distinct values.");
}

/// <summary>The loading state of a <see cref="KumikoRemoteView"/>.</summary>
public enum KumikoRemoteState
{
    /// <summary>No request is in flight and the last one succeeded (or none was sent).</summary>
    Idle,

    /// <summary>A request is scheduled or in flight; the rows on screen are the previous result.</summary>
    Loading,

    /// <summary>The last request failed; the rows on screen are the previous result. <see cref="KumikoRemoteView.ReloadAsync"/> retries.</summary>
    Failed,
}

/// <summary>The data of <see cref="KumikoRemoteView.QueryFailed"/>: the request that failed and why.</summary>
public sealed class KumikoRemoteQueryFailedEventArgs : EventArgs
{
    /// <summary>Creates the event data.</summary>
    /// <param name="request">The request that failed.</param>
    /// <param name="error">The exception the source threw.</param>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> or <paramref name="error"/> is null.</exception>
    public KumikoRemoteQueryFailedEventArgs(KumikoRemoteRequest request, Exception error)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(error);
        Request = request;
        Error = error;
    }

    /// <summary>The request that failed. A request with a <see cref="KumikoRemoteRequest.GroupPath"/> was for one group's rows.</summary>
    public KumikoRemoteRequest Request { get; }

    /// <summary>The exception the source threw.</summary>
    public Exception Error { get; }

    /// <summary>
    /// The user-facing message of the failure, announced to screen readers and kept in
    /// <see cref="KumikoRemoteView.ErrorText"/>; null (the default) announces <see cref="KumikoStrings.RemoteLoadFailed"/>.
    /// A handler can set it.
    /// </summary>
    public string? ErrorText { get; set; }
}
