using System.Globalization;
using System.Xml.Linq;
using KumikoUI.Core.Export;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Export.Excel.Internal;

namespace KumikoUI.Export.Excel.Tests;

[Collection(nameof(XlsxMemoryCollection))]
public class XlsxExportingCellTests
{
    private static readonly XNamespace Ns = Xlsx.Ns;

    private static KumikoColor Rgb(byte r, byte g, byte b) => KumikoColor.FromRgb(r, g, b);

    private static XElement Fill(byte[] workbook, int style)
    {
        var styles = Xlsx.Part(workbook, "xl/styles.xml");
        int fillId = (int)Xlsx.CellFormat(workbook, style).Attribute("fillId")!;
        return styles.Descendants(Ns + "fills").Single().Elements(Ns + "fill").ElementAt(fillId);
    }

    private static string? FillRgb(byte[] workbook, int style) =>
        (string?)Fill(workbook, style).Descendants(Ns + "fgColor").SingleOrDefault()?.Attribute("rgb");

    private static string? FontColor(byte[] workbook, int style) =>
        (string?)Xlsx.Font(workbook, style).Element(Ns + "color")?.Attribute("rgb");

    [Fact]
    public async Task TheCallbackCanSkipMaskAndRewriteCells()
    {
        var options = new KumikoExportOptions
        {
            ExportingCell = cell =>
            {
                if (cell.RowKind != KumikoExportRowKind.Data) return;
                switch (cell.Column?.PropertyName)
                {
                    case "Name": cell.Text = new string('*', cell.Text.Length); break;
                    case "Dept": cell.Skip = true; break;
                    case "Salary" when (decimal)cell.Value! > 1000m: cell.Value = 1000m; break;
                }
            },
        };
        var book = await Xlsx.ExportAsync(Xlsx.Source(), options);
        Xlsx.AssertValid(book);

        var cells = Xlsx.Cells(book);
        Assert.Equal("Name", cells["A1"].Text);
        Assert.Equal("***", cells["A2"].Text);
        Assert.False(cells.ContainsKey("B2"));                 // skipped: nothing written, structure unchanged
        Assert.Equal("1000", cells["C2"].Value);               // a typed number
        Assert.Equal("900", cells["C3"].Value);
        Assert.True(Xlsx.Sheet(book).Descendants(Ns + "dimension").Single().Attribute("ref")!.Value == "A1:E6");
    }

    [Fact]
    public async Task ChangingOnlyTheTextOfATypedCellWritesTextCell()
    {
        var options = new KumikoExportOptions
        {
            ExportingCell = cell =>
            {
                if (cell.RowKind == KumikoExportRowKind.Data && cell.Column?.PropertyName == "Salary") cell.Text = "N/A";
            },
        };
        var book = await Xlsx.ExportAsync(Xlsx.Source(), options);
        Xlsx.AssertValid(book);
        var cell = Xlsx.Cells(book)["C2"];
        Assert.Equal("inlineStr", cell.Type);
        Assert.Equal("N/A", cell.Text);
    }

    [Fact]
    public async Task ChangingTheValueOfADateCellKeepsItTyped()
    {
        var options = new KumikoExportOptions
        {
            ExportingCell = cell =>
            {
                if (cell.RowKind == KumikoExportRowKind.Data && cell.Column?.PropertyName == "Hired") cell.Value = new DateTime(2000, 1, 1);
            },
        };
        var book = await Xlsx.ExportAsync(Xlsx.Source(), options);
        Xlsx.AssertValid(book);
        var cell = Xlsx.Cells(book)["D2"];
        Assert.Null(cell.Type);
        Assert.Equal("36526", cell.Value);
        Assert.Equal("yyyy\"-\"mm\"-\"dd", Xlsx.NumberFormat(book, cell.Style));
    }

    [Fact]
    public async Task DisplayTextModeWritesTheChangedText()
    {
        var options = new KumikoExportOptions
        {
            ValueMode = KumikoExportValueMode.DisplayText,
            ExportingCell = cell =>
            {
                if (cell.RowKind == KumikoExportRowKind.Data && cell.Column?.PropertyName == "Name") cell.Text = "x";
            },
        };
        var book = await Xlsx.ExportAsync(Xlsx.Source(), options);
        Assert.Equal("x", Xlsx.Cells(book)["A2"].Text);
    }

