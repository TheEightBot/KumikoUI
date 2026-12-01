namespace KumikoUI.Core.Models;

/// <summary>
/// A named filter an app defines for a column (<see cref="KumikoColumn.PredefinedFilters"/>), shown as a toggle in the
/// column's filter popup: "Overdue", "This week", "Over 100K". A row passes the column filter when any checked
/// predefined filter passes; the value list and the conditions must pass too.
/// </summary>
/// <remarks>
/// <para>
/// A filter with a <see cref="Condition"/> and a <see cref="Predicate"/> needs both to pass; a filter with neither
/// passes every row. The condition reads the cell value like a condition set in the popup does, with the source's
/// culture, so a number typed in XAML as text works for a numeric column.
/// </para>
/// <para>
/// A checked filter is saved by <see cref="Name"/> in a <see cref="KumikoLayoutState"/>; the definitions belong to the
/// app. A name that no filter of the column has any more is ignored.
/// </para>
/// </remarks>
public sealed class KumikoPredefinedFilter
{
    /// <summary>
    /// A stable identifier, unique within the column. It is what <see cref="FilterDescription.PredefinedFilterNames"/>
    /// and a saved layout hold, so keep it when the <see cref="Text"/> changes. Names compare ordinally.
    /// </summary>
    public string Name { get; set; } = "";

    /// <summary>The label the filter popup shows. It is an app label, so the grid does not localize it.</summary>
    public string Text { get; set; } = "";

    /// <summary>
    /// A declarative test on the cell value (set it in XAML). The grid copies it for a background build. Null: none.
    /// </summary>
    public FilterCondition? Condition { get; set; }

    /// <summary>
    /// A test on the cell value, as the column reads it (not its display text). It may run on a worker thread during a
    /// background build, so it must only read: no UI, no changing the data. Null: none.
    /// </summary>
    public Func<object?, bool>? Predicate { get; set; }

    /// <summary>Whether a cell value passes this filter with a source's text rules.</summary>
    internal bool Passes(object? cellValue, KumikoColumnType columnType, KumikoComparer comparer) =>
        PredefinedFilterSpec.Passes(Condition, Predicate, cellValue, columnType, comparer);
}

/// <summary>
/// A predefined filter as a view build reads it: the condition copied and the predicate by reference, so a build on a
/// worker never reads the live <see cref="KumikoPredefinedFilter"/>.
/// </summary>
internal readonly record struct PredefinedFilterSpec(FilterCondition? Condition, Func<object?, bool>? Predicate)
{
    /// <summary>A snapshot of <paramref name="filter"/>.</summary>
    public static PredefinedFilterSpec From(KumikoPredefinedFilter filter) => new(filter.Condition?.Clone(), filter.Predicate);

    /// <summary>Whether a cell value passes: the condition and the predicate, each when present.</summary>
    public static bool Passes(FilterCondition? condition, Func<object?, bool>? predicate, object? cellValue,
        KumikoColumnType columnType, KumikoComparer comparer) =>
        (condition == null || condition.Evaluate(cellValue, columnType, comparer))
        && (predicate == null || predicate(cellValue));
}
