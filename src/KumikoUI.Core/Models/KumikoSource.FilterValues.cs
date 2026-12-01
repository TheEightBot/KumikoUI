namespace KumikoUI.Core.Models;

public partial class KumikoSource
{
    /// <summary>
    /// Raised once each time a column's filter popup builds its value list, after the column's distinct display
    /// values are loaded (<see cref="GetUniqueColumnValues"/>) and before the list is sorted and shown. A handler
    /// can add, remove, reorder and relabel the entries (<see cref="KumikoFilterValuesLoadingEventArgs.Values"/>);
    /// without a handler the list is the distinct values, sorted. It never runs while the grid draws.
    /// </summary>
    public event EventHandler<KumikoFilterValuesLoadingEventArgs>? FilterValuesLoading;

    /// <summary>
    /// Builds the value list of a column's filter popup: the distinct display values (<see cref="GetUniqueColumnValues"/>)
    /// as <see cref="KumikoFilterValue"/>s (the blank value is labeled with <see cref="KumikoStrings.FilterBlanks"/>),
    /// handed to <see cref="FilterValuesLoading"/>, then sorted by display text under the source's culture unless a handler
    /// set <see cref="KumikoFilterValuesLoadingEventArgs.KeepOrder"/>. Without a handler this is today's list.
    /// </summary>
    /// <param name="column">The column the filter popup is for.</param>
    /// <returns>The entries the popup shows, in order.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="column"/> is null.</exception>
    public IReadOnlyList<KumikoFilterValue> GetFilterValues(KumikoColumn column)
    {
        ArgumentNullException.ThrowIfNull(column);
        var unique = GetUniqueColumnValues(column); // already sorted by value
        var values = new List<KumikoFilterValue>(unique.Count);
        foreach (var v in unique)
            values.Add(new KumikoFilterValue(v, v.Length == 0 ? _strings.FilterBlanks : v));

        var handler = FilterValuesLoading;
        if (handler == null) return values;

        var args = new KumikoFilterValuesLoadingEventArgs(column, values);
        handler(this, args);
        if (args.KeepOrder) return values;

        // The blank entry first, as without a handler; a stable sort keeps equal texts in the handler's order.
        var comparer = _comparer;
        return values
            .OrderBy(static v => v.Value.Length == 0 ? 0 : 1)
            .ThenBy(static v => v.DisplayText, Comparer<string>.Create(comparer.CompareText))
            .ToList();
    }
}
