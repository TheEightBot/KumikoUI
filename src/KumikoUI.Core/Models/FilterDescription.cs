namespace KumikoUI.Core.Models;

/// <summary>
/// Complete filter description for a column.
/// Supports both a value list (Excel-style checkboxes) and
/// condition-based filtering (operator + value).
/// </summary>
public sealed class FilterDescription
{
    /// <summary>The column this filter applies to.</summary>
    public KumikoColumn Column { get; }

    /// <summary>
    /// When non-null, items are filtered to only show rows whose value
    /// (as display text) is in this set. This is the Excel-style checkbox filter.
    /// Null means "no value-list filter" (show all).
    /// </summary>
    public HashSet<string>? SelectedValues { get; set; }

    /// <summary>
    /// Advanced condition-based filter. Null means no condition filter.
    /// </summary>
    public FilterCondition? Condition1 { get; set; }

    /// <summary>
    /// Second condition for compound filters. Null means single condition.
    /// </summary>
    public FilterCondition? Condition2 { get; set; }

    /// <summary>
    /// How to combine Condition1 and Condition2.
    /// </summary>
    public FilterCombination Combination { get; set; } = FilterCombination.And;

    /// <summary>
    /// The checked predefined filters of the column (<see cref="KumikoColumn.PredefinedFilters"/>), by
    /// <see cref="KumikoPredefinedFilter.Name"/>. A row passes when any of them passes (or when none of the names is
    /// one the column defines) and the value list and the conditions pass too. Null or empty: none checked. Names the
    /// column does not define are ignored. The comparison is ordinal.
    /// </summary>
    public ISet<string>? PredefinedFilterNames { get; set; }

    /// <summary>
    /// Whether this filter has any active criteria: a value list, a condition, or a checked predefined filter that the
    /// column defines.
    /// </summary>
    public bool IsActive =>
        SelectedValues != null || Condition1 != null || HasPredefined;

    /// <summary>Whether a checked name is one of the column's predefined filters.</summary>
    private bool HasPredefined
    {
        get
        {
            if (PredefinedFilterNames is not { Count: > 0 } names || Column.PredefinedFiltersOrNull is not { } defined)
                return false;
            foreach (var filter in defined)
                if (names.Contains(filter.Name)) return true;
            return false;
        }
    }

    /// <summary>Creates an empty filter (no criteria) for a column.</summary>
    /// <param name="column">Column the filter applies to.</param>
    public FilterDescription(KumikoColumn column)
    {
        Column = column;
    }

    /// <summary>
    /// Evaluate this filter against a cell value and its display text, with the current culture and
    /// case-insensitive text rules (<see cref="KumikoComparer.Default"/>), or the column's <see cref="KumikoColumn.FilterCompareOptions"/>.
    /// </summary>
    public bool Evaluate(object? cellValue, string displayText) =>
        EvaluateWith(cellValue, displayText, Column.ResolveFilterComparer(KumikoComparer.Default));

    private bool EvaluateWith(object? cellValue, string displayText, KumikoComparer comparer) =>
        Evaluate(cellValue, displayText, SelectedValues is { } selected
            ? new HashSet<string>(selected, comparer.TextComparer)
            : null, comparer);

    /// <summary>
    /// A copy whose conditions are copies too, for a view build on a worker (#254): later changes to this
    /// filter's conditions do not reach a build that is running.
    /// </summary>
    internal FilterDescription CloneForBuild() => new(Column)
    {
        SelectedValues = SelectedValues,
        Condition1 = Condition1?.Clone(),
        Condition2 = Condition2?.Clone(),
        Combination = Combination,
        PredefinedFilterNames = PredefinedFilterNames,
        _predefinedSnapshot = SnapshotPredefined(),
    };

    // The checked predefined filters as of the copy; null on a live description, which reads the column.
    private PredefinedFilterSpec[]? _predefinedSnapshot;

    /// <summary>The checked predefined filters the column defines, copied (conditions cloned, predicates by reference).</summary>
    private PredefinedFilterSpec[] SnapshotPredefined()
    {
        List<PredefinedFilterSpec>? checkedFilters = null;
        if (PredefinedFilterNames is { Count: > 0 } names && Column.PredefinedFiltersOrNull is { } defined)
            foreach (var filter in defined)
                if (names.Contains(filter.Name))
                    (checkedFilters ??= new()).Add(PredefinedFilterSpec.From(filter));
        return checkedFilters?.ToArray() ?? Array.Empty<PredefinedFilterSpec>();
    }

    /// <summary>
    /// Whether the checked predefined filters let a cell value through: any checked one that passes, or true when none
    /// the column defines is checked.
    /// </summary>
    private bool PassesPredefined(object? cellValue, KumikoComparer comparer)
    {
        if (_predefinedSnapshot is { } snapshot)
        {
            if (snapshot.Length == 0) return true;
            foreach (var spec in snapshot)
                if (PredefinedFilterSpec.Passes(spec.Condition, spec.Predicate, cellValue, Column.ColumnType, comparer))
                    return true;
            return false;
        }

        if (PredefinedFilterNames is not { Count: > 0 } names || Column.PredefinedFiltersOrNull is not { } defined)
            return true;
        bool any = false;
        foreach (var filter in defined)
        {
            if (!names.Contains(filter.Name)) continue;
            any = true;
            if (filter.Passes(cellValue, Column.ColumnType, comparer)) return true;
        }
        return !any;
    }

    /// <summary>
    /// Evaluate with a source's text rules: <paramref name="values"/> is <see cref="SelectedValues"/> as a set
    /// using <paramref name="comparer"/>'s text equality.
    /// </summary>
    internal bool Evaluate(object? cellValue, string displayText, ISet<string>? values, KumikoComparer comparer)
    {
        // Value list filter (Excel-style checkboxes)
        if (values != null && !values.Contains(displayText))
            return false;

        // Predefined filters: any checked one
        if (!PassesPredefined(cellValue, comparer))
            return false;

        // Condition filter
        if (Condition1 != null)
        {
            bool result1 = Condition1.Evaluate(cellValue, Column.ColumnType, comparer);

            if (Condition2 != null)
            {
                bool result2 = Condition2.Evaluate(cellValue, Column.ColumnType, comparer);
                bool combined = Combination == FilterCombination.And
                    ? result1 && result2
                    : result1 || result2;
                if (!combined) return false;
            }
            else
            {
                if (!result1) return false;
            }
        }

        return true;
    }
}
