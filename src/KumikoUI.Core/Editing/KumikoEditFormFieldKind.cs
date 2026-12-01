namespace KumikoUI.Core.Editing;

/// <summary>The kind of editor a <see cref="KumikoEditFormField"/> needs, derived from its column (#364).</summary>
public enum KumikoEditFormFieldKind
{
    /// <summary>
    /// A text box. <see cref="KumikoEditFormField.Value"/> is the text. Used for text and template columns.
    /// </summary>
    Text,

    /// <summary>A text box for a number. <see cref="KumikoEditFormField.Value"/> is the text, in the grid's culture.</summary>
    Numeric,

    /// <summary>
    /// A check box. <see cref="KumikoEditFormField.Value"/> is a <see cref="bool"/>, or null for the indeterminate state of a
    /// three-state column (<see cref="KumikoEditFormField.IsThreeState"/>).
    /// </summary>
    Boolean,

    /// <summary>A date picker. <see cref="KumikoEditFormField.Value"/> is a <see cref="System.DateTime"/> or null.</summary>
    Date,

    /// <summary>
    /// A date and time picker. <see cref="KumikoEditFormField.Value"/> is a <see cref="System.DateTime"/> (date and time of
    /// day) or null.
    /// </summary>
    DateTime,

    /// <summary>A time picker. <see cref="KumikoEditFormField.Value"/> is a <see cref="System.TimeSpan"/> (time of day) or null.</summary>
    Time,

    /// <summary>
    /// A list to choose from (<see cref="KumikoEditFormField.Choices"/>), for combo box and picker columns.
    /// <see cref="KumikoEditFormField.Value"/> is the chosen item's value.
    /// </summary>
    Choice,
}
