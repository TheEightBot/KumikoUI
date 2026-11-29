using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace KumikoUI.SourceGenerators;

/// <summary>
/// Turns the DataAnnotations validation attributes of a property into C# that constructs them, so the grid validates
/// edits without reading attributes through reflection (#352). The emitted expression is a
/// <c>KumikoAnnotationValidator</c>, or null when the property has no validation attributes.
/// </summary>
internal static class ValidatorEmitter
{
    private const string ValidationAttributeName = "System.ComponentModel.DataAnnotations.ValidationAttribute";
    private const string RequiresUnreferencedCodeName = "System.Diagnostics.CodeAnalysis.RequiresUnreferencedCodeAttribute";
    private const string RequiresDynamicCodeName = "System.Diagnostics.CodeAnalysis.RequiresDynamicCodeAttribute";

    private static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.FullyQualifiedFormat
        .RemoveMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    /// <summary>
    /// The validator expression for <paramref name="property"/>, or null. Attributes that cannot be constructed from
    /// generated code are left out with a KUMIKO003 warning; ones whose constructor or setters need unreferenced code
    /// are constructed only while reflection property access is supported, with a KUMIKO004 message.
    /// </summary>
    public static string? Describe(IPropertySymbol property, string? displayName, List<DiagnosticInfo> diagnostics)
    {
        var attributes = new List<string>();
        var seen = new HashSet<string>();
        // The property's own attributes, then the ones of the members it overrides (inherited unless redeclared)
        for (IPropertySymbol? p = property; p != null; p = p.OverriddenProperty)
        {
            var declaredHere = new HashSet<string>();
            foreach (var attribute in p.GetAttributes())
            {
                if (attribute.AttributeClass is not { } attributeClass || !IsValidationAttribute(attributeClass)) continue;
                string className = attributeClass.ToDisplayString(TypeFormat);
                if (seen.Contains(className)) continue;
                declaredHere.Add(className);

                string where = $"[{ShortName(attributeClass)}] on '{property.ContainingType.Name}.{property.Name}'";
                var location = attribute.ApplicationSyntaxReference is { } reference
                    ? DiagnosticLocation.From(Location.Create(reference.SyntaxTree, reference.Span))
                    : null;

                if (Construct(attribute, attributeClass, out bool requiresUnreferencedCode) is not { } expression)
                {
                    diagnostics.Add(new DiagnosticInfo(Diagnostics.ValidationAttributeNotEmitted, location, where));
                    continue;
                }

                if (requiresUnreferencedCode)
                {
                    // KumikoAccessorRegistry.IsReflectionPropertyAccessSupported is a feature guard for
                    // RequiresUnreferencedCode: the trimmer removes this branch under Native AOT and full trimming.
                    expression = $"global::KumikoUI.Core.Data.KumikoAccessorRegistry.IsReflectionPropertyAccessSupported ? {expression} : null";
                    diagnostics.Add(new DiagnosticInfo(Diagnostics.ValidationAttributeNeedsReflection, location, where));
                }
                attributes.Add(expression);
            }
            seen.UnionWith(declaredHere);
        }

        if (attributes.Count == 0) return null;

        string name = SymbolDisplay.FormatLiteral(property.Name, quote: true);
        string display = displayName != null ? $"static () => {displayName}" : "null";
        const string indent = "\n                        ";
        return $"new global::KumikoUI.Core.Data.KumikoAnnotationValidator({name}, {display},{indent}"
               + string.Join("," + indent, attributes) + ")";
    }

    private static bool IsValidationAttribute(INamedTypeSymbol type)
    {
        for (INamedTypeSymbol? t = type; t != null; t = t.BaseType)
        {
            if (t.ToDisplayString() == ValidationAttributeName) return true;
        }
        return false;
    }

    private static string ShortName(INamedTypeSymbol attributeClass) =>
        attributeClass.Name.EndsWith("Attribute", System.StringComparison.Ordinal) && attributeClass.Name.Length > "Attribute".Length
            ? attributeClass.Name.Substring(0, attributeClass.Name.Length - "Attribute".Length)
            : attributeClass.Name;

    /// <summary>A <c>new X(args) { Named = value }</c> expression for the attribute, or null when it cannot be emitted.</summary>
    private static string? Construct(AttributeData attribute, INamedTypeSymbol attributeClass, out bool requiresUnreferencedCode)
    {
        requiresUnreferencedCode = false;
        if (attribute.AttributeConstructor is not { } constructor || !IsAccessibleType(attributeClass) || attributeClass.IsAbstract)
            return null;
        if (HasAttribute(constructor, RequiresDynamicCodeName) || HasAttribute(attributeClass, RequiresDynamicCodeName))
            return null;
        requiresUnreferencedCode = HasAttribute(constructor, RequiresUnreferencedCodeName) || HasAttribute(attributeClass, RequiresUnreferencedCodeName);

        var arguments = new List<string>();
        for (int i = 0; i < attribute.ConstructorArguments.Length; i++)
        {
            var parameter = constructor.Parameters[i];
            var argument = attribute.ConstructorArguments[i];
            string? value = Constant(argument, parameter.Type); // a params argument arrives as an array
            if (value == null) return null;
            arguments.Add(value);
        }

        var initializers = new List<string>();
        foreach (var named in attribute.NamedArguments)
        {
            var member = attributeClass.GetMembers(named.Key).FirstOrDefault()
                         ?? BaseMember(attributeClass, named.Key);
            ITypeSymbol? memberType = member switch
            {
                IPropertySymbol property => property.Type,
                IFieldSymbol field => field.Type,
                _ => null,
            };
            if (memberType == null) return null;
            if (member is IPropertySymbol { SetMethod: { } setter })
            {
                if (HasAttribute(setter, RequiresDynamicCodeName)) return null;
                requiresUnreferencedCode |= HasAttribute(setter, RequiresUnreferencedCodeName);
            }

            string? value = Constant(named.Value, memberType);
            if (value == null) return null;
            initializers.Add($"{Identifier(named.Key)} = {value}");
        }

        string type = attributeClass.ToDisplayString(TypeFormat);
        string body = initializers.Count == 0 ? "" : " { " + string.Join(", ", initializers) + " }";
        return $"new {type}({string.Join(", ", arguments)}){body}";
    }

