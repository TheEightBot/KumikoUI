namespace KumikoUI.Core.Data;

/// <summary>
/// A data source that runs the grid's query on a server (#359): sorting, filtering, grouping and summaries happen
/// where the data lives, and the grid asks only for the rows it shows. Set it through
/// <see cref="Models.KumikoSource.RemoteSource"/> (or the hosts' <c>RemoteSource</c> property); the grid then sends a
/// <see cref="KumikoRemoteRequest"/> whenever its sort, filter, grouping or row window changes and shows the rows the
/// <see cref="KumikoRemoteResult"/> returns. <see cref="KumikoRemoteSource"/> is a ready-made delegate implementation.
/// </summary>
/// <remarks>
/// <para>
/// <b>What to return.</b> For a request whose <see cref="KumikoRemoteRequest.ReturnsGroups"/> is true, return the groups
/// of the next level under <see cref="KumikoRemoteRequest.GroupPath"/> (<see cref="KumikoRemoteResult.Groups"/>: key, row
/// count and the requested summaries). Otherwise return the rows (<see cref="KumikoRemoteResult.Items"/>) of the window
/// <see cref="KumikoRemoteRequest.Skip"/> / <see cref="KumikoRemoteRequest.Take"/>: of the whole query when
/// <see cref="KumikoRemoteRequest.GroupPath"/> is null, of that group otherwise. Return the total row count and the
/// summaries when <see cref="Capabilities"/> says so.
/// </para>
/// <para>
/// <b>Threading.</b> <see cref="QueryAsync"/> is called on the UI thread. Await I/O as usual; the grid applies the
/// result on the UI thread (it posts the completion there when it finishes on another thread).
/// </para>
/// <para>
/// <b>Concurrency.</b> The grid keeps one query in flight: a newer request (a sort while the previous load runs) cancels
/// the older one through its token, and a result that still arrives for it is ignored. Requests for the rows of
/// expanded groups run side by side and are canceled with their query. A failed request keeps the rows on screen and
/// raises <see cref="KumikoRemoteView.QueryFailed"/>.
/// </para>
/// <para>
/// <b>Not only flat rows.</b> A request names its scope (the top level, or one group by
/// <see cref="KumikoRemoteRequest.GroupPath"/>) and a result returns either rows or the next level of groups, so one
/// result describes one level of a hierarchy rather than a flat list. Hierarchical row sources can extend the same
/// shape with another kind of scope.
/// </para>
/// </remarks>
public interface IKumikoRemoteSource
{
    /// <summary>
    /// What the source does on the server. Read when the source is set and before each request; the grid does the
    /// query parts the source lacks itself, over the loaded rows.
    /// </summary>
    KumikoRemoteCapabilities Capabilities { get; }

    /// <summary>Runs one request.</summary>
    /// <param name="request">The query, the row window, the scope and the summaries wanted.</param>
    /// <param name="cancellationToken">
    /// Canceled when the grid no longer wants the result (a newer query, the source replaced, the grid disposed). Honor
    /// it by throwing <see cref="OperationCanceledException"/> or by returning early.
    /// </param>
    /// <returns>The rows or groups, and the counts and summaries the source computes.</returns>
    Task<KumikoRemoteResult> QueryAsync(KumikoRemoteRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// An optional companion of <see cref="IKumikoRemoteSource"/> that lists a column's distinct values on the server, for a
/// filter's value list (<see cref="KumikoRemoteCapabilities.DistinctValues"/>). Without it a value list shows only the
/// values of the loaded rows. Read through <see cref="KumikoRemoteView.GetDistinctValuesAsync"/>.
/// </summary>
public interface IKumikoDistinctValuesSource
{
    /// <summary>The distinct values of a property under a query.</summary>
    /// <param name="propertyName">
    /// The column's <see cref="Models.KumikoColumn.PropertyName"/>, or its <see cref="Models.KumikoColumn.Key"/> when it has none.
    /// </param>
    /// <param name="query">The current query without the column's own filter, so the list shows every reachable value.</param>
    /// <param name="cancellationToken">Canceled when the list is no longer wanted.</param>
    /// <returns>The values, and whether there are more.</returns>
    Task<KumikoDistinctValuesResult> GetDistinctValuesAsync(string propertyName, KumikoQuery query, CancellationToken cancellationToken);
}

/// <summary>
/// What an <see cref="IKumikoRemoteSource"/> does on the server (#359). The grid sends the whole query and does the
/// parts the source lacks itself, over the rows it received.
/// </summary>
[Flags]
public enum KumikoRemoteCapabilities
{
    /// <summary>The source returns a window of rows only; the grid sorts, filters and groups the loaded rows.</summary>
    None = 0,

    /// <summary>The source sorts by <see cref="KumikoQuery.Sorts"/>; the grid keeps the order it returns.</summary>
    Sort = 1,

    /// <summary>
    /// The source filters by <see cref="KumikoQuery.Filters"/>; the grid shows what it returns. A filter predicate
    /// (<see cref="Models.KumikoSource.SetFilter"/>) cannot be sent and is refused.
    /// </summary>
    Filter = 2,

    /// <summary>
    /// The source groups by <see cref="KumikoQuery.Groups"/>: it returns <see cref="KumikoRemoteResult.Groups"/> with
    /// their keys, counts and summaries, and the rows of one group when asked with a
    /// <see cref="KumikoRemoteRequest.GroupPath"/>. Collapsed groups load nothing. Group descriptions with a
    /// <see cref="Models.GroupDescription.KeySelector"/> cannot be sent and are refused.
    /// </summary>
    Group = 4,

    /// <summary>
    /// The source computes the summaries a request names (<see cref="KumikoRemoteRequest.Summaries"/>) over the whole
    /// query (<see cref="KumikoRemoteResult.Summaries"/>) and over each group (<see cref="KumikoRemoteGroup.Summaries"/>),
    /// and the grid shows them in its table, group and caption summaries instead of aggregating the loaded rows.
    /// </summary>
    Summaries = 8,

    /// <summary>The source returns <see cref="KumikoRemoteResult.TotalCount"/>: the number of rows the query matches.</summary>
    TotalCount = 16,

    /// <summary>The source also implements <see cref="IKumikoDistinctValuesSource"/>.</summary>
    DistinctValues = 32,

    /// <summary>
    /// The source filters by <see cref="KumikoQuery.FilterExpression"/>. Without it the grid refuses an expression
    /// (<see cref="Models.KumikoSource.SetFilterExpression"/>), because it could only filter the loaded rows.
    /// </summary>
    FilterExpression = 64,

    /// <summary>
    /// The source filters by <see cref="KumikoQuery.SearchText"/>. Without it a search
    /// (<see cref="Models.KumikoSource.SearchText"/>) marks the matches in the loaded rows and hides nothing, whatever
    /// <see cref="Models.KumikoSource.SearchFiltersRows"/> says.
    /// </summary>
    Search = 128,
}
