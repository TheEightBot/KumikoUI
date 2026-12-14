using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Components;

/// <summary>
/// A drawn popup or editor that describes its parts to the accessibility tree (#456). Items are numbered by the component; a
/// number stands for the same item whatever is scrolled or searched, until the component rebuilds its list.
/// </summary>
internal interface IDrawnSemantics
{
    /// <summary>The role of the component itself.</summary>
    KumikoSemanticRole SemanticRole { get; }

    /// <summary>The component's name, or null.</summary>
    string? SemanticName { get; }

    /// <summary>The item the keyboard is on, or -1.</summary>
    int FocusedSemanticItem { get; }

    /// <summary>How many items the component's list has, shown or not; 0 when it has none.</summary>
    int SemanticItemCount { get; }

    /// <summary>Adds the items that are on screen, in reading order.</summary>
    void GetSemanticItems(List<int> buffer);

    /// <summary>Describes an item; false when there is none with that number.</summary>
    bool TryGetSemanticItem(int item, out DrawnSemanticItem info);

    /// <summary>Runs an action of an item as a press on it would.</summary>
    bool PerformSemanticItem(int item, KumikoSemanticActions action, in KumikoSemanticActionArgs args);
}

/// <summary>One part of a drawn component.</summary>
internal struct DrawnSemanticItem
{
    public KumikoSemanticRole Role;
    public string? Name;
    public string? Value;
    public KumikoSemanticStates States;
    public KumikoSemanticActions Actions;
    public KumikoRect Bounds;
    public int PositionInSet;
    public int SetSize;

    /// <summary>A push button, enabled unless told otherwise.</summary>
    public static DrawnSemanticItem Button(string name, KumikoRect bounds, bool enabled = true) => new()
    {
        Role = KumikoSemanticRole.Button,
        Name = name,
        Bounds = bounds,
        States = enabled ? KumikoSemanticStates.Focusable : KumikoSemanticStates.Disabled,
        Actions = enabled ? KumikoSemanticActions.Activate : KumikoSemanticActions.None,
    };

    /// <summary>A text box, whose value an assistive technology can set.</summary>
    public static DrawnSemanticItem TextBox(string name, ITextInputSession text, KumikoRect bounds) => new()
    {
        Role = KumikoSemanticRole.TextBox,
        Name = name,
        Value = text.Text,
        Bounds = bounds,
        States = KumikoSemanticStates.Focusable |
                 (text.IsReadOnly ? KumikoSemanticStates.ReadOnly : KumikoSemanticStates.Editable),
        Actions = KumikoSemanticActions.Activate | KumikoSemanticActions.Focus |
                  (text.IsReadOnly ? KumikoSemanticActions.None : KumikoSemanticActions.SetValue),
    };

    /// <summary>The state of a check box.</summary>
    public static KumikoSemanticStates CheckState(bool? isChecked) => isChecked switch
    {
        true => KumikoSemanticStates.Checked,
        false => KumikoSemanticStates.Unchecked,
        _ => KumikoSemanticStates.Indeterminate,
    };

    /// <summary>Replaces the whole text the way the user would: select all, then type.</summary>
    public static bool ReplaceText(ITextInputSession session, string? text)
    {
        if (session.IsReadOnly) return false;
        session.CommitComposition();
        session.SetSelection(0, session.Text.Length);
        if (string.IsNullOrEmpty(text))
        {
            if (session.Text.Length > 0) session.DeleteBackward();
        }
        else
        {
            session.InsertText(text);
        }
        return true;
    }
}
