using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Accessibility;

/// <summary>The actions a <see cref="KumikoSemanticNode"/> offers, run with <see cref="KumikoSemanticTree.Perform"/>.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
[Flags]
[SuppressMessage("Design", "CA1028:Enum Storage should be Int32",
    Justification = "Stored in the id, node and change structs, which adapters produce and copy for every realized element.")]
public enum KumikoSemanticActions : uint
{
    /// <summary>No action.</summary>
    None = 0,

    /// <summary>Do what a tap or Enter does.</summary>
    Activate = 1u << 0,

    /// <summary>Make the element the control's focus point.</summary>
    Focus = 1u << 1,

    /// <summary>Select the element and nothing else.</summary>
    Select = 1u << 2,

    /// <summary>Add the element to the selection.</summary>
    AddToSelection = 1u << 3,

    /// <summary>Remove the element from the selection.</summary>
    RemoveFromSelection = 1u << 4,

    /// <summary>Expand the element.</summary>
    Expand = 1u << 5,

    /// <summary>Collapse the element.</summary>
    Collapse = 1u << 6,

    /// <summary>Sort by the column.</summary>
    Sort = 1u << 7,

    /// <summary>Open the column's filter.</summary>
    OpenFilter = 1u << 8,

    /// <summary>Open an editor on the element.</summary>
    BeginEdit = 1u << 9,

    /// <summary>Commit the open edit.</summary>
    CommitEdit = 1u << 10,

    /// <summary>Cancel the open edit, or close a menu or dialog without a choice.</summary>
    CancelEdit = 1u << 11,

    /// <summary>Set the value from <see cref="KumikoSemanticActionArgs.Text"/> or <see cref="KumikoSemanticActionArgs.Number"/>.</summary>
    SetValue = 1u << 12,

    /// <summary>Check or uncheck the element.</summary>
    Toggle = 1u << 13,

    /// <summary>Step the value up.</summary>
    Increment = 1u << 14,

    /// <summary>Step the value down.</summary>
    Decrement = 1u << 15,

    /// <summary>Scroll until the element is visible.</summary>
    ScrollIntoView = 1u << 16,

    /// <summary>Scroll one page forward.</summary>
    ScrollForward = 1u << 17,

    /// <summary>Scroll one page back.</summary>
    ScrollBackward = 1u << 18,

    /// <summary>Move the element before its neighbor (a column left, a row up).</summary>
    MoveBackward = 1u << 19,

    /// <summary>Move the element after its neighbor (a column right, a row down).</summary>
    MoveForward = 1u << 20,

    /// <summary>Remove the element.</summary>
    Remove = 1u << 21,

    /// <summary>Make the element larger by one step (a column wider).</summary>
    Grow = 1u << 22,

    /// <summary>Make the element smaller by one step (a column narrower).</summary>
    Shrink = 1u << 23,

    /// <summary>Open the element's context menu.</summary>
    ShowMenu = 1u << 24,

    /// <summary>Run the custom action in <see cref="KumikoSemanticActionArgs.CustomId"/> (see <see cref="KumikoSemanticTree.GetCustomActions"/>).</summary>
    Custom = 1u << 25,
}

/// <summary>The arguments of <see cref="KumikoSemanticTree.Perform"/>.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public readonly struct KumikoSemanticActionArgs
{
    /// <summary>The text for <see cref="KumikoSemanticActions.SetValue"/>.</summary>
    public string? Text { get; init; }

    /// <summary>The number for <see cref="KumikoSemanticActions.SetValue"/> on an element with a <see cref="KumikoSemanticNode.Range"/>; used when <see cref="Text"/> is null.</summary>
    public double Number { get; init; }

    /// <summary>The <see cref="KumikoCustomAction.Id"/> for <see cref="KumikoSemanticActions.Custom"/>.</summary>
    public int CustomId { get; init; }

    /// <summary>
    /// Who asks. Host adapters pass <see cref="KumikoChangeOrigin.AssistiveTechnology"/>, so the changes the action causes are
    /// published with it and platform focus is not moved back to the element the user is already on.
    /// </summary>
    public KumikoChangeOrigin Origin { get; init; }
}

/// <summary>An action outside <see cref="KumikoSemanticActions"/>, listed by <see cref="KumikoSemanticTree.GetCustomActions"/>.</summary>
/// <param name="Id">The number to pass in <see cref="KumikoSemanticActionArgs.CustomId"/>; unique within its element.</param>
/// <param name="Label">The localized name a screen reader speaks.</param>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
public readonly record struct KumikoCustomAction(int Id, string Label);
