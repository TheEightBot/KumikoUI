using KumikoUI.Core.Models;

namespace KumikoUI.Core.Data;

/// <summary>
/// A snapshot of a grid's sort, filter and group state (#359): what a server needs to run the same query the grid
/// would run locally. <see cref="KumikoSource.GetQuery"/> takes one, <see cref="KumikoSource.QueryChanged"/> carries one,
/// and every <see cref="KumikoRemoteRequest"/> is built around one.
/// </summary>
/// <remarks>
/// The lists are copies taken when the snapshot was made, so later sort, filter or group changes do not alter them.
/// The <see cref="FilterDescription"/> and <see cref="GroupDescription"/> objects themselves are the grid's own, shared
/// rather than cloned: read them, do not change them.
/// </remarks>
public sealed class KumikoQuery
{
    /// <summary>A query with no sort, no filter and no grouping.</summary>
    public static KumikoQuery Empty { get; } = new(null, null, null);

    /// <summary>Creates a query from the given sorts, filters and groups (each copied; null is empty).</summary>
    /// <param name="sorts">The sort keys, primary first.</param>
    /// <param name="filters">The active column filters.</param>
    /// <param name="groups">The group levels, outermost first.</param>
    public KumikoQuery(
        IEnumerable<KumikoSortDescriptor>? sorts,
        IEnumerable<FilterDescription>? filters,
        IEnumerable<GroupDescription>? groups)
    {
        Sorts = sorts?.ToArray() ?? Array.Empty<KumikoSortDescriptor>();
        Filters = filters?.ToArray() ?? Array.Empty<FilterDescription>();
        Groups = groups?.ToArray() ?? Array.Empty<GroupDescription>();
    }

    /// <summary>
    /// The sort keys in priority order (primary first). Each names the column's <see cref="KumikoColumn.PropertyName"/>,
    /// or its <see cref="KumikoColumn.Key"/> when it has no property name (see <see cref="KumikoSortDescriptor"/>).
    /// </summary>
    public IReadOnlyList<KumikoSortDescriptor> Sorts { get; }

    /// <summary>
    /// The active column filters (<see cref="FilterDescription.IsActive"/>), in column order. A filter's column is
    /// <see cref="FilterDescription.Column"/>; map its <see cref="KumikoColumn.PropertyName"/>, value list and conditions
    /// to the server's own query language.
    /// </summary>
    public IReadOnlyList<FilterDescription> Filters { get; }

    /// <summary>The group levels, outermost first.</summary>
    public IReadOnlyList<GroupDescription> Groups { get; }

    /// <summary>Whether the query has no sort, no filter and no grouping.</summary>
    public bool IsEmpty => Sorts.Count == 0 && Filters.Count == 0 && Groups.Count == 0;

    /// <summary>
    /// The active filter of the column whose property name (or key, for a column without one) is
    /// <paramref name="propertyName"/> (ignoring case), or null.
    /// </summary>
    /// <param name="propertyName">The property name to look for.</param>
    /// <returns>The filter, or null when the property is not filtered.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="propertyName"/> is null.</exception>
    public FilterDescription? FindFilter(string propertyName)
    {
        ArgumentNullException.ThrowIfNull(propertyName);
        foreach (var filter in Filters)
            if (string.Equals(PropertyNameOf(filter.Column), propertyName, StringComparison.OrdinalIgnoreCase))
                return filter;
        return null;
    }

    /// <summary>A copy of this query without <paramref name="column"/>'s filter (for its own value list).</summary>
    internal KumikoQuery WithoutFilterOf(KumikoColumn column) =>
        new(Sorts, Filters.Where(f => !ReferenceEquals(f.Column, column)), Groups);

    /// <summary>The name a query uses for a column: its property name, or its key when it has none, or "".</summary>
    internal static string PropertyNameOf(KumikoColumn column) =>
        !string.IsNullOrEmpty(column.PropertyName) ? column.PropertyName : column.Key ?? string.Empty;
}

/// <summary>
/// One sort key of a <see cref="KumikoQuery"/>: a property and a direction. The property is the column's
/// <see cref="KumikoColumn.PropertyName"/>, or its <see cref="KumikoColumn.Key"/> for a column that has no property name
/// (one that reads its value through <see cref="KumikoColumn.ValueAccessor"/>); such a column needs a key a server
/// understands to be sorted remotely.
/// </summary>
/// <param name="PropertyName">The property to sort by.</param>
/// <param name="Direction">The direction; never <see cref="KumikoSortDirection.None"/> in a query the grid builds.</param>
public readonly record struct KumikoSortDescriptor(string PropertyName, KumikoSortDirection Direction);

/// <summary>Which parts of a <see cref="KumikoQuery"/> a <see cref="KumikoQueryChangedEventArgs"/> reports as changed.</summary>
[Flags]
public enum KumikoQueryChanges
{
    /// <summary>Nothing changed.</summary>
    None = 0,

    /// <summary>The sorted columns or their directions.</summary>
    Sort = 1,

    /// <summary>The column filters or the filter predicate.</summary>
    Filter = 2,

    /// <summary>The group descriptions.</summary>
    Group = 4,
}

/// <summary>The data of <see cref="KumikoSource.QueryChanged"/>: the new query and what changed in it (#359).</summary>
public sealed class KumikoQueryChangedEventArgs : EventArgs
{
    /// <summary>Creates the event data.</summary>
    /// <param name="query">The query after the change.</param>
    /// <param name="changes">What changed.</param>
    /// <exception cref="ArgumentNullException"><paramref name="query"/> is null.</exception>
    public KumikoQueryChangedEventArgs(KumikoQuery query, KumikoQueryChanges changes)
    {
        ArgumentNullException.ThrowIfNull(query);
        Query = query;
        Changes = changes;
    }

    /// <summary>The query after the change.</summary>
    public KumikoQuery Query { get; }

    /// <summary>
    /// What changed. Several flags are set when changes made in one <see cref="KumikoSource.BeginUpdate"/> batch were
    /// coalesced into one notification.
    /// </summary>
    public KumikoQueryChanges Changes { get; }
}
