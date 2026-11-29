using KumikoUI.Core.Data;
using KumikoUI.Core.Models;
using LegacyLib;

// Spike (#457): checks that KumikoSortDirection and KumikoGridItemAttribute, moved from KumikoUI.Core to
// KumikoUI.Kernel.Spike behind [TypeForwardedTo], still bind for code compiled against 1.0.0 (LegacyLib) and
// for code compiled against the current package (this app). Any failed check exits non-zero.

var failures = 0;
void Check(bool condition, string what)
{
    Console.WriteLine($"{(condition ? "PASS" : "FAIL")}  {what}");
    if (!condition)
    {
        failures++;
    }
}

Console.WriteLine($"KumikoSortDirection is defined in: {typeof(KumikoSortDirection).Assembly.GetName().Name}");
Console.WriteLine($"KumikoGridItemAttribute is defined in: {typeof(KumikoGridItemAttribute).Assembly.GetName().Name}");
Console.WriteLine($"KumikoUI.Core loaded: {typeof(KumikoSource).Assembly.GetName().Version}");

// The library compiled against 1.0.0 references [KumikoUI.Core]KumikoUI.Core.Models.KumikoSortDirection.
Check(LegacyApi.Flip(KumikoSortDirection.Ascending) == KumikoSortDirection.Descending, "1.0.0-compiled method with the moved enum in its signature");

var (first, direction) = LegacyApi.SortOrders(KumikoSortDirection.Descending);
Check(first == "c" && direction == KumikoSortDirection.Descending, "1.0.0-compiled code sorts through KumikoSource and reads KumikoColumn.SortDirection");

Check(LegacyApi.AttributeType == typeof(KumikoGridItemAttribute), "typeof(KumikoGridItemAttribute) from 1.0.0 metadata is the same runtime type");
Check(LegacyApi.OrderHasAttribute, "the attribute applied in 1.0.0-compiled code is found by reflection");
Check(Attribute.IsDefined(typeof(Order), typeof(KumikoGridItemAttribute)), "the app finds the attribute on the 1.0.0-compiled type");

// The current KumikoSource, used directly.
var name = new KumikoColumn { Header = "Name", PropertyName = nameof(Order.Name) };
var source = new KumikoSource();
source.SetColumns(new[] { name });
source.SetItems(new[] { new Order { Name = "y" }, new Order { Name = "x" } });
source.SetSort(name, KumikoSortDirection.Ascending);
Check(((Order)source.GetItem(0)).Name == "x" && name.SortDirection == KumikoSortDirection.Ascending, "app-compiled sort with the moved enum");

// A row type compiled with the generator of whichever KumikoUI.Core package the app restored.
var label = new KumikoColumn { Header = "Label", PropertyName = nameof(AppRow.Label) };
var appSource = new KumikoSource();
appSource.SetColumns(new[] { label });
appSource.SetItems(new[] { new AppRow { Label = "q" }, new AppRow { Label = "p" }, new AppRow { Label = "r" } });
appSource.SetSort(label, KumikoSortDirection.Descending);
Check(((AppRow)appSource.GetItem(0)).Label == "r", "app-compiled [KumikoGridItem] row sorts through its generated accessors");

// Order's accessors come from the generator that ran when LegacyLib was compiled (1.0.0); AppRow's from the
// generator in the restored package. Under Native AOT or full trimming the reflection fallback is off, so the
// sorts above also prove the generated accessors bind.
Console.WriteLine($"Reflection property access supported: {KumikoAccessorRegistry.IsReflectionPropertyAccessSupported}");

Console.WriteLine(failures == 0 ? "All checks passed." : $"{failures} check(s) failed.");
return failures == 0 ? 0 : 1;

/// <summary>A row type marked in the app itself.</summary>
[KumikoGridItem]
internal sealed class AppRow
{
    public string Label { get; set; } = "";
}
