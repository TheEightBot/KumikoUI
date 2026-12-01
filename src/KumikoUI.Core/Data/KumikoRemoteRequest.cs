using KumikoUI.Core.Models;

namespace KumikoUI.Core.Data;

/// <summary>
/// One request the grid sends to an <see cref="IKumikoRemoteSource"/> (#359): the query, the row window, the scope (the
/// top level or one group) and the summaries wanted.
/// </summary>
public sealed class KumikoRemoteRequest
{
    /// <summary>Creates a request.</summary>
    /// <param name="query">The sort, filter and group state.</param>
    /// <param name="skip">The number of rows to skip.</param>
    /// <param name="take">The most rows to return (at least 1).</param>
    /// <param name="groupPath">The keys of the group whose rows or child groups are wanted, outermost first; null for the top level.</param>
    /// <param name="summaries">The summaries wanted; null for none.</param>
    /// <param name="includeTotalCount">Whether the total row count is wanted.</param>
    /// <param name="reason">Why the grid sends the request.</param>
    /// <param name="returnsGroups">
    /// Whether the source should return the next level of groups rather than rows (see <see cref="ReturnsGroups"/>).
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="query"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="skip"/> is negative or <paramref name="take"/> is below 1.</exception>
    /// <exception cref="ArgumentException"><paramref name="groupPath"/> is deeper than the query's group levels.</exception>
    public KumikoRemoteRequest(
        KumikoQuery query,
        int skip,
        int take,
        IReadOnlyList<object?>? groupPath = null,
        IReadOnlyList<SummaryColumnDescription>? summaries = null,
        bool includeTotalCount = false,
        KumikoRemoteRequestReason reason = KumikoRemoteRequestReason.Load,
        bool returnsGroups = false)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentOutOfRangeException.ThrowIfNegative(skip);
        ArgumentOutOfRangeException.ThrowIfLessThan(take, 1);
        if (groupPath != null && groupPath.Count > query.Groups.Count)
            throw new ArgumentException("The group path is deeper than the query's group levels.", nameof(groupPath));
        Query = query;
        Skip = skip;
        Take = take;
        GroupPath = groupPath;
        Summaries = summaries ?? Array.Empty<SummaryColumnDescription>();
        IncludeTotalCount = includeTotalCount;
        Reason = reason;
        ReturnsGroups = returnsGroups && GroupLevel < query.Groups.Count;
    }

    /// <summary>The sort, filter and group state.</summary>
    public KumikoQuery Query { get; }

    /// <summary>The number of rows to skip: the first row of the window.</summary>
    public int Skip { get; }

    /// <summary>The most rows to return: the size of the window.</summary>
    public int Take { get; }

    /// <summary>
    /// The keys of the group the request is for, outermost first (one key per level of <see cref="KumikoQuery.Groups"/>),
    /// or null for the top level. A null key is the group of rows whose value is null.
    /// </summary>
    public IReadOnlyList<object?>? GroupPath { get; }

    /// <summary>The number of group levels above the request's scope: 0 for the top level.</summary>
    public int GroupLevel => GroupPath?.Count ?? 0;

    /// <summary>
    /// Whether the source should return groups (the level <see cref="GroupLevel"/> of <see cref="KumikoQuery.Groups"/>)
    /// rather than rows. The grid asks for groups only from a source with <see cref="KumikoRemoteCapabilities.Group"/>,
    /// and only above the innermost level; a source without that capability gets the groups in <see cref="Query"/> and is
    /// asked for rows, which the grid groups itself.
    /// </summary>
    public bool ReturnsGroups { get; }

    /// <summary>
    /// The summaries wanted: the grid's table summaries for a top-level request, its group and caption summaries for a
    /// request that returns groups. Empty unless the source has <see cref="KumikoRemoteCapabilities.Summaries"/>. Key the
    /// values with <see cref="KumikoRemoteResult.SummaryKey(string, SummaryType)"/>.
    /// </summary>
    public IReadOnlyList<SummaryColumnDescription> Summaries { get; }

    /// <summary>Whether the grid wants <see cref="KumikoRemoteResult.TotalCount"/>.</summary>
    public bool IncludeTotalCount { get; }

    /// <summary>Why the grid sends the request.</summary>
    public KumikoRemoteRequestReason Reason { get; }
}

/// <summary>Why the grid sends a <see cref="KumikoRemoteRequest"/>.</summary>
public enum KumikoRemoteRequestReason
{
    /// <summary>The first load after the source was set, or a reload the app asked for.</summary>
    Load,

    /// <summary>The sort, filter or grouping changed.</summary>
    QueryChanged,

    /// <summary>The row window changed (<see cref="KumikoRemoteView.SetWindow"/>).</summary>
    WindowChanged,

    /// <summary>A group was expanded and its rows or child groups are not loaded yet.</summary>
    GroupExpanded,
}
