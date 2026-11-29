using System.Data;
using System.Diagnostics;
using KumikoUI.Core.Models;

namespace KumikoUI.Data.Tests;

/// <summary>
/// A <see cref="DataView"/> bound to a <see cref="KumikoSource"/> (#362): live adds, deletes, edits, the view's own
/// sort and filter and resets, the grid's sort, filter, grouping and summaries over <see cref="DataRowView"/> cells,
/// and which selection survives which change.
/// </summary>
public class DataViewBindingTests
{
    [Fact]
    public void RowsAddedToTheTable_AppearAsAnInsert()
    {
        var table = TestTables.Orders();
        var changes = new List<KumikoViewChangeKind>();
        var source = TestTables.Source(table.DefaultView, changes);

        table.Rows.Add(4, "Dora", 2, 1m, DBNull.Value, false);

        Assert.Equal(new object?[] { "Alice", "Bob", "Carol", "Dora" }, source.ColumnValues("Customer"));
        Assert.Equal(new[] { KumikoViewChangeKind.Insert }, changes);
    }

    [Fact]
    public void RowsDeleted_Disappear()
    {
        var table = TestTables.Orders();
        var changes = new List<KumikoViewChangeKind>();
        var source = TestTables.Source(table.DefaultView, changes);

        table.Rows[1].Delete();

        Assert.Equal(new object?[] { "Alice", "Carol" }, source.ColumnValues("Customer"));
        Assert.Equal(new[] { KumikoViewChangeKind.Rebuild }, changes);
    }

    [Fact]
    public void EditsToTheTable_AreShown_WithOneRedraw()
    {
        var table = TestTables.Orders();
        var changes = new List<KumikoViewChangeKind>();
        var source = TestTables.Source(table.DefaultView, changes);

        table.Rows[0]["Customer"] = "Alicia"; // ListChanged.ItemChanged and the DataRowView's PropertyChanged

        Assert.Equal("Alicia", source.GetCellValue(0, source.Column("Customer")));
        Assert.Equal(new[] { KumikoViewChangeKind.Redraw }, changes);
    }

    [Fact]
    public void EditsToASortedColumn_RebuildOnce()
    {
        var table = TestTables.Orders();
        var changes = new List<KumikoViewChangeKind>();
        var source = TestTables.Source(table.DefaultView, changes);
        source.SetSort(source.Column("Qty"), KumikoSortDirection.Ascending);
        changes.Clear();

        table.Rows[1]["Qty"] = 99; // Bob

        Assert.Equal(new object?[] { "Alice", "Carol", "Bob" }, source.ColumnValues("Customer"));
        Assert.Equal(new[] { KumikoViewChangeKind.Rebuild }, changes);
    }

    [Fact]
    public void EditsMadeInTheGrid_AreWrittenToTheRow()
    {
        var table = TestTables.Orders();
        var changes = new List<KumikoViewChangeKind>();
        var source = TestTables.Source(table.DefaultView, changes);

        Assert.True(source.SetCellValue(0, source.Column("Qty"), "12"));

        Assert.Equal(12, table.Rows[0]["Qty"]);
        Assert.Equal(12, source.GetCellValue(0, source.Column("Qty")));
        Assert.Equal(new[] { KumikoViewChangeKind.Redraw }, changes);
    }

    [Fact]
    public void ARefusedEdit_LeavesTheRowUnchanged()
    {
        var table = TestTables.Orders();
        table.Columns["Customer"]!.ReadOnly = true;
        var source = TestTables.Source(table.DefaultView);

        Assert.False(source.SetCellValue(0, source.Column("Customer"), "Zed"));
        Assert.False(source.SetCellValue(0, source.Column("Id"), 2)); // unique key

        Assert.Equal("Alice", table.Rows[0]["Customer"]);
        Assert.Equal(1, table.Rows[0]["Id"]);
        Assert.Equal(DataRowState.Unchanged, table.Rows[0].RowState);
    }

