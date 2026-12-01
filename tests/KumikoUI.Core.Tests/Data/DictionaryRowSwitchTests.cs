using System.Dynamic;
using KumikoUI.Core.Data;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests.Data;

/// <summary>
/// The process-wide switches with dictionary rows (#361): the dictionary and dynamic providers keep working with
/// reflection off (Native AOT and full trimming), and the opt-out switch hands dictionary types back to reflection.
/// Runs alone, in the collection that flips the switches.
/// </summary>
[Collection(nameof(ReflectionSwitchCollection))]
public sealed class DictionaryRowSwitchTests : IDisposable
{
    public DictionaryRowSwitchTests() => KumikoAccessorRegistry.ClearCaches();

    public void Dispose()
    {
        AppContext.SetSwitch(KumikoAccessorRegistry.ReflectionSwitchName, true);
        AppContext.SetSwitch(KumikoAccessorRegistry.DictionaryRowsSwitchName, true);
        KumikoAccessorRegistry.ClearCaches();
    }

    private static KumikoSource Source(System.Collections.IList items, params KumikoColumn[] columns)
    {
        var source = new KumikoSource();
        source.SetColumns(columns);
        source.SetItems(items);
        return source;
    }

    [Fact]
    public void DictionaryRows_AreOnByDefault()
    {
        Assert.True(KumikoAccessorRegistry.IsDictionaryRowAccessSupported);
    }

    [Fact]
    public void ReflectionOff_DictionaryExpandoAndDynamicRowsStillReadAndWrite()
    {
        AppContext.SetSwitch(KumikoAccessorRegistry.ReflectionSwitchName, false);
        Assert.False(KumikoAccessorRegistry.IsReflectionPropertyAccessSupported);

        var row = new Dictionary<string, object?> { ["Name"] = "Ada", ["Qty"] = 1 };
        var expando = new ExpandoObject();
        ((IDictionary<string, object?>)expando)["Name"] = "Cy";
        var bag = new DynamicRowBag { ["Name"] = "Bo" };
        bag.Title = "clr";
        var name = new KumikoColumn { PropertyName = "name" };
        var title = new KumikoColumn { PropertyName = "Title" };
        var qty = new KumikoColumn { PropertyName = "Qty", ValueType = typeof(int) };
        var source = Source(new object[] { row, expando, bag }, name, qty, title);

        Assert.Equal("Ada", source.GetCellValue(0, name));
        Assert.Equal("Cy", source.GetCellValue(1, name));
        Assert.Equal("Bo", source.GetCellValue(2, name));
        // Without reflection the CLR property of a DynamicObject is out of reach: the dynamic member (missing) answers.
        Assert.Null(source.GetCellValue(2, title));

        Assert.True(source.SetCellValue(0, qty, "5"));
        Assert.Equal(5, row["Qty"]);
        Assert.True(source.SetCellValue(2, qty, "6"));
        Assert.Equal(6, bag["Qty"]);

        source.SetSort(name, KumikoSortDirection.Ascending);
        Assert.Equal(new object?[] { "Ada", "Bo", "Cy" }, Enumerable.Range(0, 3).Select(r => source.GetCellValue(r, name)));

        Assert.Equal(new[] { "Name", "Qty" }, KumikoColumnFactory.FromDictionaries(new object[] { row }).Select(c => c.PropertyName));
    }

    [Fact]
    public void ReflectionOff_OtherDynamicMetaObjectProviders_ReadNull()
    {
        AppContext.SetSwitch(KumikoAccessorRegistry.ReflectionSwitchName, false);
        var column = new KumikoColumn { PropertyName = "Name" };
        var source = Source(new object[] { new CustomMetaObjectRow() }, column);

        Assert.Null(source.GetCellValue(0, column));
        Assert.False(source.SetCellValue(0, column, "x"));
    }

    [Fact]
    public void SwitchOff_DictionaryTypesUseReflectionAgain()
    {
        AppContext.SetSwitch(KumikoAccessorRegistry.DictionaryRowsSwitchName, false);
        Assert.False(KumikoAccessorRegistry.IsDictionaryRowAccessSupported);

        var row = new Dictionary<string, object?> { ["Name"] = "Ada", ["Count"] = "entry" };
        var name = new KumikoColumn { PropertyName = "Name" };
        var count = new KumikoColumn { PropertyName = "Count" };
        var source = Source(new[] { row }, name, count);

        Assert.Null(source.GetCellValue(0, name));
        Assert.Equal(2, source.GetCellValue(0, count));
    }

    [Fact]
    public void SwitchOffAndReflectionOff_DictionaryRowsReadNull()
    {
        AppContext.SetSwitch(KumikoAccessorRegistry.DictionaryRowsSwitchName, false);
        AppContext.SetSwitch(KumikoAccessorRegistry.ReflectionSwitchName, false);

        var name = new KumikoColumn { PropertyName = "Name" };
        var source = Source(new[] { new Dictionary<string, object?> { ["Name"] = "Ada" } }, name);

        Assert.Null(source.GetCellValue(0, name));
    }

    /// <summary>A dynamic object that is not a <see cref="DynamicObject"/>.</summary>
    private sealed class CustomMetaObjectRow : IDynamicMetaObjectProvider
    {
        public DynamicMetaObject GetMetaObject(System.Linq.Expressions.Expression parameter) =>
            throw new NotSupportedException();
    }
}