    [Fact]
    public async Task HeaderGroupAndSummaryRowsPassThroughTheCallback()
    {
        var source = Xlsx.Source();
        source.AddGroupDescription(new GroupDescription("Dept"));
        source.AddGroupSummaryRow(new GroupSummaryRow("sum") { Columns = { new SummaryColumnDescription("Salary", SummaryType.Sum) } });
        source.AddTableSummaryRow(new TableSummaryRow
        {
            Name = "t", Position = SummaryPosition.Bottom,
            Columns = { new SummaryColumnDescription("Salary", SummaryType.Sum) },
        });
        var kinds = new List<KumikoExportRowKind>();
        var formats = new HashSet<string>();
        var options = new KumikoExportOptions
        {
            ExportingCell = cell =>
            {
                formats.Add(cell.FormatName);
                if (cell.ColumnIndex == 0) kinds.Add(cell.RowKind);
                if (cell.RowKind == KumikoExportRowKind.Header) cell.Text = cell.Text.ToUpperInvariant();
                if (cell.RowKind == KumikoExportRowKind.TableSummary && cell.Column?.PropertyName == "Salary") cell.Skip = true;
            },
        };
        var book = await Xlsx.ExportAsync(source, options);
        Xlsx.AssertValid(book);
        Assert.Equal(new[] { "Excel" }, formats);
        Assert.Contains(KumikoExportRowKind.GroupHeader, kinds);
        Assert.Contains(KumikoExportRowKind.GroupSummary, kinds);
        Assert.Equal(KumikoExportRowKind.TableSummary, kinds[^1]);
        var cells = Xlsx.Cells(book);
        Assert.Equal("NAME", cells["A1"].Text);
        // The table summary is the last row (header, 2 groups, 5 items, 2 group summaries, 1 table summary: row 11) and its
        // only value cell, the sum, was skipped: the row stays, without a cell.
        var last = Xlsx.Sheet(book).Descendants(Ns + "row").Last();
        Assert.Equal("11", (string)last.Attribute("r")!);
        Assert.Empty(last.Elements(Ns + "c"));
    }

    [Fact]
    public async Task WithoutApplyCellStylesNoStyleIsWritten_AndTheStylesPartComesFirst()
    {
        var options = new KumikoExportOptions
        {
            CellStyleResolver = (_, _) => new KumikoCellStyle { BackgroundColor = Rgb(255, 0, 0) },
            ExportingCell = cell => cell.Style = new KumikoCellStyle { BackgroundColor = Rgb(0, 255, 0) },
        };
        var plain = await Xlsx.ExportAsync(Xlsx.Source());
        var book = await Xlsx.ExportAsync(Xlsx.Source(), options);
        Assert.Equal(Xlsx.PartNames(plain), Xlsx.PartNames(book));
        Assert.Equal(Xlsx.Part(plain, "xl/styles.xml").ToString(), Xlsx.Part(book, "xl/styles.xml").ToString());
        Assert.Equal(Xlsx.Sheet(plain).ToString(), Xlsx.Sheet(book).ToString());
    }

    [Fact]
    public async Task ResolverStylesBecomeFillsAndFonts()
    {
        var red = new KumikoCellStyle { BackgroundColor = Rgb(255, 0, 0), TextColor = Rgb(255, 255, 255), Font = new KumikoFont("Arial", 16, bold: true, italic: true) };
        var options = new KumikoExportOptions
        {
            ApplyCellStyles = true,
            CellStyleResolver = (item, column) => column.PropertyName == "Salary" && ((Person)item).Salary > 1000m ? red : null,
        };
        var book = await Xlsx.ExportAsync(Xlsx.Source(), options);
        Xlsx.AssertValid(book);

        var cells = Xlsx.Cells(book);
        var styled = cells["C2"];   // Ada 1200.5
        Assert.Equal("FFFF0000", FillRgb(book, styled.Style));
        Assert.Equal("FFFFFFFF", FontColor(book, styled.Style));
        var font = Xlsx.Font(book, styled.Style);
        Assert.NotNull(font.Element(Ns + "b"));
        Assert.NotNull(font.Element(Ns + "i"));
        Assert.Equal("Arial", (string)font.Element(Ns + "name")!.Attribute("val")!);
        Assert.Equal("12", (string)font.Element(Ns + "sz")!.Attribute("val")!);        // 16 px is 12 pt
        Assert.Equal("#,##0.00", Xlsx.NumberFormat(book, styled.Style));                // the number format stays
        Assert.Equal("right", (string)Xlsx.CellFormat(book, styled.Style).Element(Ns + "alignment")!.Attribute("horizontal")!);

        Assert.True(cells["C3"].Style != styled.Style);  // 900: not styled
        Assert.Null(FillRgb(book, cells["C3"].Style));
        Assert.Equal(cells["A2"].Style, cells["A3"].Style);

        // The style sheet follows the sheet in the package.
        var names = Xlsx.PartNames(book).ToList();
        Assert.True(names.IndexOf("xl/styles.xml") > names.IndexOf("xl/worksheets/sheet1.xml"));
    }

