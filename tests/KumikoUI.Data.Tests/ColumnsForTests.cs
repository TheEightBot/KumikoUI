using System.Data;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Data.Tests;

/// <summary><see cref="KumikoDataTable.ColumnsFor"/> (#362): the <see cref="DataColumn"/> to <see cref="KumikoColumn"/> mapping.</summary>
public class ColumnsForTests
{
    private static DataTable Schema()
    {
        var table = new DataTable();
        table.Columns.Add("Id", typeof(int)).ReadOnly = true;
        table.Columns.Add("Name", typeof(string)).Caption = "Full name";
        table.Columns.Add("Count", typeof(long));
        table.Columns.Add("Price", typeof(decimal));
        table.Columns.Add("Ratio", typeof(double));
        table.Columns.Add("Active", typeof(bool)).AllowDBNull = false;
        table.Columns.Add("Approved", typeof(bool));
        table.Columns.Add("Created", typeof(DateTime));
        table.Columns.Add("Day", typeof(DateOnly));
        table.Columns.Add("Duration", typeof(TimeSpan));
        table.Columns.Add("Key", typeof(Guid));
        table.Columns.Add("Anything", typeof(object));
        table.Columns.Add("Photo", typeof(byte[]));
        table.Columns.Add("Total", typeof(decimal), "Price * Count");
        table.Columns.Add("Internal", typeof(string)).ColumnMapping = MappingType.Hidden;
        return table;
    }

    private static KumikoColumn For(string name) =>
        KumikoDataTable.ColumnsFor(Schema()).Single(c => c.PropertyName == name);

    [Fact]
    public void OneColumnPerDataColumn_InOrder_SkippingBinaryData()
    {
        var columns = KumikoDataTable.ColumnsFor(Schema());

        Assert.Equal(
            new[] { "Id", "Name", "Count", "Price", "Ratio", "Active", "Approved", "Created", "Day", "Duration", "Key", "Anything", "Total", "Internal" },
            columns.Select(c => c.PropertyName));
        Assert.All(columns, c => Assert.Equal(c.PropertyName, c.Key));
    }

    [Fact]
    public void CaptionIsTheHeader()
    {
        Assert.Equal("Full name", For("Name").Header);
        Assert.Equal("Count", For("Count").Header); // the caption defaults to the column name
    }

    [Theory]
    [InlineData("Name", KumikoColumnType.Text)]
    [InlineData("Count", KumikoColumnType.Numeric)]
    [InlineData("Price", KumikoColumnType.Numeric)]
    [InlineData("Active", KumikoColumnType.Boolean)]
    [InlineData("Created", KumikoColumnType.DateTime)]
    [InlineData("Day", KumikoColumnType.Date)]
    [InlineData("Duration", KumikoColumnType.Time)]
    [InlineData("Key", KumikoColumnType.Text)]
    [InlineData("Anything", KumikoColumnType.Text)]
    public void DataTypePicksTheColumnType(string name, KumikoColumnType expected)
    {
        Assert.Equal(expected, For(name).ColumnType);
    }

    [Fact]
    public void Numbers_AreRightAligned_WithNumberFormats()
    {
        Assert.Equal("N0", For("Id").Format);
        Assert.Equal("N0", For("Count").Format);
        Assert.Equal("N2", For("Price").Format);
        Assert.Equal("N2", For("Ratio").Format);
        Assert.Equal(KumikoTextAlignment.Right, For("Price").TextAlignment);
        Assert.Null(For("Name").Format);
    }

    [Fact]
    public void BooleansThatAllowDBNull_AreThreeState()
    {
        Assert.True(For("Approved").IsThreeState);
        Assert.False(For("Active").IsThreeState);
    }

    [Fact]
    public void ReadOnlyAndComputedColumns_AreReadOnly()
    {
        Assert.True(For("Id").IsReadOnly);
        Assert.True(For("Total").IsReadOnly);
        Assert.False(For("Name").IsReadOnly);
    }

    [Fact]
    public void HiddenColumns_AreNotVisible()
    {
        Assert.False(For("Internal").IsVisible);
        Assert.True(For("Name").IsVisible);
    }

    [Fact]
    public void NullTable_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => KumikoDataTable.ColumnsFor(null!));
    }
}
