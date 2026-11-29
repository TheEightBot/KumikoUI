using System.Data;
using System.Globalization;

namespace SampleApp.Shared;

/// <summary>
/// The orders <see cref="DataTable"/> of the Data Table page (#362), shared by both sample apps. The table has a
/// read-only, unique <c>Id</c>, a nullable <c>Paid</c> flag, a hidden <c>Notes</c> column and a rule that records a
/// negative quantity as a column error, so the page shows how the grid reports what the table refuses.
/// </summary>
public static class DataTableData
{
    private static readonly string[] s_customers = { "Alice", "Bob", "Carol", "Dmitri", "Eiko", "Farah", "Gus", "Hana" };
    private static readonly string[] s_products = { "Desk lamp", "Notebook", "Monitor arm", "Cable kit", "Headset", "Chair mat" };

    /// <summary>An orders table with <paramref name="count"/> rows, its changes accepted.</summary>
    public static DataTable Orders(int count = 40)
    {
        var table = new DataTable("Orders") { Locale = CultureInfo.CurrentCulture };
        var id = table.Columns.Add("Id", typeof(int));
        id.Caption = "Order #";
        id.ReadOnly = true;
        table.Columns.Add("Customer", typeof(string)).AllowDBNull = false;
        table.Columns.Add("Product", typeof(string));
        table.Columns.Add("Qty", typeof(int));
        table.Columns.Add("Price", typeof(decimal)).Caption = "Unit price";
        table.Columns.Add("Ordered", typeof(DateTime));
        table.Columns.Add("Paid", typeof(bool)); // AllowDBNull: a three-state check box
        table.Columns.Add("Notes", typeof(string)).ColumnMapping = MappingType.Hidden;
        table.PrimaryKey = new[] { id };

        // The table's own validation: a negative quantity is kept but flagged as a column error (IDataErrorInfo).
        table.ColumnChanged += (_, e) =>
        {
            if (e.Column?.ColumnName != "Qty") return;
            e.Row.SetColumnError(e.Column, e.ProposedValue is int qty && qty < 0 ? "Quantity cannot be negative" : "");
        };

        for (int i = 1; i <= count; i++) AddOrder(table, i);
        table.AcceptChanges();
        return table;
    }

    /// <summary>Adds an order with the next free <c>Id</c> and returns it.</summary>
    public static DataRow AddOrder(DataTable table)
    {
        int next = 1;
        foreach (DataRow row in table.Rows)
        {
            if (row.RowState != DataRowState.Deleted && row["Id"] is int existing && existing >= next) next = existing + 1;
        }
        return AddOrder(table, next);
    }

    private static DataRow AddOrder(DataTable table, int id)
    {
        int seed = id * 7919;
        var row = table.NewRow();
        row["Id"] = id;
        row["Customer"] = s_customers[seed % s_customers.Length];
        row["Product"] = s_products[(seed / 3) % s_products.Length];
        row["Qty"] = 1 + seed % 9;
        row["Price"] = Math.Round(5m + seed % 400 / 4m, 2);
        row["Ordered"] = new DateTime(2026, 1, 1).AddDays(seed % 300);
        row["Paid"] = (seed % 3) switch { 0 => DBNull.Value, 1 => true, _ => false };
        table.Rows.Add(row);
        return row;
    }
}