    [Fact]
    public void TheViewsOwnSort_ReordersTheRows_AndKeepsTheSelection()
    {
        var table = TestTables.Orders();
        var view = table.DefaultView;
        var source = TestTables.Source(view);
        var selection = new KumikoSelectionModel(source);
        var bob = source.GetItem(1);
        selection.SetSelectedItems(new[] { bob });

        view.Sort = "Qty DESC";

        Assert.Equal(new object?[] { "Carol", "Alice", "Bob" }, source.ColumnValues("Customer"));
        Assert.Same(bob, Assert.Single(selection.SelectedItems));
    }

    [Fact]
    public void AnEditUnderTheViewsSort_MovesTheRow()
    {
        var table = TestTables.Orders();
        var view = table.DefaultView;
        view.Sort = "Qty";
        var source = TestTables.Source(view);

        table.Rows.Find(1)!["Qty"] = 100; // ListChanged.ItemMoved

        Assert.Equal(new object?[] { "Bob", "Carol", "Alice" }, source.ColumnValues("Customer"));
    }

    [Fact]
    public void TheViewsRowFilter_HidesRows()
    {
        var table = TestTables.Orders();
        var view = table.DefaultView;
        var source = TestTables.Source(view);

        view.RowFilter = "Qty > 2";

        Assert.Equal(new object?[] { "Alice", "Carol" }, source.ColumnValues("Customer"));
    }

    [Fact]
    public void ClearAndReload_ResetsTheRows_AndDropsTheSelection()
    {
        var table = TestTables.Orders();
        var source = TestTables.Source(table.DefaultView);
        var selection = new KumikoSelectionModel(source);
        selection.SetSelectedItems(new[] { source.GetItem(0) });

        table.Clear();
        Assert.Equal(0, source.RowCount);
        table.Rows.Add(1, "Alice", 3, 9.5m, DBNull.Value, true);

        Assert.Equal(new object?[] { "Alice" }, source.ColumnValues("Customer"));
        Assert.Empty(selection.SelectedItems); // the reloaded row is a new DataRowView (documented)
    }

    [Fact]
    public void AddNew_ThenEndEdit_AddsTheRowOnce()
    {
        var table = TestTables.Orders();
        var view = table.DefaultView;
        var source = TestTables.Source(view);

        var added = view.AddNew();
        Assert.Equal(4, source.RowCount);
        added["Id"] = 4;
        added["Customer"] = "Dora";
        added.EndEdit(); // the view raises ItemAdded again for the committed row

        Assert.Equal(new object?[] { "Alice", "Bob", "Carol", "Dora" }, source.ColumnValues("Customer"));
    }

    [Fact]
    public void AddNew_ThenCancelEdit_RemovesThePendingRow()
    {
        var table = TestTables.Orders();
        var view = table.DefaultView;
        var source = TestTables.Source(view);

        var added = view.AddNew();
        added.CancelEdit();

        Assert.Equal(3, source.RowCount);
    }

    [Fact]
    public void RemoveItems_DeletesTheRows()
    {
        var table = TestTables.Orders();
        var source = TestTables.Source(table.DefaultView);

        Assert.Equal(KumikoRemoveResult.Removed, source.RemoveItems(new[] { source.GetItem(0) }));

        Assert.Equal(new object?[] { "Bob", "Carol" }, source.ColumnValues("Customer"));
        Assert.Equal(DataRowState.Deleted, table.Rows[0].RowState);
    }

    [Fact]
    public void ReorderRow_IsRefused_AndKeepsTheRows()
    {
        var table = TestTables.Orders();
        var source = TestTables.Source(table.DefaultView);

        Assert.Equal(KumikoReorderResult.NotSupportedSource, source.ReorderRow(0, 2));

        Assert.Equal(new object?[] { "Alice", "Bob", "Carol" }, source.ColumnValues("Customer"));
        Assert.All(table.Rows.Cast<DataRow>(), row => Assert.Equal(DataRowState.Unchanged, row.RowState));
    }

