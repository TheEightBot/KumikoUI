namespace KumikoUI.Core.Models;

/// <summary>
/// Built-in aggregate function types for summary calculations.
/// </summary>
public enum SummaryType
{
    /// <summary>Sum of numeric values.</summary>
    Sum = 0,
    /// <summary>Average of numeric values.</summary>
    Average = 1,
    /// <summary>Count of items.</summary>
    Count = 2,
    /// <summary>Minimum value.</summary>
    Min = 3,
    /// <summary>Maximum value.</summary>
    Max = 4,
    /// <summary>Custom aggregate using a user-supplied function.</summary>
    Custom = 5,
    /// <summary>
    /// Sample standard deviation (divides by n - 1) of the numeric values. Empty until at least two numbers are
    /// present. The result is a <see cref="double"/>; <see cref="decimal"/> values are converted to <see cref="double"/>.
    /// </summary>
    StdDev = 6,
    /// <summary>
    /// Population standard deviation (divides by n) of the numeric values. Empty when there are no numbers. The
    /// result is a <see cref="double"/>.
    /// </summary>
    StdDevPop = 7,
    /// <summary>
    /// Sample variance (divides by n - 1) of the numeric values. Empty until at least two numbers are present. The
    /// result is a <see cref="double"/>.
    /// </summary>
    Var = 8,
    /// <summary>
    /// Population variance (divides by n) of the numeric values. Empty when there are no numbers. The result is a
    /// <see cref="double"/>.
    /// </summary>
    VarPop = 9,
    /// <summary>
    /// Number of distinct non-null values (any type, not only numbers). Text is compared with the same rules the
    /// source uses for grouping, so values that differ only by case count once when the source ignores case. The
    /// result is an <see cref="int"/>.
    /// </summary>
    DistinctCount = 10
}
