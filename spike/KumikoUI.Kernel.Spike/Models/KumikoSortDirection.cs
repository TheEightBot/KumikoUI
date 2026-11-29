namespace KumikoUI.Core.Models;

/// <summary>
/// Sort direction used by columns and the data source.
/// </summary>
/// <remarks>
/// Spike (#457): moved from KumikoUI.Core, which forwards it here with <c>[TypeForwardedTo]</c>. The namespace
/// is unchanged; only the defining assembly differs.
/// </remarks>
public enum KumikoSortDirection
{
    /// <summary>No sorting applied.</summary>
    None,
    /// <summary>Sorted in ascending order (A–Z, 0–9).</summary>
    Ascending,
    /// <summary>Sorted in descending order (Z–A, 9–0).</summary>
    Descending
}
