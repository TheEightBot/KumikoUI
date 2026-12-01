using KumikoUI.Core.Export;
using KumikoUI.Core.Models;
using static KumikoUI.Core.Tests.Export.ExportTests;

namespace KumikoUI.Core.Tests.Export;

/// <summary>
/// <see cref="KumikoExportSnapshot.GetRowKind"/> and <see cref="KumikoExportSnapshot.GetRowLevel"/> (#340): the shape of
/// every row, known without reading a value, matches what the enumeration later writes.
/// </summary>
public class ExportRowShapeTests
{
    [Fact]
    public void RowShape_MatchesTheEnumeratedRows_WithoutReadingValues()
    {
        int reads = 0;
        var source = Source();
        source.SetColumns(new[]
        {
            new KumikoColumn { Header = "Name", ValueAccessor = p => { reads++; return ((Person)p).Name; } },
            Col(source, "Salary"),
        });
        source.AddGroupDescription(new GroupDescription("Dept"));
        source.AddGroupSummaryRow(new GroupSummaryRow("sum") { Columns = { new SummaryColumnDescription("Salary", SummaryType.Sum) } });
        source.AddTableSummaryRow(new TableSummaryRow { Name = "t", Position = SummaryPosition.Bottom, Columns = { new SummaryColumnDescription("Salary", SummaryType.Sum) } });

        var snapshot = KumikoExportSnapshot.Create(source);
        var shapes = Enumerable.Range(0, snapshot.TotalRows).Select(i => (snapshot.GetRowKind(i), snapshot.GetRowLevel(i))).ToList();
        Assert.Equal(0, reads);

        var rows = snapshot.Rows.Where(r => r.Kind != KumikoExportRowKind.Header).Select(r => (r.Kind, r.Level)).ToList();
        Assert.Equal(rows, shapes);
        Assert.Equal((KumikoExportRowKind.GroupHeader, 0), shapes[0]);
        Assert.Equal((KumikoExportRowKind.Data, 1), shapes[1]);
        Assert.Equal((KumikoExportRowKind.TableSummary, 0), shapes[^1]);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(5)]
    public void RowShape_OutsideTheRows_Throws(int index)
    {
        var snapshot = KumikoExportSnapshot.Create(Source());
        Assert.Throws<ArgumentOutOfRangeException>(() => snapshot.GetRowKind(index));
        Assert.Throws<ArgumentOutOfRangeException>(() => snapshot.GetRowLevel(index));
    }

    [Fact]
    public void ExportStrings_HaveEnglishDefaults()
    {
        Assert.Equal("(continued)", KumikoStrings.Default.ExportGroupContinued);
        Assert.Equal("Page {page} of {pages}", KumikoStrings.Default.ExportPageFooter);
        Assert.Equal("Page {page}", KumikoStrings.Default.ExportPageFooterWithoutCount);
    }
}
