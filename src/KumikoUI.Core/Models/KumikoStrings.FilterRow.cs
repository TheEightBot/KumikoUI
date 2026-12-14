namespace KumikoUI.Core.Models;

// The filter row (#343).
public sealed partial record KumikoStrings
{
    /// <summary>The placeholder in a filter row cell without a filter. Default: "Filter...".</summary>
    public string FilterRowPlaceholder { get; init; } = "Filter...";

    /// <summary>
    /// What a filter row cell shows for a value list with more or fewer than one value, set in the filter popup or from
    /// code. <c>{0}</c> is the number of values. Default: "{0} values".
    /// </summary>
    public string FilterRowValueCount { get; init; } = "{0} values";

    /// <summary>
    /// What a filter row cell shows for a filter it cannot edit (two conditions, or a predefined filter). Default:
    /// "Custom filter".
    /// </summary>
    public string FilterRowCustomFilter { get; init; } = "Custom filter";

    /// <summary>The name of the filter row's operator menu, announced when it opens. <c>{0}</c> is the column header. Default: "{0} filter operator".</summary>
    public string FilterRowOperatorMenuName { get; init; } = "{0} filter operator";

    /// <summary>
    /// The announcement when the keyboard moves to a filter row cell. <c>{0}</c> is the column header and <c>{1}</c> the
    /// filter, or <see cref="AnnounceEmptyValue"/>. Default: "{0} filter: {1}".
    /// </summary>
    public string AnnounceFilterRowCell { get; init; } = "{0} filter: {1}";

    /// <summary>
    /// The announcement after the filter row filtered a column. <c>{0}</c> is the column header, <c>{1}</c> the filter
    /// and <c>{2}</c> the number of rows left. Default: "{0} filtered by {1}, {2} rows".
    /// </summary>
    public string AnnounceFilterApplied { get; init; } = "{0} filtered by {1}, {2} rows";

    /// <summary>
    /// The announcement after the filter row removed a column's filter. <c>{0}</c> is the column header and <c>{1}</c>
    /// the number of rows. Default: "Filter removed from {0}, {1} rows".
    /// </summary>
    public string AnnounceFilterRemoved { get; init; } = "Filter removed from {0}, {1} rows";
}
