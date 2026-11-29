using System.Collections.ObjectModel;
using System.Dynamic;
using KumikoUI.Core.Models;

namespace SampleApp.Shared;

/// <summary>
/// Schema-less rows for the Dictionary Rows page (#361): inventory records as they might arrive from a JSON API, half
/// as <c>Dictionary&lt;string, object?&gt;</c> and half as <see cref="ExpandoObject"/>. Some rows lack some keys. The grid
/// reads every cell by key with no accessor code, and <see cref="KumikoColumnFactory.FromDictionaries"/> builds the
/// columns from the keys it finds.
/// </summary>
public static class DictionaryRowsData
{
    private static readonly string[] Products = { "Bolt", "Nut", "Washer", "Gear", "Spring", "Bearing", "Hinge", "Bracket" };
    private static readonly string[] Warehouses = { "North", "South", "East" };

    /// <summary>Sixty rows; even rows are dictionaries, odd rows are <see cref="ExpandoObject"/>s.</summary>
    public static ObservableCollection<object> Rows()
    {
        var rows = new ObservableCollection<object>();
        for (int i = 0; i < 60; i++)
        {
            IDictionary<string, object?> row = i % 2 == 0 ? new Dictionary<string, object?>() : new ExpandoObject();
            row["Sku"] = $"SKU-{1000 + i}";
            row["Product"] = Products[i % Products.Length];
            row["Warehouse"] = Warehouses[i % Warehouses.Length];
            row["Quantity"] = (i * 37) % 250;
            row["Price"] = Math.Round(0.5m + (i * 13 % 90) / 4m, 2);
            if (i % 5 != 0)
                row["Restocked"] = new DateOnly(2026, 1, 1).AddDays(i * 3);
            row["Discontinued"] = i % 9 == 0;
            rows.Add(row);
        }
        return rows;
    }

    /// <summary>
    /// The columns for <paramref name="rows"/>: inferred by <see cref="KumikoColumnFactory.FromDictionaries"/>, then
    /// adjusted as an app would (widths, a currency format, and value types so edits convert even in empty cells).
    /// </summary>
    public static IReadOnlyList<KumikoColumn> Columns(IEnumerable<object> rows)
    {
        var columns = KumikoColumnFactory.FromDictionaries(rows);
        foreach (var column in columns)
        {
            switch (column.PropertyName)
            {
                case "Sku":
                    column.Width = 110;
                    column.IsReadOnly = true;
                    column.FreezeMode = ColumnFreezeMode.Left;
                    break;
                case "Quantity":
                    column.ValueType = typeof(int);
                    break;
                case "Price":
                    column.Format = "C2";
                    column.ValueType = typeof(decimal);
                    break;
                case "Restocked":
                    // Some rows have no value: without ValueType an edit there would store the editor's value as is.
                    column.ValueType = typeof(DateOnly?);
                    break;
            }
        }
        return columns;
    }

    /// <summary>Adds a <c>Rating</c> key to every row, as a changed API schema would.</summary>
    public static void AddRating(IEnumerable<object> rows)
    {
        int i = 0;
        foreach (IDictionary<string, object?> row in rows)
            row["Rating"] = 1 + (i++ * 7 % 5);
    }
}
