namespace KumikoUI.Core.Models;

/// <summary>A column filter in a <see cref="KumikoLayoutState"/> (a <see cref="FilterDescription"/>).</summary>
public sealed class KumikoFilterLayoutState
{
    /// <summary>The <see cref="FilterDescription.SelectedValues"/> (the checked values), or null for no value list.</summary>
    public List<string>? SelectedValues { get; set; }

    /// <summary>The <see cref="FilterDescription.Condition1"/>, or null.</summary>
    public KumikoFilterConditionLayoutState? Condition1 { get; set; }

    /// <summary>The <see cref="FilterDescription.Condition2"/>, or null.</summary>
    public KumikoFilterConditionLayoutState? Condition2 { get; set; }

    /// <summary>The <see cref="FilterDescription.Combination"/> of the two conditions. Default: And.</summary>
    public FilterCombination Combination { get; set; } = FilterCombination.And;

    /// <summary>
    /// The <see cref="FilterDescription.PredefinedFilterNames"/> (the checked predefined filters, by name), or null for none.
    /// The definitions are not saved; they come from the app.
    /// </summary>
    public List<string>? PredefinedFilters { get; set; }

    /// <summary>The state of <paramref name="filter"/>, or null when there is none.</summary>
    internal static KumikoFilterLayoutState? From(FilterDescription? filter)
    {
        if (filter == null) return null;
        List<string>? values = null;
        if (filter.SelectedValues != null)
        {
            values = new List<string>(filter.SelectedValues);
            values.Sort(StringComparer.Ordinal); // a set has no order; sorting keeps the JSON stable
        }
        List<string>? predefined = null;
        if (filter.PredefinedFilterNames is { Count: > 0 } names)
        {
            predefined = new List<string>(names);
            predefined.Sort(StringComparer.Ordinal);
        }
        return new KumikoFilterLayoutState
        {
            PredefinedFilters = predefined,
            SelectedValues = values,
            Condition1 = KumikoFilterConditionLayoutState.From(filter.Condition1),
            Condition2 = KumikoFilterConditionLayoutState.From(filter.Condition2),
            Combination = filter.Combination,
        };
    }

    /// <summary>
    /// True when <paramref name="a"/> and <paramref name="b"/> describe the same filter: the same checked values and
    /// predefined filters (in any order), conditions and combination. Two nulls are equal.
    /// </summary>
    internal static bool ValueEquals(KumikoFilterLayoutState? a, KumikoFilterLayoutState? b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (a is null || b is null) return false;
        if (a.Combination != b.Combination) return false;
        if (!KumikoFilterConditionLayoutState.ValueEquals(a.Condition1, b.Condition1)) return false;
        if (!KumikoFilterConditionLayoutState.ValueEquals(a.Condition2, b.Condition2)) return false;
        if (!SameNames(a.PredefinedFilters ?? new(), b.PredefinedFilters ?? new())) return false; // none is null or empty
        if (a.SelectedValues is null || b.SelectedValues is null) return a.SelectedValues is null && b.SelectedValues is null;
        return SameNames(a.SelectedValues, b.SelectedValues);
    }

    private static bool SameNames(List<string> a, List<string> b) =>
        a.Count == 0 && b.Count == 0 || new HashSet<string>(a, StringComparer.Ordinal).SetEquals(b);

    /// <summary>A new filter for <paramref name="column"/> with this state.</summary>
    internal FilterDescription ToFilterDescription(KumikoColumn column) => new(column)
    {
        SelectedValues = SelectedValues != null ? new HashSet<string>(SelectedValues) : null,
        Condition1 = Condition1?.ToFilterCondition(),
        Condition2 = Condition2?.ToFilterCondition(),
        Combination = Combination,
        PredefinedFilterNames = PredefinedFilters is { Count: > 0 } ? new HashSet<string>(PredefinedFilters, StringComparer.Ordinal) : null,
    };
}
