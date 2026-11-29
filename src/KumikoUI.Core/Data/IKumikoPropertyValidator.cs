using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Data;

/// <summary>
/// Validates a value for one property before the grid writes it, when
/// <see cref="EditSession.AnnotationValidation"/> is <see cref="KumikoAnnotationValidation.On"/>. The
/// <c>[KumikoGridItem]</c> source generator supplies one per property with DataAnnotations validation attributes
/// (a <see cref="KumikoAnnotationValidator"/>), through <see cref="KumikoPropertyAccessor.Validator"/>.
/// </summary>
public interface IKumikoPropertyValidator
{
    /// <summary>Validates <paramref name="value"/>, already converted to the property type, before it is written.</summary>
    /// <param name="item">The object that declares the property (for a nested path, the parent of the last segment).</param>
    /// <param name="value">The value about to be written.</param>
    /// <param name="strings">The grid's text, for a message when the rule supplies none.</param>
    /// <returns>Null when the value is valid; otherwise the result to report, normally an error.</returns>
    CellValidationResult? Validate(object item, object? value, KumikoStrings strings);
}
