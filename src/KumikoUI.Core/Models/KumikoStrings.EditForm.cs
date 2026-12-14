namespace KumikoUI.Core.Models;

/// <summary>The texts of the edit form (#364).</summary>
public sealed partial record KumikoStrings
{
    /// <summary>The title of the form that edits an existing record. Default: "Edit".</summary>
    public string EditFormTitle { get; init; } = "Edit";

    /// <summary>The title of the form that adds a new record. Default: "New".</summary>
    public string EditFormNewTitle { get; init; } = "New";

    /// <summary>The form's button that saves the values. Default: "Save".</summary>
    public string EditFormSave { get; init; } = "Save";

    /// <summary>The form's button that closes it without saving. Default: "Cancel".</summary>
    public string EditFormCancel { get; init; } = "Cancel";

    /// <summary>
    /// The entry of a three-state check box shown as a list, and of an optional choice, that stands for no value.
    /// Default: "(none)".
    /// </summary>
    public string EditFormNoValue { get; init; } = "(none)";

    /// <summary>The checked entry of a three-state check box shown as a list. Default: "Checked".</summary>
    public string EditFormChecked { get; init; } = "Checked";

    /// <summary>The unchecked entry of a three-state check box shown as a list. Default: "Unchecked".</summary>
    public string EditFormUnchecked { get; init; } = "Unchecked";

    /// <summary>
    /// The form's message when a new record cannot be added to the items source (an array, a read-only list).
    /// Default: "The record could not be added.".
    /// </summary>
    public string EditFormCannotAdd { get; init; } = "The record could not be added.";

    /// <summary>The message of an edit form whose record was replaced while the form was open, so that it can no longer be saved.</summary>
    public string EditFormRowGone { get; init; } = "The rows were loaded again, so this form can no longer be saved. Cancel and open the record again.";

    /// <summary>The announcement after the form saved. Default: "Saved".</summary>
    public string AnnounceEditFormSaved { get; init; } = "Saved";
}
