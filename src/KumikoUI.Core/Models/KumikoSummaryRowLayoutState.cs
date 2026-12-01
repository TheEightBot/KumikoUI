namespace KumikoUI.Core.Models;

/// <summary>A table or group summary row of a <see cref="KumikoLayoutState"/> (a <see cref="TableSummaryRow"/> or a <see cref="GroupSummaryRow"/>).</summary>
public sealed class KumikoSummaryRowLayoutState
{
    /// <summary>The row's <c>Name</c>.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The <see cref="TableSummaryRow.Position"/> of a table summary row; null for a group summary row.</summary>
    public SummaryPosition? Position { get; set; }

    /// <summary>The <see cref="GroupSummaryRow.Levels"/> of a group summary row; null for a table summary row.</summary>
    public GroupSummaryLevels? Levels { get; set; }

    /// <summary>The row's <c>Title</c>, or null.</summary>
    public string? Title { get; set; }

    /// <summary>The row's aggregates.</summary>
    public List<KumikoSummaryColumnLayoutState> Columns { get; set; } = new();
}
