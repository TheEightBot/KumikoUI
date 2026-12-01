namespace KumikoUI.Core.Models;

/// <summary>
/// One column filter of a <see cref="KumikoViewState"/>: the column's name and the filter, in the shape
/// <see cref="KumikoLayoutState"/> saves (<see cref="KumikoFilterLayoutState"/>). It is the column-free twin of a
/// <see cref="FilterDescription"/>, so a view model can build one without the grid's column objects.
/// </summary>
/// <remarks>
/// The grid does not watch the <see cref="Filter"/> object for changes: to change a filter, replace the entry in
/// <see cref="KumikoViewState.Filters"/> (or remove it to clear the filter).
/// </remarks>
public sealed class KumikoColumnFilterState
{
    /// <summary>Creates the filter state of one column.</summary>
    /// <param name="columnKey">
    /// The column's name: <see cref="KumikoColumn.Key"/>, else <see cref="KumikoColumn.PropertyName"/>.
    /// </param>
    /// <param name="filter">The filter.</param>
    /// <exception cref="ArgumentNullException"><paramref name="columnKey"/> or <paramref name="filter"/> is null.</exception>
    public KumikoColumnFilterState(string columnKey, KumikoFilterLayoutState filter)
    {
        ColumnKey = columnKey ?? throw new ArgumentNullException(nameof(columnKey));
        Filter = filter ?? throw new ArgumentNullException(nameof(filter));
    }

    /// <summary>
    /// The column's name: <see cref="KumikoColumn.Key"/>, else <see cref="KumikoColumn.PropertyName"/>. A name the
    /// grid has no column for is kept in the state and ignored until such a column appears.
    /// </summary>
    public string ColumnKey { get; }

    /// <summary>The filter: checked values, up to two conditions and how they combine.</summary>
    public KumikoFilterLayoutState Filter { get; }

    /// <summary>
    /// A value-list filter: the column keeps the rows whose display text is one of <paramref name="values"/> (the
    /// checked values of the filter popup).
    /// </summary>
    /// <param name="columnKey">The column's name.</param>
    /// <param name="values">The display texts to keep.</param>
    /// <returns>A new filter state.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="columnKey"/> or <paramref name="values"/> is null.</exception>
    public static KumikoColumnFilterState FromValues(string columnKey, IEnumerable<string> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var list = new List<string>(values);
        list.Sort(StringComparer.Ordinal);
        return new KumikoColumnFilterState(columnKey, new KumikoFilterLayoutState { SelectedValues = list });
    }

    /// <summary>
    /// A condition filter: the column keeps the rows that match <paramref name="condition1"/> and, when given,
    /// <paramref name="condition2"/> combined with <paramref name="combination"/>. The condition values are stored
    /// as invariant text, as a saved layout stores them.
    /// </summary>
    /// <param name="columnKey">The column's name.</param>
    /// <param name="condition1">The first condition.</param>
    /// <param name="condition2">The second condition, or null.</param>
    /// <param name="combination">How the two conditions combine. Default: And.</param>
    /// <returns>A new filter state.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="columnKey"/> or <paramref name="condition1"/> is null.</exception>
    public static KumikoColumnFilterState FromCondition(
        string columnKey,
        FilterCondition condition1,
        FilterCondition? condition2 = null,
        FilterCombination combination = FilterCombination.And)
    {
        ArgumentNullException.ThrowIfNull(condition1);
        return new KumikoColumnFilterState(columnKey, new KumikoFilterLayoutState
        {
            Condition1 = KumikoFilterConditionLayoutState.From(condition1),
            Condition2 = KumikoFilterConditionLayoutState.From(condition2),
            Combination = combination,
        });
    }
}