    [Fact]
    public async Task EqualStylesShareOneCellFormat()
    {
        var options = new KumikoExportOptions
        {
            ApplyCellStyles = true,
            // A new instance for every cell: equal values must still map to one format.
            CellStyleResolver = (item, column) => new KumikoCellStyle { BackgroundColor = Rgb(10, 20, 30) },
        };
        var plain = await Xlsx.ExportAsync(Xlsx.Source());
        var book = await Xlsx.ExportAsync(Xlsx.Source(), options);
        var count = Xlsx.Part(book, "xl/styles.xml").Descendants(Ns + "cellXfs").Single().Elements(Ns + "xf").Count();
        var plainCount = Xlsx.Part(plain, "xl/styles.xml").Descendants(Ns + "cellXfs").Single().Elements(Ns + "xf").Count();
        Assert.True(count <= plainCount + 12, $"{count} cell formats against {plainCount} without styles");
        var fills = Xlsx.Part(book, "xl/styles.xml").Descendants(Ns + "fills").Single().Elements(Ns + "fill").Count();
        Assert.Equal(3, fills);
    }

    [Fact]
    public async Task RowStyleSitsUnderTheCellStyle()
    {
        var options = new KumikoExportOptions
        {
            ApplyCellStyles = true,
            RowStyleResolver = item => ((Person)item).Active ? null : new KumikoRowStyle { BackgroundColor = Rgb(200, 200, 200), TextColor = Rgb(1, 2, 3) },
            CellStyleResolver = (item, column) => column.PropertyName == "Name" ? new KumikoCellStyle { BackgroundColor = Rgb(0, 0, 255) } : null,
        };
        var book = await Xlsx.ExportAsync(Xlsx.Source(), options);
        Xlsx.AssertValid(book);
        var cells = Xlsx.Cells(book);
        // Bob is inactive: the row's gray on the cells, the cell's own blue on its name, the row's text color on both.
        Assert.Equal("FFC8C8C8", FillRgb(book, cells["B3"].Style));
        Assert.Equal("FF0000FF", FillRgb(book, cells["A3"].Style));
        Assert.Equal("FF010203", FontColor(book, cells["A3"].Style));
        Assert.Null(FillRgb(book, cells["B2"].Style));   // Ada is active
    }

    [Fact]
    public async Task TheColumnsOwnCellStyleIsCarried()
    {
        var source = Xlsx.Source();
        source.Columns.Single(c => c.PropertyName == "Dept").CellStyle = new KumikoCellStyle { TextColor = Rgb(9, 8, 7), TextAlignment = KumikoTextAlignment.Center };
        var book = await Xlsx.ExportAsync(source, new KumikoExportOptions { ApplyCellStyles = true });
        Xlsx.AssertValid(book);
        var cell = Xlsx.Cells(book)["B2"];
        Assert.Equal("FF090807", FontColor(book, cell.Style));
        Assert.Equal("center", (string)Xlsx.CellFormat(book, cell.Style).Element(Ns + "alignment")!.Attribute("horizontal")!);
    }

    [Fact]
    public async Task LeftAlignmentOverridesTheColumnsRightAlignment()
    {
        var options = new KumikoExportOptions
        {
            ApplyCellStyles = true,
            CellStyleResolver = (_, column) => column.PropertyName == "Salary" ? new KumikoCellStyle { TextAlignment = KumikoTextAlignment.Left } : null,
        };
        var book = await Xlsx.ExportAsync(Xlsx.Source(), options);
        Xlsx.AssertValid(book);
        Assert.Equal("left", (string)Xlsx.CellFormat(book, Xlsx.Cells(book)["C2"].Style).Element(Ns + "alignment")!.Attribute("horizontal")!);
    }

