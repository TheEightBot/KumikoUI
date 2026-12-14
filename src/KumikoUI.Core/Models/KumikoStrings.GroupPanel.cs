namespace KumikoUI.Core.Models;

// Texts of grouping by the user (#347).
public sealed partial record KumikoStrings
{
    /// <summary>
    /// The hint in the grouping panel while nothing is grouped (<see cref="KumikoStyle.ShowGroupPanel"/>). Default:
    /// "Drag a column header here to group by it".
    /// </summary>
    public string GroupPanelHint { get; init; } = "Drag a column header here to group by it";

    /// <summary>
    /// The announcement after the user grouped by a column. <c>{0}</c> is the column, <c>{1}</c> the level, counted
    /// from 1. Default: "Grouped by {0}, level {1}".
    /// </summary>
    public string AnnounceGroupedBy { get; init; } = "Grouped by {0}, level {1}";

    /// <summary>
    /// The announcement after the user removed a grouping level. <c>{0}</c> is the column. Default:
    /// "Grouping by {0} removed".
    /// </summary>
    public string AnnounceGroupRemoved { get; init; } = "Grouping by {0} removed";
}
