using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno.Tests;

/// <summary>
/// Uno generates binding code in the app for every public property of a control its XAML uses. An experimental property, or
/// one of an experimental type, therefore fails the build of an app that never mentions it.
/// </summary>
public class BindableMetadataTests
{
    private static bool IsExperimental(MemberInfo member) => member.IsDefined(typeof(ExperimentalAttribute), inherit: false);

    private static bool IsExperimental(Type type) =>
        IsExperimental((MemberInfo)type) || (type.HasElementType && IsExperimental(type.GetElementType()!)) ||
        type.GetGenericArguments().Any(a => !a.IsGenericParameter && IsExperimental(a));

    [Fact]
    public void AControlThatIsNotExperimental_HasNoExperimentalProperty()
    {
        var found = typeof(KumikoDataGrid).Assembly.GetExportedTypes()
            .Where(t => typeof(DependencyObject).IsAssignableFrom(t) && !IsExperimental((MemberInfo)t))
            .SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(p => IsExperimental((MemberInfo)p) || IsExperimental(p.PropertyType))
            .Select(p => $"{p.DeclaringType!.Name}.{p.Name}");
        Assert.Empty(found);
    }
}
