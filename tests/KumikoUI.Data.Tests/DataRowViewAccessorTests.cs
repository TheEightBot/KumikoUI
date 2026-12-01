using System.ComponentModel;
using System.Data;
using KumikoUI.Core.Data;

namespace KumikoUI.Data.Tests;

/// <summary>
/// <see cref="KumikoDataRowViewAccessorProvider"/> (#362): reads (<see cref="DBNull"/>, missing columns, deleted and
/// removed rows), writes (conversion, <see cref="DBNull"/>, the table's exceptions, <c>EndEdit</c> and
/// <c>CancelEdit</c>), and registration through <see cref="KumikoDataTable.Use"/>.
/// </summary>
public class DataRowViewAccessorTests
{
    private static KumikoPropertyAccessor Accessor(string name) =>
        KumikoDataRowViewAccessorProvider.Instance.GetAccessor(typeof(DataRowView), name)!;

    [Fact]
    public void GetAccessor_AnswersOnlyForDataRowView()
    {
        var provider = KumikoDataRowViewAccessorProvider.Instance;

        Assert.NotNull(provider.GetAccessor(typeof(DataRowView), "Qty"));
        Assert.Null(provider.GetAccessor(typeof(DataRow), "Qty"));
        Assert.Null(provider.GetAccessor(typeof(string), "Length"));
        Assert.Null(provider.GetAccessor(typeof(DataRowView), ""));
        Assert.Equal(typeof(object), provider.GetAccessor(typeof(DataRowView), "Qty")!.PropertyType);
    }

    [Fact]
    public void Read_ReturnsTheColumnValue_AndNullForDBNull()
    {
        var view = TestTables.Orders().DefaultView;

        Assert.Equal("Alice", Accessor("Customer").GetValue(view[0]));
        Assert.Equal(9.5m, Accessor("Price").GetValue(view[0]));
        Assert.Null(Accessor("Shipped").GetValue(view[2]));
        Assert.Null(Accessor("Paid").GetValue(view[2]));
    }

    [Fact]
    public void Read_MatchesTheColumnNameIgnoringCase()
    {
        var view = TestTables.Orders().DefaultView;

        Assert.Equal("Bob", Accessor("customer").GetValue(view[1]));
    }

    [Fact]
    public void Read_OfAMissingColumn_IsNull()
    {
        var view = TestTables.Orders().DefaultView;

        Assert.Null(Accessor("NoSuchColumn").GetValue(view[0]));
    }

    [Fact]
    public void Read_OfADeletedRow_IsNull_UnlessTheViewShowsOriginalValues()
    {
        var table = TestTables.Orders();
        var view = table.DefaultView;
        var bob = view[1];

        bob.Row.Delete();

        Assert.Null(Accessor("Customer").GetValue(bob));
        var deleted = new DataView(table, "", "", DataViewRowState.Deleted);
        Assert.Equal("Bob", Accessor("Customer").GetValue(deleted[0]));
    }

    [Fact]
    public void Read_OfARowRemovedFromItsTable_IsNull()
    {
        var table = TestTables.Orders();
        var carol = table.DefaultView[2];

        table.Rows.Remove(carol.Row);

        Assert.Null(Accessor("Customer").GetValue(carol));
    }

    [Fact]
    public void Read_ServesEveryTableWithTheSameAccessor()
    {
        var other = new DataTable();
        other.Columns.Add("Customer", typeof(int));
        other.Rows.Add(42);
        var accessor = Accessor("Customer");

        Assert.Equal("Alice", accessor.GetValue(TestTables.Orders().DefaultView[0]));
        Assert.Equal(42, accessor.GetValue(other.DefaultView[0]));
    }

    [Fact]
    public void Write_ConvertsTextToTheColumnType_InTheTableLocale()
    {
        var view = TestTables.Orders().DefaultView;

        Accessor("Qty").SetValue(view[0], "42");
        Accessor("Price").SetValue(view[0], "1,234.50");
        Accessor("Shipped").SetValue(view[0], "2026-03-04");

        Assert.Equal(42, view[0]["Qty"]);
        Assert.Equal(1234.50m, view[0]["Price"]);
        Assert.Equal(new DateTime(2026, 3, 4), view[0]["Shipped"]);
        Assert.False(view[0].IsEdit);
    }

    [Fact]
    public void Write_ConvertsTypedValuesFromEditors()
    {
        var view = TestTables.Orders().DefaultView;

        Accessor("Qty").SetValue(view[0], 7.0); // a numeric editor's double
        Accessor("Price").SetValue(view[0], 3);

        Assert.Equal(7, view[0]["Qty"]);
        Assert.Equal(3m, view[0]["Price"]);
    }