    [Fact]
    public void GridSortFilterGroupAndSummaries_ReadTheCells()
    {
        var table = TestTables.Orders();
        table.Rows.Add(4, "Alice", 2, 1m, DBNull.Value, false);
        var source = TestTables.Source(table.DefaultView);
        var customer = source.Column("Customer");
        var qty = source.Column("Qty");

        source.SetSort(qty, KumikoSortDirection.Descending);
        Assert.Equal(new object?[] { 5, 3, 2, 1 }, source.ColumnValues("Qty"));

        source.SetColumnFilter(customer, new FilterDescription(customer)
        {
            Condition1 = new FilterCondition { TextOperator = TextFilterOperator.Equals, Value = "Alice" },
        });
        Assert.Equal(new object?[] { 3, 2 }, source.ColumnValues("Qty"));
        source.ClearAllFilters();

        source.AddGroupDescription(new GroupDescription("Customer"));
        Assert.True(source.IsGroupingActive);
        Assert.Contains("Alice", source.GetUniqueColumnValues(customer).Select(v => v?.ToString()));

        source.AddTableSummaryRow(new TableSummaryRow
        {
            Name = "Total",
            Position = SummaryPosition.Bottom,
            Columns = { new SummaryColumnDescription("Qty", SummaryType.Sum) },
        });
        Assert.Equal(11d, Convert.ToDouble(source.ComputedBottomSummaries[0].GetRawValue("Qty", SummaryType.Sum)));

        table.Rows.Find(2)!["Qty"] = 10; // a live edit updates the summary
        Assert.Equal(20d, Convert.ToDouble(source.ComputedBottomSummaries[0].GetRawValue("Qty", SummaryType.Sum)));
    }

    [Fact]
    public void NullValues_SortAndFilterWithoutErrors()
    {
        var table = TestTables.Orders();
        var source = TestTables.Source(table.DefaultView);

        source.SetSort(source.Column("Shipped"), KumikoSortDirection.Ascending);

        Assert.Equal(3, source.RowCount);
        Assert.Contains(null, source.ColumnValues("Shipped"));
    }

    [Fact]
    public void Detach_StopsObservingTheView()
    {
        var table = TestTables.Orders();
        var changes = new List<KumikoViewChangeKind>();
        var source = TestTables.Source(table.DefaultView, changes);
        source.Detach();

        table.Rows.Add(4, "Dora", 2, 1m, DBNull.Value, false);
        table.Rows[0]["Customer"] = "Alicia";

        Assert.Empty(changes);
        source.Attach();
        Assert.Equal(4, source.RowCount);
    }

    [Fact]
    [Trait("Category", "Performance")]
    public void ItemAdded_OnALargeView_IsIncremental()
    {
        var table = new DataTable { Locale = System.Globalization.CultureInfo.InvariantCulture };
        table.Columns.Add("Id", typeof(int));
        table.Columns.Add("Name", typeof(string));
        table.BeginLoadData();
        for (int i = 0; i < 100_000; i++) table.Rows.Add(i, "Row " + i);
        table.EndLoadData();
        var changes = new List<KumikoViewChangeKind>();
        var source = TestTables.Source(table.DefaultView, changes);
        table.Rows.Add(-1, "Warm-up");
        changes.Clear();

        var watch = Stopwatch.StartNew();
        table.Rows.Add(100_000, "Last");
        watch.Stop();

        Assert.Equal(new[] { KumikoViewChangeKind.Insert }, changes);
        Assert.Equal(100_002, source.RowCount);
        // The spec's target is 10 ms; the bound leaves room for slow CI machines.
        Assert.True(watch.ElapsedMilliseconds < 250, $"ItemAdded took {watch.ElapsedMilliseconds} ms");
    }
}
