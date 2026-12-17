using KumikoUI.Core.Models;

namespace KumikoUI.Core.Data;

/// <summary>What an <see cref="IKumikoRemoteSource"/> returns for one <see cref="KumikoRemoteRequest"/> (#359).</summary>
public sealed class KumikoRemoteResult
{
    /// <summary>
    /// The rows of the window, in the order the grid shows them. Ignored for a request that returns groups
    /// (<see cref="KumikoRemoteRequest.ReturnsGroups"/>). Null entries are skipped, as for local items. Default: empty.
    /// </summary>
    public IReadOnlyList<object> Items { get; init; } = Array.Empty<object>();

    /// <summary>
    /// The number of rows the query matches (of the whole query, or of the request's group), or null when unknown.
    /// </summary>
    public int? TotalCount { get; init; }

    /// <summary>
    /// The groups at the request's level, in the order the grid shows them, when the request returns groups
    /// (<see cref="KumikoRemoteRequest.ReturnsGroups"/>); null otherwise. A source that cannot group returns null and the
    /// grid shows the rows ungrouped.
    /// </summary>
    public IReadOnlyList<KumikoRemoteGroup>? Groups { get; init; }

    /// <summary>
    /// The summaries of a top-level request over the whole query, keyed by <see cref="SummaryKey(string, SummaryType)"/>; null when the
    /// source does not compute them. A missing key shows an empty value.
    /// </summary>
    public IReadOnlyDictionary<string, object?>? Summaries { get; init; }

    /// <summary>
    /// The key of one summary value in <see cref="Summaries"/> and <see cref="KumikoRemoteGroup.Summaries"/>:
    /// <c>"PropertyName:SummaryType"</c>, for example <c>"Amount:Sum"</c>. Compared ignoring case.
    /// </summary>
    /// <param name="propertyName">The summarized property (<see cref="SummaryColumnDescription.PropertyName"/>).</param>
    /// <param name="type">The aggregate (<see cref="SummaryColumnDescription.SummaryType"/>).</param>
    /// <returns>The key.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="propertyName"/> is null.</exception>
    public static string SummaryKey(string propertyName, SummaryType type)
    {
        ArgumentNullException.ThrowIfNull(propertyName);
        return $"{propertyName}:{type}";
    }

    /// <summary>The key of a summary description's value (see <see cref="SummaryKey(string, SummaryType)"/>).</summary>
    /// <param name="description">The summary description.</param>
    /// <returns>The key.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="description"/> is null.</exception>
    public static string SummaryKey(SummaryColumnDescription description)
    {
        ArgumentNullException.ThrowIfNull(description);
        return SummaryKey(description.PropertyName, description.SummaryType);
    }

    /// <summary>The value of <paramref name="description"/> in <paramref name="summaries"/> (ignoring case), or null.</summary>
    internal static object? Lookup(IReadOnlyDictionary<string, object?>? summaries, SummaryColumnDescription description)
    {
        if (summaries == null) return null;
        string key = SummaryKey(description);
        if (summaries.TryGetValue(key, out var value)) return value;
        foreach (var pair in summaries)
            if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase)) return pair.Value;
        return null;
    }
}

/// <summary>
/// One group a server returned for a grouped <see cref="KumikoRemoteRequest"/> (#359): its key, how many rows it holds
/// and its summaries. The grid draws it as a group header and asks for its rows (or its child groups) only when it is
/// expanded.
/// </summary>
/// <param name="Key">The group key: the value of the level's property; null is the group of rows without a value.</param>
/// <param name="ItemCount">The number of rows in the group, at every nested level.</param>
public sealed record KumikoRemoteGroup(object? Key, int ItemCount)
{
    /// <summary>
    /// The group's summaries (its group summary rows and its caption), keyed by
    /// <see cref="KumikoRemoteResult.SummaryKey(string, SummaryType)"/>; null (the default) when the source does not compute them.
    /// </summary>
    public IReadOnlyDictionary<string, object?>? Summaries { get; init; }
}
