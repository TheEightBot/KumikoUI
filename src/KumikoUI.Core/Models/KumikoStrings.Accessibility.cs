namespace KumikoUI.Core.Models;

/// <summary>The texts of the accessibility tree (#456): states, values, actions and role names a screen reader speaks.</summary>
public sealed partial record KumikoStrings
{
    /// <summary>The accessible text of a group header row. {0}: the column header, {1}: the group value, {2}: the number of items in the group. Default: "{0}: {1}, {2} items".</summary>
    public string AccessibleGroupHeader { get; init; } = "{0}: {1}, {2} items";

    /// <summary>The accessible value of a progress bar cell. {0}: the percentage, formatted without the sign. Default: "{0}%".</summary>
    public string AccessibleProgress { get; init; } = "{0}%";

    /// <summary>The state of an expanded group or row, where the platform has no property for it. Default: "expanded".</summary>
    public string AccessibleExpanded { get; init; } = "expanded";

    /// <summary>The state of a collapsed group or row, where the platform has no property for it. Default: "collapsed".</summary>
    public string AccessibleCollapsed { get; init; } = "collapsed";

    /// <summary>The state of a column sorted in ascending order. Default: "sorted ascending".</summary>
    public string AccessibleSortedAscending { get; init; } = "sorted ascending";

    /// <summary>The state of a column sorted in descending order. Default: "sorted descending".</summary>
    public string AccessibleSortedDescending { get; init; } = "sorted descending";

    /// <summary>The state of a column whose filter is on. Default: "filtered".</summary>
    public string AccessibleFiltered { get; init; } = "filtered";

    /// <summary>The state of a cell whose value was refused. Default: "invalid entry".</summary>
    public string AccessibleInvalid { get; init; } = "invalid entry";

    /// <summary>The state of a selected row, where the platform has no property for it. Default: "selected".</summary>
    public string AccessibleSelected { get; init; } = "selected";

    /// <summary>The depth of a row in a hierarchy. {0}: the level, from 1. Default: "level {0}".</summary>
    public string AccessibleLevel { get; init; } = "level {0}";

    /// <summary>The place of an element among its siblings. {0}: the position, from 1, {1}: how many there are. Default: "{0} of {1}".</summary>
    public string AccessiblePosition { get; init; } = "{0} of {1}";

    /// <summary>The label of the action that sorts by a column. Default: "Sort".</summary>
    public string AccessibleActionSort { get; init; } = "Sort";

    /// <summary>The label of the action that opens a column's filter. Default: "Filter".</summary>
    public string AccessibleActionFilter { get; init; } = "Filter";

    /// <summary>The label of the action that edits a cell. Default: "Edit".</summary>
    public string AccessibleActionEdit { get; init; } = "Edit";

    /// <summary>The label of the action that expands a group or row. Default: "Expand".</summary>
    public string AccessibleActionExpand { get; init; } = "Expand";

    /// <summary>The label of the action that collapses a group or row. Default: "Collapse".</summary>
    public string AccessibleActionCollapse { get; init; } = "Collapse";

    /// <summary>The label of the action that moves a column one place to the left. Default: "Move left".</summary>
    public string AccessibleActionMoveLeft { get; init; } = "Move left";

    /// <summary>The label of the action that moves a column one place to the right. Default: "Move right".</summary>
    public string AccessibleActionMoveRight { get; init; } = "Move right";

    /// <summary>The label of the action that moves a row one place up. Default: "Move up".</summary>
    public string AccessibleActionMoveUp { get; init; } = "Move up";

    /// <summary>The label of the action that moves a row one place down. Default: "Move down".</summary>
    public string AccessibleActionMoveDown { get; init; } = "Move down";

    /// <summary>The label of the action that removes a column from the grouping. Default: "Remove grouping".</summary>
    public string AccessibleActionRemoveGroup { get; init; } = "Remove grouping";

    /// <summary>The label of the action that makes a column wider. Default: "Make wider".</summary>
    public string AccessibleActionWiden { get; init; } = "Make wider";

    /// <summary>The label of the action that makes a column narrower. Default: "Make narrower".</summary>
    public string AccessibleActionNarrow { get; init; } = "Make narrower";

    /// <summary>The label of the action that opens an element's menu. Default: "Open menu".</summary>
    public string AccessibleActionMenu { get; init; } = "Open menu";

    /// <summary>Spoken after a screen reader scrolled the rows by a page. {0}: the first row shown, {1}: the last row shown, {2}: the number of rows. Default: "Rows {0} to {1} of {2}".</summary>
    public string AccessibleScrollStatus { get; init; } = "Rows {0} to {1} of {2}";

    /// <summary>The hint of a cell that can be edited. Default: "Double-tap to edit.".</summary>
    public string AccessibleEditHint { get; init; } = "Double-tap to edit.";

    /// <summary>The localized control type of a cell for UI Automation. Default: "cell".</summary>
    public string AccessibleCellRoleName { get; init; } = "cell";

    /// <summary>The role of a summary row. Default: "summary row".</summary>
    public string AccessibleSummaryRow { get; init; } = "summary row";

    /// <summary>The name of the panel that lists the grouped columns. Default: "Grouped columns".</summary>
    public string AccessibleGroupPanel { get; init; } = "Grouped columns";

    /// <summary>The name of the search panel's button for the previous match. Default: "Previous match".</summary>
    public string AccessibleSearchPrevious { get; init; } = "Previous match";

    /// <summary>The name of the search panel's button for the next match. Default: "Next match".</summary>
    public string AccessibleSearchNext { get; init; } = "Next match";
}
