using System.Diagnostics.CodeAnalysis;

namespace KumikoUI.Core.Accessibility;

/// <summary>The states of a <see cref="KumikoSemanticNode"/>.</summary>
[Experimental("KUMIKOEXP001", UrlFormat = "https://github.com/TheEightBot/KumikoUI/blob/main/docs/VERSIONING.md#{0}")]
[Flags]
[SuppressMessage("Design", "CA1028:Enum Storage should be Int32",
    Justification = "Stored in the id, node and change structs, which adapters produce and copy for every realized element.")]
public enum KumikoSemanticStates : uint
{
    /// <summary>No state.</summary>
    None = 0,

    /// <summary>The element is selected.</summary>
    Selected = 1u << 0,

    /// <summary>The element is the control's focus point (the current cell).</summary>
    Current = 1u << 1,

    /// <summary>The element can be selected.</summary>
    Selectable = 1u << 2,

    /// <summary>The container allows more than one selected element.</summary>
    MultiSelectable = 1u << 3,

    /// <summary>The element is expandable and expanded.</summary>
    Expanded = 1u << 4,

    /// <summary>The element is expandable and collapsed.</summary>
    Collapsed = 1u << 5,

    /// <summary>The value cannot be edited.</summary>
    ReadOnly = 1u << 6,

    /// <summary>The value can be edited.</summary>
    Editable = 1u << 7,

    /// <summary>An editor is open on the element.</summary>
    Editing = 1u << 8,

    /// <summary>The value failed validation; the description holds the message.</summary>
    Invalid = 1u << 9,

    /// <summary>The element is checked.</summary>
    Checked = 1u << 10,

    /// <summary>The element can be checked and is not.</summary>
    Unchecked = 1u << 11,

    /// <summary>The element is neither checked nor unchecked.</summary>
    Indeterminate = 1u << 12,

    /// <summary>The column can be sorted.</summary>
    Sortable = 1u << 13,

    /// <summary>The column can be filtered.</summary>
    Filterable = 1u << 14,

    /// <summary>A filter is active on the column.</summary>
    Filtered = 1u << 15,

    /// <summary>The element does not scroll.</summary>
    Frozen = 1u << 16,

    /// <summary>The element is outside the visible part of its pane.</summary>
    Offscreen = 1u << 17,

    /// <summary>The element does not react to input.</summary>
    Disabled = 1u << 18,

    /// <summary>The element is loading.</summary>
    Busy = 1u << 19,

    /// <summary>The element can take the control's focus.</summary>
    Focusable = 1u << 20,

    /// <summary>The toggle button is pressed.</summary>
    Pressed = 1u << 21,

    /// <summary>A value is required.</summary>
    Required = 1u << 22,

    /// <summary>The dialog blocks the rest of the control.</summary>
    Modal = 1u << 23,
}
