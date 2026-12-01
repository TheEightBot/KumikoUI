namespace KumikoUI.Core.Editing;

/// <summary>
/// Whether an edit is checked against the <c>System.ComponentModel.DataAnnotations</c> validation attributes of
/// the edited property (<c>[Required]</c>, <c>[Range]</c>, <c>[StringLength]</c>, <c>[RegularExpression]</c>, custom
/// <c>ValidationAttribute</c> subclasses) before the value is written (<see cref="EditSession.AnnotationValidation"/>).
/// </summary>
public enum KumikoAnnotationValidation
{
    /// <summary>The attributes are not checked (the default), so models that carry them for another framework behave as before.</summary>
    Off,

    /// <summary>
    /// A committed edit or a Boolean toggle is refused with the attribute's message when a validation attribute of
    /// the property rejects the converted value; the item is not written.
    /// </summary>
    On,
}
