namespace KumikoUI.Core.Models;

/// <summary>
/// The type a <see cref="KumikoFilterConditionLayoutState.Value"/> is read back as, so a restored
/// <see cref="FilterCondition.Value"/> compares the way the saved one did.
/// </summary>
public enum KumikoFilterValueKind
{
    /// <summary>No value (null).</summary>
    None,

    /// <summary>Text, restored as a <see cref="string"/>. Values of other types are saved as their invariant text.</summary>
    Text,

    /// <summary>A number, saved in the invariant culture and restored as a <see cref="double"/>.</summary>
    Number,

    /// <summary>
    /// A <see cref="DateTime"/>, <see cref="DateTimeOffset"/> (its clock time) or <see cref="DateOnly"/>, saved in the
    /// round-trip format and restored as a <see cref="DateTime"/>.
    /// </summary>
    Date,

    /// <summary>A <see cref="bool"/>.</summary>
    Boolean,

    /// <summary>
    /// A <see cref="TimeOnly"/>, or a <see cref="TimeSpan"/> (saved as a time of day within a day, restored as a
    /// <see cref="TimeOnly"/>; a duration of a day or more, or a negative one, is restored as a <see cref="TimeSpan"/>).
    /// New in 1.1: version 1.0.0 refuses a layout that holds it (see <see cref="KumikoLayoutState.FromJson"/>).
    /// </summary>
    Time,
}
