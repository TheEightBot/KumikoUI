using KumikoUI.Core.Data;
using KumikoUI.Core.Models;

namespace LegacyLib;

/// <summary>A row type marked with the moved attribute; the 1.0.0 generator emits its accessors.</summary>
[KumikoGridItem]
public sealed class Order
{
    /// <summary>Order name.</summary>
    public string Name { get; set; } = "";

    /// <summary>Quantity.</summary>
    public int Quantity { get; set; }
}

/// <summary>Public members whose signatures carry the moved enum, compiled against KumikoUI.Core 1.0.0.</summary>
public static class LegacyApi
{
    /// <summary>Returns the opposite direction.</summary>
    public static KumikoSortDirection Flip(KumikoSortDirection direction) => direction switch
    {
        KumikoSortDirection.Ascending => KumikoSortDirection.Descending,
        KumikoSortDirection.Descending => KumikoSortDirection.Ascending,
        _ => KumikoSortDirection.None,
    };

    /// <summary>Sorts orders by quantity through KumikoSource and returns the first name and the column's direction.</summary>
    public static (string FirstName, KumikoSortDirection Direction) SortOrders(KumikoSortDirection direction)
    {
        var quantity = new KumikoColumn { Header = "Quantity", PropertyName = nameof(Order.Quantity) };
        var source = new KumikoSource();
        source.SetColumns(new[] { new KumikoColumn { Header = "Name", PropertyName = nameof(Order.Name) }, quantity });
        source.SetItems(new[]
        {
            new Order { Name = "b", Quantity = 2 },
            new Order { Name = "c", Quantity = 3 },
            new Order { Name = "a", Quantity = 1 },
        });
        source.SetSort(quantity, direction);
        return (((Order)source.GetItem(0)).Name, quantity.SortDirection);
    }

    /// <summary>The moved attribute's type as this library's metadata references it.</summary>
    public static Type AttributeType => typeof(KumikoGridItemAttribute);

    /// <summary>Whether <see cref="Order"/> carries the moved attribute, read through reflection.</summary>
    public static bool OrderHasAttribute =>
        Attribute.IsDefined(typeof(Order), typeof(KumikoGridItemAttribute));
}