    private static ISymbol? BaseMember(INamedTypeSymbol type, string name)
    {
        for (INamedTypeSymbol? t = type.BaseType; t != null; t = t.BaseType)
        {
            if (t.GetMembers(name).FirstOrDefault() is { } member) return member;
        }
        return null;
    }

    /// <summary>A C# expression for an attribute argument, converted to <paramref name="target"/>; null when it cannot be emitted.</summary>
    private static string? Constant(TypedConstant constant, ITypeSymbol target)
    {
        if (constant.Kind == TypedConstantKind.Error) return null;
        if (!IsAccessibleType(target)) return null;
        string targetName = target.ToDisplayString(TypeFormat);

        if (constant.Kind == TypedConstantKind.Array)
        {
            if (constant.IsNull) return $"({targetName})null";
            var elementType = (constant.Type as IArrayTypeSymbol)?.ElementType;
            if (elementType == null || !IsAccessibleType(elementType)) return null;
            var items = new List<string>();
            foreach (var item in constant.Values)
            {
                string? value = Constant(item, elementType);
                if (value == null) return null;
                items.Add(value);
            }
            return $"({targetName})new {elementType.ToDisplayString(TypeFormat)}[] {{ {string.Join(", ", items)} }}";
        }

        string? raw = Raw(constant);
        return raw == null ? null : $"({targetName})({raw})";
    }

    private static string? Raw(TypedConstant constant)
    {
        if (constant.IsNull) return "null";
        switch (constant.Kind)
        {
            case TypedConstantKind.Type:
                return constant.Value is ITypeSymbol type && IsAccessibleType(type) && type is not INamedTypeSymbol { IsUnboundGenericType: true }
                       && type.TypeKind != TypeKind.Error
                    ? $"typeof({type.ToDisplayString(TypeFormat)})"
                    : null;
            case TypedConstantKind.Enum:
                if (constant.Type is not { } enumType || !IsAccessibleType(enumType)) return null;
                return $"({enumType.ToDisplayString(TypeFormat)})({Primitive(constant.Value)})";
            case TypedConstantKind.Primitive:
                return Primitive(constant.Value);
            default:
                return null;
        }
    }

    private static string? Primitive(object? value) => value switch
    {
        null => "null",
        string s => SymbolDisplay.FormatLiteral(s, quote: true),
        char c => SymbolDisplay.FormatLiteral(c, quote: true),
        bool b => b ? "true" : "false",
        double d => double.IsNaN(d) ? "double.NaN"
            : double.IsPositiveInfinity(d) ? "double.PositiveInfinity"
            : double.IsNegativeInfinity(d) ? "double.NegativeInfinity"
            : d.ToString("R", CultureInfo.InvariantCulture) + "d",
        float f => float.IsNaN(f) ? "float.NaN"
            : float.IsPositiveInfinity(f) ? "float.PositiveInfinity"
            : float.IsNegativeInfinity(f) ? "float.NegativeInfinity"
            : f.ToString("R", CultureInfo.InvariantCulture) + "f",
        long l => l.ToString(CultureInfo.InvariantCulture) + "L",
        ulong ul => ul.ToString(CultureInfo.InvariantCulture) + "UL",
        uint ui => ui.ToString(CultureInfo.InvariantCulture) + "U",
        int or short or sbyte or byte or ushort => System.Convert.ToString(value, CultureInfo.InvariantCulture),
        _ => null,
    };

    private static bool HasAttribute(ISymbol symbol, string fullName) =>
        symbol.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == fullName);

    /// <summary>Whether generated code in the same assembly can name <paramref name="type"/>.</summary>
    private static bool IsAccessibleType(ITypeSymbol type)
    {
        switch (type)
        {
            case IArrayTypeSymbol array:
                return IsAccessibleType(array.ElementType);
            case ITypeParameterSymbol:
            case IErrorTypeSymbol:
                return false;
            case INamedTypeSymbol named:
                for (INamedTypeSymbol? t = named; t != null; t = t.ContainingType)
                {
                    if (t.IsFileLocal || t.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal))
                        return false;
                }
                return named.TypeArguments.All(IsAccessibleType);
            default:
                return true;
        }
    }

    private static string Identifier(string name) =>
        SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None ? "@" + name : name;
}