    [Fact]
    public async Task ASkippedCellKeepsItsStyle_AsAnEmptyStyledCell()
    {
        var options = new KumikoExportOptions
        {
            ApplyCellStyles = true,
            ExportingCell = cell =>
            {
                if (cell.RowKind != KumikoExportRowKind.Data || cell.Column?.PropertyName != "Dept") return;
                cell.Skip = true;
                cell.Style = new KumikoCellStyle { BackgroundColor = Rgb(255, 255, 0) };
            },
        };
        var book = await Xlsx.ExportAsync(Xlsx.Source(), options);
        Xlsx.AssertValid(book);
        var cell = Xlsx.Cells(book)["B2"];
        Assert.Null(cell.Value);
        Assert.Null(cell.Text);
        Assert.Equal("FFFFFF00", FillRgb(book, cell.Style));
    }

    [Fact]
    public async Task HeaderAndSummaryCellsCanBeStyled_OverTheGridColors()
    {
        var source = Xlsx.Source();
        source.AddTableSummaryRow(new TableSummaryRow
        {
            Name = "t", Position = SummaryPosition.Bottom,
            Columns = { new SummaryColumnDescription("Salary", SummaryType.Sum) },
        });
        var options = new KumikoExportOptions
        {
            ApplyCellStyles = true,
            IncludeSummaries = true,
            ExportingCell = cell =>
            {
                if (cell.RowKind == KumikoExportRowKind.Header && cell.ColumnIndex == 0)
                    cell.Style = new KumikoCellStyle { BackgroundColor = Rgb(1, 1, 1), TextColor = Rgb(250, 250, 250) };
                if (cell.RowKind == KumikoExportRowKind.TableSummary && cell.Column?.PropertyName == "Salary")
                    cell.Style = new KumikoCellStyle { BackgroundColor = Rgb(0, 128, 0) };
            },
        };
        var book = await Xlsx.ExportAsync(source, options, new KumikoXlsxOptions { UseGridColors = true });
        Xlsx.AssertValid(book);
        var cells = Xlsx.Cells(book);
        Assert.Equal("FF010101", FillRgb(book, cells["A1"].Style));
        Assert.Equal("FFFAFAFA", FontColor(book, cells["A1"].Style));
        Assert.NotNull(Xlsx.Font(book, cells["A1"].Style).Element(Ns + "b"));   // the header's bold stays
        Assert.NotEqual(FillRgb(book, cells["A1"].Style), FillRgb(book, cells["B1"].Style));
        var last = cells.Keys.Where(k => k.StartsWith('C')).OrderBy(k => int.Parse(k[1..], CultureInfo.InvariantCulture)).Last();
        Assert.Equal("FF008000", FillRgb(book, cells[last].Style));
    }

    [Fact]
    public async Task AThousandStyledRowsValidate_AndSharePerStyleFormats()
    {
        var people = Enumerable.Range(0, 1000).Select(i => new Person { Name = "n" + i, Dept = "d", Salary = i, Hired = DateTime.Today, Active = i % 2 == 0 }).ToList();
        var options = new KumikoExportOptions
        {
            ApplyCellStyles = true,
            CellStyleResolver = (item, column) => ((Person)item).Salary % 3 == 0 ? new KumikoCellStyle { BackgroundColor = Rgb(255, 200, 200) } : null,
        };
        var book = await Xlsx.ExportAsync(Xlsx.Source(people), options);
        Xlsx.AssertValid(book);
        var count = Xlsx.Part(book, "xl/styles.xml").Descendants(Ns + "cellXfs").Single().Elements(Ns + "xf").Count();
        Assert.True(count < 40, $"{count} cell formats");
    }

