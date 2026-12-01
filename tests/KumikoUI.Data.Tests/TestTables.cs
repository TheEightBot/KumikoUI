using System.Data;
using System.Globalization;
using KumikoUI.Core.Models;

namespace KumikoUI.Data.Tests;

/// <summary>A small orders table and grid columns over its default view.</summary>
internal static class TestTables
{
    public static DataTable Orders()
    {
        var table = new DataTable("Orders") { Locale = CultureInfo.InvariantCulture };
        var id = table.Columns.Add("Id", typeof(int));
        table.Columns.Add("Customer", typeof(string)).Caption = "Customer name";
        table.Columns.Add("Qty", typeof(int));
        table.Columns.Add("Price", typeof(decimal));
        table.Columns.Add("Shipped", typeof(DateTime));
        table.Columns.Add("Paid", typeof(bool));
        table.PrimaryKey = new[] { id };

        table.Rows.Add(1, "Alice", 3, 9.5m, new DateTime(2026, 1, 5), true);
        table.Rows.Add(2, "Bob", 1, 20m, new DateTime(2026, 2, 1), false);
        table.Rows.Add(3, "Carol", 5, 4.25m, DBNull.Value, DBNull.Value);
        table.AcceptChanges();
        return table;
    }

    /// <summary>A source over <paramref name="view"/> with one column per table column, recording its changes.</summary>
    public static KumikoSource Source(DataView view, List<KumikoViewChangeKind>? changes = null)
    {
        KumikoDataTable.Use();
        var source = new KumikoSource();
        source.SetColumns(KumikoDataTable.ColumnsFor(view.Table!));
        source.SetItems(view);
        if (changes != null) source.ViewChanged += (_, e) => changes.Add(e.Kind);
        return source;
    }

    public static KumikoColumn Column(this KumikoSource source, string name) =>
        source.Columns.Single(c => c.PropertyName == name);

    public static object?[] ColumnValues(this KumikoSource source, string name)
    {
        var column = source.Column(name);
        return Enumerable.Range(0, source.RowCount).Select(r => source.GetCellValue(r, column)).ToArray();
    }
}
