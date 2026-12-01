using System.ComponentModel.DataAnnotations;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Data;

/// <summary>
/// An <see cref="IKumikoPropertyValidator"/> that runs DataAnnotations validation attributes without reflection: each
/// attribute's <see cref="ValidationAttribute.GetValidationResult(object?, ValidationContext)"/> is called with a
/// <see cref="ValidationContext"/> that names the property explicitly, so nothing is looked up at run time. The
/// <c>[KumikoGridItem]</c> source generator constructs one per annotated property; a hand-written
/// <see cref="IKumikoAccessorProvider"/> can construct one too.
/// </summary>
public sealed class KumikoAnnotationValidator : IKumikoPropertyValidator
{
    private readonly Func<string>? _displayName;
    private readonly ValidationAttribute[] _attributes;

    /// <summary>Creates a validator.</summary>
    /// <param name="memberName">The property name, reported as the validation context's member name.</param>
    /// <param name="displayName">
    /// Reads the name the messages use (from <c>[Display(Name = ...)]</c>, so a resource is read in the current
    /// culture), or null to use <paramref name="memberName"/>.
    /// </param>
    /// <param name="attributes">
    /// The validation attributes, in declaration order. A <see cref="RequiredAttribute"/> runs first, as the
    /// framework's <c>Validator</c> runs it. Null entries are skipped (generated code passes null for an attribute that
    /// needs unreferenced code when reflection property access is not supported).
    /// </param>
    public KumikoAnnotationValidator(string memberName, Func<string>? displayName, params ValidationAttribute?[] attributes)
    {
        ArgumentNullException.ThrowIfNull(memberName);
        ArgumentNullException.ThrowIfNull(attributes);
        MemberName = memberName;
        _displayName = displayName;
        // Required first, the rest in their order (a stable partition, not a sort)
        var present = attributes.OfType<ValidationAttribute>().ToArray();
        _attributes = present.Where(a => a is RequiredAttribute)
            .Concat(present.Where(a => a is not RequiredAttribute))
            .ToArray();
    }

    /// <summary>The property name.</summary>
    public string MemberName { get; }

    /// <summary>The name the messages use: the display name, or <see cref="MemberName"/> when there is none.</summary>
    public string DisplayName => _displayName?.Invoke() is { Length: > 0 } name ? name : MemberName;

    /// <summary>The validation attributes, in the order they run.</summary>
    public IReadOnlyList<ValidationAttribute> Attributes => _attributes;

    /// <inheritdoc />
    /// <remarks>
    /// The first attribute that rejects the value decides: its result's message (the attribute's
    /// <see cref="ValidationAttribute.ErrorMessage"/>, its resource-based message, or the framework's message, formatted
    /// with <see cref="DisplayName"/>) becomes an error. <see cref="KumikoStrings.EnterValidValue"/> is used only when
    /// the attribute produces no message at all.
    /// </remarks>
    public CellValidationResult? Validate(object item, object? value, KumikoStrings strings)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(strings);
        if (_attributes.Length == 0) return null;

        // This constructor takes the display name, so it reads no metadata (the others are not trim safe).
        var context = new ValidationContext(item, DisplayName, serviceProvider: null, items: null) { MemberName = MemberName };
        foreach (var attribute in _attributes)
        {
            var result = attribute.GetValidationResult(value, context);
            if (result != ValidationResult.Success)
                return CellValidationResult.Error(result?.ErrorMessage is { Length: > 0 } message ? message : strings.EnterValidValue);
        }
        return null;
    }
}
