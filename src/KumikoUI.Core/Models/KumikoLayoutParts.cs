namespace KumikoUI.Core.Models;

/// <summary>
/// The parts of a grid's state a <see cref="KumikoLayoutState"/> can hold. <see cref="KumikoLayoutCaptureOptions.Parts"/>
/// picks the parts to save and the parts to put back.
/// </summary>
[Flags]
public enum KumikoLayoutParts
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>
    /// Column order, width, visibility and freeze mode, the sort and the column filters
    /// (<see cref="KumikoLayoutState.Columns"/>).
    /// </summary>
    Columns = 1,

    /// <summary>The grouping levels (<see cref="KumikoLayoutState.Groups"/>).</summary>
    Grouping = 2,

    /// <summary>
    /// Which groups are expanded or collapsed (<see cref="KumikoLayoutState.ExpandedGroups"/> and
    /// <see cref="KumikoLayoutState.DefaultGroupExpanded"/>). In a tree grid, which nodes are, by item key
    /// (<c>KumikoLayoutState.NodeExpansion</c>); that needs <see cref="KumikoLayoutCaptureOptions.ItemKeySelector"/>.
    /// </summary>
    GroupExpansion = 4,

    /// <summary>
    /// The selected items and the current cell, by item key (<see cref="KumikoLayoutState.Selection"/>). Needs
    /// <see cref="KumikoLayoutCaptureOptions.ItemKeySelector"/>.
    /// </summary>
    Selection = 8,

    /// <summary>The scroll offsets and the first visible item (<see cref="KumikoLayoutState.Scroll"/>).</summary>
    Scroll = 16,

    /// <summary>
    /// The table and group summary rows (<see cref="KumikoLayoutState.TableSummaryRows"/> and
    /// <see cref="KumikoLayoutState.GroupSummaryRows"/>).
    /// </summary>
    Summaries = 32,

    /// <summary>What a layout held before version 2: <see cref="Columns"/> and <see cref="Grouping"/>.</summary>
    Default = Columns | Grouping,

    /// <summary>Every part.</summary>
    All = Columns | Grouping | GroupExpansion | Selection | Scroll | Summaries,
}
