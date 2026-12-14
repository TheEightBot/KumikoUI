using System.Diagnostics.CodeAnalysis;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Accessibility;

/// <summary>
/// One element of a <see cref="KumikoSemanticTree"/> as it is now: what it is, what it is called, where it is, its state and
/// what it can do. A node is a value produced on demand; hold on to its <see cref="Id"/>, not to the node.
/// </summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public readonly struct KumikoSemanticNode
{
    /// <summary>Creates a node without a table position.</summary>
    public KumikoSemanticNode()
    {
        RowIndex = -1;
        ColumnIndex = -1;
        RowSpan = 1;
        ColumnSpan = 1;
    }

    /// <summary>The stable identity of the element.</summary>
    public KumikoSemanticId Id { get; init; }

    /// <summary>The parent element; empty for the root.</summary>
    public KumikoSemanticId Parent { get; init; }

    /// <summary>What the element is.</summary>
    public KumikoSemanticRole Role { get; init; }

    /// <summary>The name a screen reader speaks, or null when the platform derives it (a cell is named by its column header).</summary>
    public string? Name { get; init; }

    /// <summary>The value as text.</summary>
    public string? Value { get; init; }

    /// <summary>Extra text, such as a hint or a validation message.</summary>
    public string? Description { get; init; }

    /// <summary>A localized name for the role, set only when the role alone is too generic ("summary row").</summary>
    public string? RoleDescription { get; init; }

    /// <summary>The visible part of the element, in device-independent pixels from the control's top-left corner. Empty while <see cref="KumikoSemanticStates.Offscreen"/>.</summary>
    public KumikoRect Bounds { get; init; }

    /// <summary>The element's states.</summary>
    public KumikoSemanticStates States { get; init; }

    /// <summary>The actions <see cref="KumikoSemanticTree.Perform"/> accepts for the element now.</summary>
    public KumikoSemanticActions Actions { get; init; }

    /// <summary>The 0-based row in the nearest table, header rows included, or -1.</summary>
    public int RowIndex { get; init; }

    /// <summary>The 0-based column in the nearest table, in on-screen order, or -1.</summary>
    public int ColumnIndex { get; init; }

    /// <summary>How many rows the element covers.</summary>
    public int RowSpan { get; init; }

    /// <summary>How many columns the element covers.</summary>
    public int ColumnSpan { get; init; }

    /// <summary>The 1-based level in a hierarchy or of a heading; 0 when there is none.</summary>
    public int Level { get; init; }

    /// <summary>The 1-based position among the siblings of the same level; 0 when unknown.</summary>
    public int PositionInSet { get; init; }

    /// <summary>How many siblings the level has; 0 when unknown.</summary>
    public int SetSize { get; init; }

    /// <summary>How many items the element stands for, such as the items of a group.</summary>
    public int ItemCount { get; init; }

    /// <summary>The direction a column or group is sorted in.</summary>
    public KumikoSortDirection SortDirection { get; init; }

    /// <summary>The 1-based position in a multi-column sort; 0 when not sorted or sorted alone.</summary>
    public int SortOrder { get; init; }

    /// <summary>The numeric range of a splitter, spin button or progress value.</summary>
    public KumikoSemanticRange Range { get; init; }

    /// <summary>The orientation of a splitter, a tab strip or a toolbar.</summary>
    public KumikoOrientation Orientation { get; init; }

    /// <summary>The element this one controls (a tab's panel).</summary>
    public KumikoSemanticId Controls { get; init; }

    /// <summary>The element that names this one.</summary>
    public KumikoSemanticId LabeledBy { get; init; }

    /// <summary>An equivalent element that is easier to read (a chart's data table).</summary>
    public KumikoSemanticId Alternative { get; init; }
}

/// <summary>A numeric value with its limits.</summary>
/// <param name="Minimum">The smallest value.</param>
/// <param name="Maximum">The largest value.</param>
/// <param name="Value">The value now.</param>
/// <param name="SmallChange">How far one step moves it.</param>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public readonly record struct KumikoSemanticRange(double Minimum, double Maximum, double Value, double SmallChange);

/// <summary>The direction an element runs in.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public enum KumikoOrientation
{
    /// <summary>No orientation.</summary>
    None,

    /// <summary>Left to right.</summary>
    Horizontal,

    /// <summary>Top to bottom.</summary>
    Vertical,
}
