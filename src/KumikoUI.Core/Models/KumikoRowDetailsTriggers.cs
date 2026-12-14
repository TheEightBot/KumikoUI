namespace KumikoUI.Core.Models;

/// <summary>What the user can do to open or close a row's details (<see cref="KumikoRowDetails.Triggers"/>).</summary>
[Flags]
public enum KumikoRowDetailsTriggers
{
    /// <summary>Only code opens details (<see cref="KumikoRowDetails.SetExpanded"/>); the keys do nothing either.</summary>
    None = 0,

    /// <summary>
    /// The chevron of a <see cref="KumikoRowDetailsColumn"/>, Enter or Space on it, and Alt+Down and Alt+Up on any cell
    /// of the row.
    /// </summary>
    Toggle = 1,

    /// <summary>
    /// A tap on a cell of a row that is already selected, or of any row when nothing can be selected
    /// (<see cref="KumikoSelectionMode.None"/>). The first tap on a row only selects it. A tap that presses a control in
    /// the cell, toggles a check box or opens an editor does not count.
    /// </summary>
    RowTap = 2,

    /// <summary>
    /// The selected rows show their details: selecting a row opens it, deselecting closes it. The selection decides, so
    /// a row opened another way closes when it is deselected.
    /// </summary>
    Selection = 4
}
