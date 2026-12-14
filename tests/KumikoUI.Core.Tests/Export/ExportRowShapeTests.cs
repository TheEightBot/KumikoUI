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

    // ── What the grid shows is what is exported ──

    private sealed class Shift
    {
        public string Team { get; set; } = "";
        public TimeOnly Start { get; set; }
        public DateTime Updated { get; set; }
        public double[] Trend { get; set; } = Array.Empty<double>();
    }

    private static KumikoSource Shifts()
    {
        var source = new KumikoSource { Culture = System.Globalization.CultureInfo.GetCultureInfo("en-US") };
        source.SetColumns(new[]
        {
            new KumikoColumn { PropertyName = nameof(Shift.Team), Header = "Team" },
            new KumikoColumn { PropertyName = nameof(Shift.Start), Header = "Start", ColumnType = KumikoColumnType.Time, Format = null },
            new KumikoColumn { PropertyName = nameof(Shift.Updated), Header = "Updated", ColumnType = KumikoColumnType.DateTime },
            new KumikoColumn { PropertyName = nameof(Shift.Trend), Header = "Trend", ColumnType = KumikoColumnType.Sparkline },
        });
        source.SetItems(new[]
        {
            new Shift { Team = "A", Start = new(8, 5, 30), Updated = new(2026, 1, 2, 3, 4, 5), Trend = new[] { 1d, 9d, 4d } },
            new Shift { Team = "B", Start = new(9, 5, 30), Updated = new(2026, 1, 3, 3, 4, 5), Trend = new[] { 2d } },
        });
        return source;
    }

    [Fact]
    public void DisplayText_IsTheTextOfTheCells_ForEveryColumnType()
    {
        var source = Shifts();
        var row = KumikoExportSnapshot.Create(source).Rows.Skip(1).First();
        for (int c = 0; c < source.Columns.Count; c++)
            Assert.Equal(source.GetCellDisplayText(0, source.Columns[c]), row[c].Text);
        Assert.Equal("3 values, first 1, last 4, low 1, high 9", row[3].Text);
    }

    [Fact]
    public void RawText_OfASparkline_IsItsDescription()
    {
        var row = KumikoExportSnapshot.Create(Shifts(), new KumikoExportOptions { ValueMode = KumikoExportValueMode.RawValue }).Rows.Skip(1).First();
        Assert.Equal("3 values, first 1, last 4, low 1, high 9", row[3].Text);
    }

    [Fact]
    public void ExportingCell_AChangedValue_IsFormattedAsTheGridWould()
    {
        var options = new KumikoExportOptions
        {
            ExportingCell = cell =>
            {
                if (cell.RowKind != KumikoExportRowKind.Data) return;
                if (cell.ColumnIndex == 1) cell.Value = new TimeOnly(10, 15, 59);
                if (cell.ColumnIndex == 3) cell.Value = new[] { 5d, 6d };
            },
        };
        var row = KumikoExportSnapshot.Create(Shifts(), options).Rows.Skip(1).First();
        Assert.Equal(new TimeOnly(10, 15, 59).ToString("t", System.Globalization.CultureInfo.GetCultureInfo("en-US")), row[1].Text);
        Assert.StartsWith("2 values", row[3].Text);
    }

    [Fact]
    public void AGroupedColumnTheGridHides_IsNotExported_UnlessHiddenColumnsAreIncluded()
    {
        var source = Source();
        source.ShowGroupedColumns = false;
        source.SetGroupDescriptions(new[] { new GroupDescription(nameof(Person.Dept)) });
        Assert.False(Col(source, nameof(Person.Dept)).IsShown);

        static string[] Headers(KumikoSource s, KumikoExportOptions o) =>
            KumikoExportSnapshot.Create(s, o).Columns.Select(c => c.Header).ToArray();
        Assert.DoesNotContain("Dept", Headers(source, new KumikoExportOptions()));
        Assert.Contains("Dept", Headers(source, new KumikoExportOptions { IncludeHiddenColumns = true }));
    }

    [Theory]
    [InlineData(KumikoExportRows.Visible)]
    [InlineData(KumikoExportRows.Filtered)]
    public void GroupLayoutColumns_WritesTheKeysOfPinnedRows(KumikoExportRows rows)
    {
        var source = Source();
        source.SetGroupDescriptions(new[] { new GroupDescription(nameof(Person.Dept)) });
        source.Pin(source.GetItem(1), KumikoPinPosition.Top);
        var last = Enumerable.Range(0, source.RowCount).Where(r => !source.IsNonDataRow(r)).Select(source.GetItem).Last();
        source.Pin(last, KumikoPinPosition.Bottom);

        var written = KumikoExportSnapshot.Create(source, new KumikoExportOptions { Rows = rows, GroupLayout = KumikoExportGroupLayout.Columns })
            .Rows.Where(r => r.Kind == KumikoExportRowKind.Data).Select(r => (Key: r[0].Text, ((Person)r.DataItem!).Dept)).ToList();

        Assert.Equal(5, written.Count);
        Assert.All(written, r => Assert.Equal(r.Dept, r.Key));
    }
}