    [Fact]
    public async Task ManyDistinctFontColorsStopAtTheFontLimit_AndTheWorkbookStaysValid()
    {
        // More distinct text colors than Excel's 512 fonts: the cells past the limit keep the look of their column.
        int rows = 700;
        var people = Enumerable.Range(0, rows).Select(i => new Person { Name = "n" + i, Salary = i, Hired = DateTime.Today }).ToList();
        var options = new KumikoExportOptions
        {
            ApplyCellStyles = true,
            CellStyleResolver = (item, column) => column.PropertyName == "Name"
                ? new KumikoCellStyle { TextColor = KumikoColor.FromRgb((byte)(((Person)item).Salary / 256), (byte)(((Person)item).Salary % 256), 7) }
                : null,
        };
        var book = await Xlsx.ExportAsync(Xlsx.Source(people), options);
        Xlsx.AssertValid(book);

        var fonts = Xlsx.Part(book, "xl/styles.xml").Descendants(Ns + "fonts").Single();
        int count = fonts.Elements(Ns + "font").Count();
        Assert.Equal(512, count);
        Assert.Equal(count, (int)fonts.Attribute("count")!);
        var cells = Xlsx.Cells(book);
        Assert.Equal("n0", cells["A2"].Text);
        Assert.Equal("FF000007", FontColor(book, cells["A2"].Style));
        // The last rows ran past the limit: plain.
        Assert.Null(FontColor(book, cells["A" + (rows + 1)].Style));
    }

    [Fact]
    public void TheCellFormatLimitFallsBackToTheBaseFormat()
    {
        var styles = new XlsxStyles(new KumikoXlsxOptions(), new XlsxStyleLimits(MaxFonts: 512, MaxCellFormats: 6, MaxFills: 64_000));
        int start = styles.CellFormatCount;
        var results = new List<int>();
        for (int i = 0; i < 10; i++)
            results.Add(styles.Derive(0, new KumikoCellStyle { BackgroundColor = Rgb((byte)(i + 1), 0, 0) }));
        Assert.Equal(6, styles.CellFormatCount);
        Assert.True(styles.LimitReached);
        Assert.Equal(Enumerable.Range(start, 6 - start), results.Take(6 - start));
        Assert.All(results.Skip(6 - start), r => Assert.Equal(0, r));

        // A style seen again gets the same answer, fallback included.
        Assert.Equal(results[0], styles.Derive(0, new KumikoCellStyle { BackgroundColor = Rgb(1, 0, 0) }));
        Assert.Equal(0, styles.Derive(0, new KumikoCellStyle { BackgroundColor = Rgb(10, 0, 0) }));
        Assert.Equal(6, styles.CellFormatCount);
    }

    [Fact]
    public void TheFillLimitFallsBackWithoutAddingAFill()
    {
        var styles = new XlsxStyles(new KumikoXlsxOptions(), new XlsxStyleLimits(MaxFonts: 512, MaxCellFormats: 64_000, MaxFills: 4));
        for (int i = 0; i < 10; i++) styles.Derive(0, new KumikoCellStyle { BackgroundColor = Rgb((byte)(i + 1), 0, 0) });
        Assert.Equal(4, styles.FillCount);
        Assert.True(styles.LimitReached);
    }

    [Fact]
    public void TheFontLimitFallsBackWithoutAddingAFont()
    {
        var styles = new XlsxStyles(new KumikoXlsxOptions(), new XlsxStyleLimits(MaxFonts: 4, MaxCellFormats: 64_000, MaxFills: 64_000));
        for (int i = 0; i < 10; i++) styles.Derive(0, new KumikoCellStyle { TextColor = Rgb((byte)(i + 1), 0, 0), BackgroundColor = Rgb(9, 9, 9) });
        Assert.Equal(4, styles.FontCount);
        Assert.True(styles.LimitReached);
        // Nothing half-added: the fill of a style that fell back is not left behind.
        Assert.Equal(3, styles.FillCount);
    }

    [Fact]
    public void AStyleWithoutOverridesDerivesNothingNew()
    {
        var styles = new XlsxStyles(new KumikoXlsxOptions());
        int before = styles.CellFormatCount;
        Assert.Equal(0, styles.Derive(0, new KumikoCellStyle()));
        Assert.Equal(before, styles.CellFormatCount);
    }

    [Fact]
    public async Task ReadOnCallerThreadWorksWithStyles()
    {
        int caller = Environment.CurrentManagedThreadId;
        bool onCaller = true;
        var options = new KumikoExportOptions
        {
            ReadOnCallerThread = true,
            ApplyCellStyles = true,
            CellStyleResolver = (_, _) => new KumikoCellStyle { BackgroundColor = Rgb(1, 2, 3) },
            ExportingCell = cell => { if (Environment.CurrentManagedThreadId != caller) onCaller = false; },
        };
        var book = await Xlsx.ExportAsync(Xlsx.Source(), options);
        Xlsx.AssertValid(book);
        Assert.True(onCaller);
    }