    [Fact]
    public void Write_OfNullOrBlankText_StoresDBNull()
    {
        var view = TestTables.Orders().DefaultView;

        Accessor("Shipped").SetValue(view[0], null);
        Accessor("Price").SetValue(view[0], " ");

        Assert.Equal(DBNull.Value, view[0]["Shipped"]);
        Assert.Equal(DBNull.Value, view[0]["Price"]);
    }

    [Fact]
    public void Write_OfTextThatDoesNotConvert_ThrowsTheConvertersMessage_AndKeepsTheValue()
    {
        var view = TestTables.Orders().DefaultView;

        var ex = Assert.Throws<FormatException>(() => Accessor("Qty").SetValue(view[0], "abc"));

        Assert.False(string.IsNullOrEmpty(ex.Message));
        Assert.Equal(3, view[0]["Qty"]);
        Assert.False(view[0].IsEdit);
    }

    [Fact]
    public void Write_ToAReadOnlyColumn_ThrowsReadOnlyException()
    {
        var table = TestTables.Orders();
        table.Columns["Customer"]!.ReadOnly = true;
        var view = table.DefaultView;

        Assert.Throws<ReadOnlyException>(() => Accessor("Customer").SetValue(view[0], "Zed"));

        Assert.Equal("Alice", view[0]["Customer"]);
        Assert.False(view[0].IsEdit);
    }

    [Fact]
    public void Write_ThatBreaksAConstraint_ThrowsAndCancelsTheEdit()
    {
        var view = TestTables.Orders().DefaultView;

        Assert.Throws<ConstraintException>(() => Accessor("Id").SetValue(view[0], 2)); // primary key is unique

        Assert.Equal(1, view[0]["Id"]);
        Assert.False(view[0].IsEdit);
    }

    [Fact]
    public void Write_OfNullToAColumnThatDoesNotAllowIt_Throws()
    {
        var table = TestTables.Orders();
        table.Columns["Qty"]!.AllowDBNull = false;
        var view = table.DefaultView;

        Assert.Throws<NoNullAllowedException>(() => Accessor("Qty").SetValue(view[0], null));

        Assert.Equal(3, view[0]["Qty"]);
        Assert.False(view[0].IsEdit);
    }

    [Fact]
    public void Write_ToAMissingColumn_Throws()
    {
        var view = TestTables.Orders().DefaultView;

        Assert.Throws<ArgumentException>(() => Accessor("NoSuchColumn").SetValue(view[0], 1));
    }

    [Fact]
    public void Write_RaisesListChangedItemChanged()
    {
        var view = TestTables.Orders().DefaultView;
        var changes = new List<ListChangedEventArgs>();
        view.ListChanged += (_, e) => changes.Add(e);

        Accessor("Qty").SetValue(view[1], 9);

        var change = Assert.Single(changes);
        Assert.Equal(ListChangedType.ItemChanged, change.ListChangedType);
        Assert.Equal(1, change.NewIndex);
    }

    [Fact]
    public void Write_DuringAnEditTheAppBegan_LeavesTheEditOpen()
    {
        var view = TestTables.Orders().DefaultView;
        view[0].BeginEdit();

        Accessor("Qty").SetValue(view[0], 8);

        Assert.True(view[0].IsEdit);
        view[0].CancelEdit();
        Assert.Equal(3, view[0]["Qty"]);
    }

    [Fact]
    public void Write_ToARowAddedWithAddNew_LeavesItPending()
    {
        var view = TestTables.Orders().DefaultView;
        var added = view.AddNew();

        Accessor("Id").SetValue(added, 4);
        Accessor("Customer").SetValue(added, "Dora");

        Assert.True(added.IsNew);
        added.EndEdit();
        Assert.Equal(4, view.Count);
        Assert.Equal("Dora", view.Table!.Rows.Find(4)!["Customer"]);
    }

    [Fact]
    public void Use_RegistersTheProvider_AndIsIdempotent()
    {
        KumikoDataTable.Use();
        KumikoDataTable.Use();
        var view = TestTables.Orders().DefaultView;
        var source = TestTables.Source(view);

        Assert.Equal("Alice", source.GetCellValue(0, source.Column("Customer")));
        Assert.Empty(KumikoColumnMetadataRegistry.GetColumns(typeof(DataRowView)));
    }
}
