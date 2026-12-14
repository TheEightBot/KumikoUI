namespace KumikoUI.Core.Models;

/// <summary>The texts of rows that are loaded on demand (#360).</summary>
public sealed partial record KumikoStrings
{
    /// <summary>What a screen reader hears for a cell whose row is still being loaded. Default: "Loading".</summary>
    public string RowLoading { get; init; } = "Loading";

    /// <summary>The note below a filter's value list while it holds the values of the loaded rows only. Default: "Showing values of loaded rows".</summary>
    public string FilterLoadedValuesOnly { get; init; } = "Showing values of loaded rows";

    /// <summary>
    /// The note below a filter popup's value list when the server has more values than it returned
    /// (<see cref="Data.KumikoDistinctValuesResult.IsTruncated"/>). Default: "Not all values are listed".
    /// </summary>
    public string FilterValuesTruncated { get; init; } = "Not all values are listed";
}
