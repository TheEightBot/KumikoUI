namespace KumikoUI.Core.Models;

/// <summary>The texts of row details (#341).</summary>
public sealed partial record KumikoStrings
{
    /// <summary>The announcement after a row's details opened. Default: "Details expanded".</summary>
    public string AnnounceRowDetailsExpanded { get; init; } = "Details expanded";

    /// <summary>The announcement after a row's details closed. Default: "Details collapsed".</summary>
    public string AnnounceRowDetailsCollapsed { get; init; } = "Details collapsed";

    /// <summary>The screen reader's name for the chevron of a row whose details are closed. Default: "Expand details".</summary>
    public string ExpandRowDetails { get; init; } = "Expand details";

    /// <summary>The screen reader's name for the chevron of a row whose details are open. Default: "Collapse details".</summary>
    public string CollapseRowDetails { get; init; } = "Collapse details";

    /// <summary>
    /// What the screen reader says after the size of a grid whose row details open from the keyboard. Default:
    /// "Press Alt+Down to open the details of a row".
    /// </summary>
    public string AccessibleRowDetailsHint { get; init; } = "Press Alt+Down to open the details of a row";
}