    [Fact]
    public async Task ForwardOnlyStreamsStillGetAValidWorkbook()
    {
        var stream = new ForwardOnlyStream();
        await Xlsx.Source().ExportToExcelAsync(stream, new KumikoExportOptions
        {
            ApplyCellStyles = true,
            CellStyleResolver = (_, _) => new KumikoCellStyle { TextColor = Rgb(5, 5, 5) },
        });
        Xlsx.AssertValid(stream.ToArray());
        Assert.False(stream.Disposed);
    }

    [Fact]
    public async Task HundredThousandRowsByTenColumnsWithACallbackAndStyles_StayWithinTheStreamingMemoryBound()
    {
        const int rows = 100_000;
        var items = Enumerable.Range(0, rows).Select(i => new Person { Name = "Person " + i, Dept = "Dept " + i % 50, Salary = i * 1.25m, Hired = new DateTime(2020, 1, 1).AddDays(i % 1000), Active = i % 2 == 0 }).ToList();
        // A source belongs to the thread that creates it, and the test continues on another one after an await.
        KumikoSource Make()
        {
            var source = new KumikoSource { Culture = CultureInfo.InvariantCulture };
            var columns = new List<KumikoColumn>();
            for (int c = 0; c < 10; c++)
            {
                int k = c % 5;
                columns.Add(new KumikoColumn
                {
                    Header = "C" + c,
                    Format = k switch { 2 => "N2", 3 => "yyyy-MM-dd", _ => null },
                    ValueAccessor = k switch
                    {
                        0 => i => ((Person)i).Name,
                        1 => i => ((Person)i).Dept,
                        2 => i => ((Person)i).Salary,
                        3 => i => ((Person)i).Hired,
                        _ => i => ((Person)i).Active,
                    },
                });
            }

            source.SetColumns(columns);
            source.SetItems(items);
            return source;
        }

        var red = new KumikoCellStyle { BackgroundColor = Rgb(255, 0, 0), TextColor = Rgb(255, 255, 255) };
        var bold = new KumikoCellStyle { Font = new KumikoFont("Arial", 14, bold: true) };
        long calls = 0;
        var options = new KumikoExportOptions
        {
            ApplyCellStyles = true,
            CellStyleResolver = (item, column) => ((Person)item).Active ? red : null,
            RowStyleResolver = item => null,
            ExportingCell = cell =>
            {
                calls++;
                if (cell.RowKind == KumikoExportRowKind.Data && cell.ColumnIndex % 5 == 0) cell.Text = "***";
                else if (cell.RowKind == KumikoExportRowKind.Data && cell.ColumnIndex % 5 == 1) cell.Style = bold;
            },
        };

        long baseline = GC.GetTotalMemory(true);
        long peak = 0;
        var counting = new ForwardOnlyStream { Keep = false };
        await Make().ExportToExcelAsync(counting, options,
            progress: new SyncProgress(_ => peak = Math.Max(peak, GC.GetTotalMemory(true))));
        Assert.Equal((long)(rows + 1) * 10, calls);
        Assert.True(counting.BytesWritten > 1_000_000, $"output was {counting.BytesWritten} bytes");
        Assert.True(peak - baseline < 60_000_000, $"peak {peak - baseline} above the baseline");
        Assert.True(GC.GetTotalMemory(true) - baseline < 8_000_000, "memory retained after the export");

        // The callback adds no allocation per cell: the same export without it allocates about the same.
        long Allocated(KumikoExportOptions? o)
        {
            var source = Make();
            long before = GC.GetTotalAllocatedBytes(true);
            source.ExportToExcelAsync(new ForwardOnlyStream { Keep = false }, o).GetAwaiter().GetResult();
            return GC.GetTotalAllocatedBytes(true) - before;
        }

        long plain = await Task.Run(() => Allocated(new KumikoExportOptions()));
        long hooked = await Task.Run(() => Allocated(options));
        // 1,000,010 callbacks: well under one byte each on average once the styles and fonts are made.
        Assert.True(hooked - plain < 2_000_000, $"the callback and styles added {hooked - plain} bytes");
    }

    private sealed class SyncProgress(Action<KumikoExportProgress> action) : IProgress<KumikoExportProgress>
    {
        public void Report(KumikoExportProgress value) => action(value);
    }
}
