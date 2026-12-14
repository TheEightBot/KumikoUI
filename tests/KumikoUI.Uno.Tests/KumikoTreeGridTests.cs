#pragma warning disable KUMIKOEXP002 // the tree grid under test
using System.Reflection;
using Microsoft.UI.Xaml;

namespace KumikoUI.Uno.Tests;

/// <summary>
/// The dependency properties of the Uno <see cref="KumikoTreeGrid"/> (#461). Controls cannot be created without a running
/// app here; the behavior is the Core hierarchy's, and the MAUI tests cover the forwarding both hosts share in shape.
/// </summary>
public class KumikoTreeGridTests
{
    private static List<(DependencyProperty Own, DependencyProperty Inner)> Forwarded() =>
        (List<(DependencyProperty, DependencyProperty)>)typeof(KumikoTreeGrid)
            .GetField("s_forwarded", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;

    [Fact]
    public void ForwardedProperties_HaveTheDefaultsOfTheDataGrid()
    {
        var forwarded = Forwarded();
        Assert.True(forwarded.Count > 20);
        foreach (var (own, inner) in forwarded)
        {
            Assert.Equal(inner.GetMetadata(typeof(KumikoDataGrid)).DefaultValue, own.GetMetadata(typeof(KumikoTreeGrid)).DefaultValue);
        }
    }

    [Fact]
    public void EveryDependencyProperty_HasAPropertyOfItsName()
    {
        foreach (var field in typeof(KumikoTreeGrid).GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
        {
            Assert.EndsWith("Property", field.Name);
            Assert.NotNull(field.GetValue(null));
            Assert.NotNull(typeof(KumikoTreeGrid).GetProperty(field.Name[..^"Property".Length]));
        }
    }
}
