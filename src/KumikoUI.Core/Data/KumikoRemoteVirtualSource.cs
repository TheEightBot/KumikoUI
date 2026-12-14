using KumikoUI.Core.Models;

namespace KumikoUI.Core.Data;

/// <summary>
/// An <see cref="IKumikoRemoteSource"/> used as an <see cref="IKumikoVirtualSource"/> (#360): every range is a
/// <see cref="KumikoRemoteRequest"/> with that <see cref="KumikoRemoteRequest.Skip"/> and
/// <see cref="KumikoRemoteRequest.Take"/>. The grid recognizes it and reads the row count, the table summaries (with
/// <see cref="KumikoRemoteCapabilities.Summaries"/>) and the first rows with one request.
/// </summary>
/// <remarks>
/// The server must sort and filter for the grid to do so: a source without <see cref="KumikoRemoteCapabilities.Sort"/> or
/// <see cref="KumikoRemoteCapabilities.Filter"/> shows its rows unsorted or unfiltered, because the grid has only part of
/// them. A filter expression is refused without <see cref="KumikoRemoteCapabilities.FilterExpression"/>, and a search hides
/// no rows without <see cref="KumikoRemoteCapabilities.Search"/>. Turn off <see cref="KumikoColumn.AllowSorting"/> and <see cref="KumikoColumn.AllowFiltering"/> then.
/// </remarks>
public sealed class KumikoRemoteVirtualSource : IKumikoVirtualSource
{
    /// <summary>Creates the adapter.</summary>
    /// <param name="source">The server.</param>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="source"/> cannot tell its <see cref="KumikoRemoteCapabilities.TotalCount"/>.</exception>
    public KumikoRemoteVirtualSource(IKumikoRemoteSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!source.Capabilities.HasFlag(KumikoRemoteCapabilities.TotalCount))
            throw new ArgumentException("A virtual source needs the number of rows: the remote source lacks the TotalCount capability.", nameof(source));
        Source = source;
    }

    /// <summary>The server.</summary>
    public IKumikoRemoteSource Source { get; }

    /// <inheritdoc/>
    public async Task<int> GetCountAsync(KumikoQuery query, CancellationToken cancellationToken) =>
        TotalOf(await FetchAsync(query, 0, 1, null, true, KumikoRemoteRequestReason.Load, cancellationToken).ConfigureAwait(false));

    /// <inheritdoc/>
    public async Task<IReadOnlyList<object>> GetRangeAsync(int start, int count, KumikoQuery query, CancellationToken cancellationToken) =>
        (await FetchAsync(query, start, count, null, false, KumikoRemoteRequestReason.WindowChanged, cancellationToken)
            .ConfigureAwait(false)).Items;

    /// <summary>One request to the server; never returns null.</summary>
    internal async Task<KumikoRemoteResult> FetchAsync(KumikoQuery query, int start, int count,
        IReadOnlyList<SummaryColumnDescription>? summaries, bool includeTotal, KumikoRemoteRequestReason reason,
        CancellationToken cancellationToken) =>
        await Source.QueryAsync(new KumikoRemoteRequest(query, start, count) { Summaries = summaries, IncludeTotalCount = includeTotal, Reason = reason },
            cancellationToken).ConfigureAwait(false)
        ?? throw new InvalidOperationException("The remote source returned no result.");

    internal static int TotalOf(KumikoRemoteResult result) =>
        result.TotalCount ?? throw new InvalidOperationException("The remote source returned no total count.");
}
