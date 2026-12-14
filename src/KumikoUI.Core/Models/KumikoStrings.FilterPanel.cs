namespace KumikoUI.Core.Models;

// The filter panel and the filter summary (#374).
public sealed partial record KumikoStrings
{
    /// <summary>
    /// The button of the filter panel that removes every filter. Default: "Clear all".
    /// </summary>
    public string FilterPanelClearAll { get; init; } = "Clear all";

    /// <summary>
    /// What the filter panel says while nothing is filtered (<see cref="KumikoFilterPanelVisibility.Always"/>). Default: "No filters".
    /// </summary>
    public string FilterPanelNoFilters { get; init; } = "No filters";

    /// <summary>
    /// What the filter summary says for a filter predicate (<see cref="KumikoSource.SetFilter"/>), which has no description. Default: "Custom filter".
    /// </summary>
    public string FilterPanelCustomFilter { get; init; } = "Custom filter";

    /// <summary>
    /// A search that hides rows, in the filter summary. <c>{0}</c> is the search text. Default: "Search: {0}".
    /// </summary>
    public string FilterPanelSearch { get; init; } = "Search: {0}";

    /// <summary>
    /// A value list in the filter summary. <c>{0}</c> is the column and <c>{1}</c> the values, separated by commas. Default: "{0} is {1}".
    /// </summary>
    public string FilterPanelValueList { get; init; } = "{0} is {1}";

    /// <summary>
    /// A <see cref="TextFilterOperator.Contains"/> condition in the filter summary. <c>{0}</c> is the column and <c>{1}</c> the value. Default: "{0} contains {1}".
    /// </summary>
    public string FilterPanelContains { get; init; } = "{0} contains {1}";

    /// <summary>
    /// A <see cref="TextFilterOperator.NotContains"/> condition in the filter summary. <c>{0}</c> is the column and <c>{1}</c> the value. Default: "{0} does not contain {1}".
    /// </summary>
    public string FilterPanelNotContains { get; init; } = "{0} does not contain {1}";

    /// <summary>
    /// A <see cref="TextFilterOperator.StartsWith"/> condition in the filter summary. <c>{0}</c> is the column and <c>{1}</c> the value. Default: "{0} begins with {1}".
    /// </summary>
    public string FilterPanelStartsWith { get; init; } = "{0} begins with {1}";

    /// <summary>
    /// A <see cref="TextFilterOperator.EndsWith"/> condition in the filter summary. <c>{0}</c> is the column and <c>{1}</c> the value. Default: "{0} ends with {1}".
    /// </summary>
    public string FilterPanelEndsWith { get; init; } = "{0} ends with {1}";

    /// <summary>
    /// A <see cref="TextFilterOperator.Empty"/> condition in the filter summary. <c>{0}</c> is the column. Default: "{0} is empty".
    /// </summary>
    public string FilterPanelEmpty { get; init; } = "{0} is empty";

    /// <summary>
    /// A <see cref="TextFilterOperator.NotEmpty"/> condition in the filter summary. <c>{0}</c> is the column. Default: "{0} is not empty".
    /// </summary>
    public string FilterPanelNotEmpty { get; init; } = "{0} is not empty";

    /// <summary>
    /// Joins two parts of the filter summary that must both pass. <c>{0}</c> is what comes first. Default: "{0} and {1}".
    /// </summary>
    public string FilterPanelAnd { get; init; } = "{0} and {1}";

    /// <summary>
    /// Joins two parts of the filter summary of which one must pass. <c>{0}</c> is what comes first. Default: "{0} or {1}".
    /// </summary>
    public string FilterPanelOr { get; init; } = "{0} or {1}";

    /// <summary>
    /// A negated part of a filter expression in the filter summary. <c>{0}</c> is the part. Default: "not ({0})".
    /// </summary>
    public string FilterPanelNot { get; init; } = "not ({0})";

    /// <summary>
    /// The announcement after the filter panel cleared every filter. Default: "All filters cleared".
    /// </summary>
    public string AnnounceFiltersCleared { get; init; } = "All filters cleared";
}
