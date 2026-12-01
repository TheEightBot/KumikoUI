namespace KumikoUI.Core.Models;

/// <summary>
/// One aggregate of a <see cref="KumikoSummaryRowLayoutState"/> (a <see cref="SummaryColumnDescription"/>). A custom
/// aggregate function and a custom cell renderer are code, so they are not saved.
/// </summary>
public sealed class KumikoSummaryColumnLayoutState
{
    /// <summary>The <see cref="SummaryColumnDescription.PropertyName"/>.</summary>
    public string PropertyName { get; set; } = string.Empty;

    /// <summary>The <see cref="SummaryColumnDescription.SummaryType"/>.</summary>
    public SummaryType SummaryType { get; set; } = SummaryType.Sum;

    /// <summary>The <see cref="SummaryColumnDescription.Format"/>, or null.</summary>
    public string? Format { get; set; }

    /// <summary>The <see cref="SummaryColumnDescription.Label"/>, or null.</summary>
    public string? Label { get; set; }
}
