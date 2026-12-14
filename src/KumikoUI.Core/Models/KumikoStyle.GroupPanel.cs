namespace KumikoUI.Core.Models;

/// <summary>The grouping panel above the header, shown while the grid is grouped or always (#347).</summary>
public sealed partial class KumikoStyle
{
    /// <summary>
    /// Whether the grouping panel is always shown, so the user can drag a column header to it to group the rows. While
    /// nothing is grouped it shows a hint (<see cref="KumikoStrings.GroupPanelHint"/>). When off, the panel is shown
    /// only while the grid is grouped, and headers cannot be dropped on it. Not shown over
    /// rows that cannot be grouped: a hierarchy, or a <see cref="KumikoSource.VirtualSource"/>. Default: false.
    /// </summary>
    public bool ShowGroupPanel { get; set => Set(ref field, value); }
}
