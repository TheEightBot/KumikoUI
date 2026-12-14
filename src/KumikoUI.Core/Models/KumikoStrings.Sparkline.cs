namespace KumikoUI.Core.Models;

/// <summary>The text of sparkline columns (#401).</summary>
public sealed partial record KumikoStrings
{
    /// <summary>
    /// The text form of a sparkline cell, for copying, exporting and announcing it: <c>{0}</c> is the number of values,
    /// <c>{1}</c> the first, <c>{2}</c> the last, <c>{3}</c> the lowest and <c>{4}</c> the highest. Default:
    /// "{0} values, first {1}, last {2}, low {3}, high {4}".
    /// </summary>
    public string SparklineDescription { get; init; } = "{0} values, first {1}, last {2}, low {3}, high {4}";
}
