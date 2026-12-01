namespace KumikoUI.Core.Models;

/// <summary>
/// A set of built-in summary aggregates (#407): the ones a column offers a user to add to the editable summary row
/// (see <see cref="KumikoColumn.AllowedSummaries"/>). <see cref="SummaryType.Custom"/> has no flag, since it needs a
/// function the user cannot supply.
/// </summary>
[Flags]
public enum KumikoSummaryTypes
{
    /// <summary>No aggregate: the column offers none.</summary>
    None = 0,
    /// <summary><see cref="SummaryType.Sum"/>.</summary>
    Sum = 1,
    /// <summary><see cref="SummaryType.Average"/>.</summary>
    Average = 2,
    /// <summary><see cref="SummaryType.Count"/>.</summary>
    Count = 4,
    /// <summary><see cref="SummaryType.Min"/>.</summary>
    Min = 8,
    /// <summary><see cref="SummaryType.Max"/>.</summary>
    Max = 16,
    /// <summary><see cref="SummaryType.StdDev"/>.</summary>
    StdDev = 32,
    /// <summary><see cref="SummaryType.StdDevPop"/>.</summary>
    StdDevPop = 64,
    /// <summary><see cref="SummaryType.Var"/>.</summary>
    Var = 128,
    /// <summary><see cref="SummaryType.VarPop"/>.</summary>
    VarPop = 256,
    /// <summary><see cref="SummaryType.DistinctCount"/>.</summary>
    DistinctCount = 512,
    /// <summary>Every built-in aggregate.</summary>
    All = Sum | Average | Count | Min | Max | StdDev | StdDevPop | Var | VarPop | DistinctCount,
}

/// <summary>Conversions between <see cref="SummaryType"/> and <see cref="KumikoSummaryTypes"/>.</summary>
internal static class KumikoSummaryTypesExtensions
{
    /// <summary>The built-in types in the order a menu lists them.</summary>
    internal static readonly SummaryType[] MenuOrder =
    {
        SummaryType.Sum, SummaryType.Average, SummaryType.Count, SummaryType.Min, SummaryType.Max,
        SummaryType.StdDev, SummaryType.StdDevPop, SummaryType.Var, SummaryType.VarPop, SummaryType.DistinctCount,
    };

    /// <summary>The flag of <paramref name="type"/>; <see cref="KumikoSummaryTypes.None"/> for Custom.</summary>
    internal static KumikoSummaryTypes ToFlag(this SummaryType type) => type switch
    {
        SummaryType.Sum => KumikoSummaryTypes.Sum,
        SummaryType.Average => KumikoSummaryTypes.Average,
        SummaryType.Count => KumikoSummaryTypes.Count,
        SummaryType.Min => KumikoSummaryTypes.Min,
        SummaryType.Max => KumikoSummaryTypes.Max,
        SummaryType.StdDev => KumikoSummaryTypes.StdDev,
        SummaryType.StdDevPop => KumikoSummaryTypes.StdDevPop,
        SummaryType.Var => KumikoSummaryTypes.Var,
        SummaryType.VarPop => KumikoSummaryTypes.VarPop,
        SummaryType.DistinctCount => KumikoSummaryTypes.DistinctCount,
        _ => KumikoSummaryTypes.None,
    };
}
