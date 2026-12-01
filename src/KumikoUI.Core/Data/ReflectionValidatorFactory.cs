using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace KumikoUI.Core.Data;

/// <summary>
/// The reflection fallback for property validators: reads a property's DataAnnotations validation attributes. Only
/// reachable while <see cref="KumikoAccessorRegistry.IsReflectionPropertyAccessSupported"/>.
/// </summary>
internal static class ReflectionValidatorFactory
{
    private const BindingFlags PropertyFlags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase;

    [RequiresUnreferencedCode("Reads a property's attributes through reflection; its metadata may be trimmed.")]
    public static IKumikoPropertyValidator? Create(Type type, string name)
    {
        PropertyInfo? property;
        try
        {
            property = type.GetProperty(name, PropertyFlags);
        }
        catch (AmbiguousMatchException)
        {
            // A 'new' member hides a base one: the most-derived declaration is the one the grid writes
            property = type.GetProperties(PropertyFlags | BindingFlags.DeclaredOnly)
                .FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
        }
        if (property == null || property.GetIndexParameters().Length > 0) return null;

        var attributes = Attribute.GetCustomAttributes(property, typeof(ValidationAttribute), inherit: true)
            .OfType<ValidationAttribute>()
            .ToArray();
        if (attributes.Length == 0) return null;

        var display = property.GetCustomAttribute<DisplayAttribute>(inherit: true);
        Func<string>? displayName = display?.Name != null ? () => display.GetName() ?? property.Name : null;
        return new KumikoAnnotationValidator(property.Name, displayName, attributes);
    }
}
