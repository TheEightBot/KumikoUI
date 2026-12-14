using KumikoUI.Core.Export;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.SkiaSharp.Export;

namespace KumikoUI.SkiaSharp.Tests.Export;

/// <summary>
/// The per-cell callback and the carried cell styles in the PDF exporter (#385), read back through the test-only
/// extractor: text, fill rectangles and their colors, text colors and font sizes.
/// </summary>
[Collection(SkiaRegistrarCollection.Name)]
public class PdfExportingCellTests : IDisposable
{
    public PdfExportingCellTests() => TestFonts.Reset();

    public void Dispose() => SkiaFontRegistrar.Clear();

    private static string Hex(byte r, byte g, byte b) => $"{r:X2}{g:X2}{b:X2}";

    private static KumikoColor Rgb(byte r, byte g, byte b) => KumikoColor.FromRgb(r, g, b);

    [Fact]
    public async Task TheCallbackMasksSkipsAndRewritesCells()
    {
        var options = new KumikoExportOptions
        {
            ExportingCell = cell =>
            {
                if (cell.RowKind == KumikoExportRowKind.Header) cell.Text = cell.Text.ToUpperInvariant();
                if (cell.RowKind != KumikoExportRowKind.Data) return;
                if (cell.Column?.PropertyName == "Customer") cell.Text = new string('*', cell.Text.Length);
                if (cell.Column?.PropertyName == "Region") cell.Skip = true;
                if (cell.Column?.PropertyName == "Amount" && (decimal)cell.Value! > 20m) cell.Text = "N/A";
            },
        };
        var pdf = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(4)), options: options);
        var page = Assert.Single(pdf.Pages);
        Assert.Contains("CUSTOMER", page.Texts);
        Assert.Contains("REGION", page.Texts);
        Assert.Contains(new string('*', "Customer 0001".Length), page.Texts);
        Assert.DoesNotContain("Customer 0001", page.Texts);
        Assert.DoesNotContain("South", page.Texts);
        Assert.DoesNotContain("North", page.Texts);
        Assert.Contains("10.50", page.Texts);
        Assert.Contains("N/A", page.Texts);
        Assert.DoesNotContain("31.50", page.Texts);
    }

    [Fact]
    public async Task GroupHeaderAndSummaryCellsPassThroughTheCallback_WithTheFormatName()
    {
        var source = Pdf.Source(Pdf.Orders(6));
        source.AddGroupDescription(new GroupDescription(nameof(Order.Region)));
        source.AddGroupSummaryRow(new GroupSummaryRow("sum") { Columns = { new SummaryColumnDescription("Amount", SummaryType.Sum) } });
        var kinds = new HashSet<KumikoExportRowKind>();
        var formats = new HashSet<string>();
        var options = new KumikoExportOptions
        {
            ExportingCell = cell =>
            {
                kinds.Add(cell.RowKind);
                formats.Add(cell.FormatName);
                if (cell.RowKind == KumikoExportRowKind.GroupHeader) cell.Text = "Region >> " + cell.Text;
                if (cell.RowKind == KumikoExportRowKind.GroupSummary && cell.Column?.PropertyName == "Amount") cell.Text = "total!";
            },
        };
        var pdf = await Pdf.ExportAsync(source, options: options);
        Assert.Equal(new[] { "PDF" }, formats);
        Assert.Contains(KumikoExportRowKind.GroupHeader, kinds);
        Assert.Contains(KumikoExportRowKind.GroupSummary, kinds);
        var texts = pdf.Pages.SelectMany(p => p.Texts).ToList();
        Assert.Contains(texts, t => t.StartsWith("Region >> ", StringComparison.Ordinal));
        Assert.Equal(3, texts.Count(t => t == "total!"));
    }

    [Fact]
    public async Task ARewrittenGroupHeaderIsRepeatedWithContinued()
    {
        var source = Pdf.Source(Pdf.Orders(300));
        source.AddGroupDescription(new GroupDescription(nameof(Order.Region)));
        var options = new KumikoExportOptions
        {
            ExportingCell = cell =>
            {
                if (cell.RowKind == KumikoExportRowKind.GroupHeader) cell.Text = "Zone " + cell.Text;
            },
        };
        var pdf = await Pdf.ExportAsync(source, options: options);
        Assert.True(pdf.Pages.Count > 1);
        Assert.Contains(pdf.Pages.Skip(1).SelectMany(p => p.Texts), t => t.StartsWith("Zone ", StringComparison.Ordinal) && t.EndsWith("(continued)", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TextChangedInTheCallbackWrapsAndMeasuresLikeTheOriginal()
    {
        var source = Pdf.Source(Pdf.Orders(30), withNotes: true);
        var options = new KumikoExportOptions
        {
            ExportingCell = cell =>
            {
                if (cell.RowKind == KumikoExportRowKind.Data && cell.Column?.PropertyName == "Notes")
                    cell.Text = "A long note that has to wrap onto several lines because the column is narrow";
            },
        };
        var plain = await Pdf.ExportAsync(source, Pdf.Options with { WrapText = true, MeasurePageCount = true });
        // A source belongs to the thread that made it, and this continuation may be on another.
        source = Pdf.Source(Pdf.Orders(30), withNotes: true);
        var wrapped = await Pdf.ExportAsync(source, Pdf.Options with { WrapText = true, MeasurePageCount = true }, options);
        Assert.True(wrapped.Pages.Count > plain.Pages.Count);
        // MeasurePageCount reads the rows twice: the footer's page count still matches the document.
        Assert.Contains(wrapped.Pages[0].Texts, t => t == $"Page 1 of {wrapped.Pages.Count}");
    }

    [Fact]
    public async Task WithoutApplyCellStylesTheStylesAreNotDrawn()
    {
        var options = new KumikoExportOptions
        {
            CellStyleResolver = (_, _) => new KumikoCellStyle { BackgroundColor = Rgb(255, 0, 0), TextColor = Rgb(0, 0, 255) },
            ExportingCell = cell => cell.Style = new KumikoCellStyle { BackgroundColor = Rgb(0, 255, 0) },
        };
        var pdf = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(5)), options: options);
        Assert.All(pdf.Pages[0].Fills, f => Assert.Equal("E6E6E6", f.Color)); // only the header band
        Assert.DoesNotContain(pdf.Pages[0].Fills, f => f.Color is "FF0000" or "00FF00");
        Assert.DoesNotContain(pdf.Pages[0].Items, i => i.Color == "0000FF");
        Assert.Equal("000000", pdf.Pages[0].Find("Customer 0001").Color);
    }

    [Fact]
    public async Task ResolverStylesDrawBackgroundsColorsAndFonts()
    {
        var options = new KumikoExportOptions
        {
            ApplyCellStyles = true,
            CellStyleResolver = (item, column) => column.PropertyName == "Customer" && ((Order)item).Id % 2 == 0
                ? new KumikoCellStyle
                {
                    BackgroundColor = Rgb(255, 0, 0),
                    TextColor = Rgb(0, 0, 255),
                    Font = new KumikoFont(TestFonts.Latin, 12f * 4f / 3f, bold: true),
                }
                : null,
        };
        var pdf = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(6), width: 160f), options: options);
        var page = Assert.Single(pdf.Pages);

        Assert.Equal(3, page.Fills.Count(f => f.Color == "FF0000"));                  // the three even rows
        var styled = page.Find("Customer 0002");
        var plain = page.Find("Customer 0001");
        Assert.Equal("0000FF", styled.Color);
        Assert.Equal("000000", plain.Color);
        Assert.Equal(12f, styled.Size, 0.05f);                                         // 16 grid pixels at the PDF's 0.75 scale
        Assert.Equal(9f, plain.Size, 0.05f);
        // The background sits under the cell's text: the fill is drawn before the text it belongs to.
        var fill = page.Fills.First(f => f.Color == "FF0000");
        Assert.True(styled.X >= fill.X && styled.X <= fill.X + fill.Width);
        Assert.True(fill.Height > 0);
    }

    [Fact]
    public async Task TheRowStyleSitsUnderTheCellStyle()
    {
        var options = new KumikoExportOptions
        {
            ApplyCellStyles = true,
            RowStyleResolver = item => ((Order)item).Id == 2 ? new KumikoRowStyle { BackgroundColor = Rgb(200, 200, 0), TextColor = Rgb(1, 2, 3) } : null,
            CellStyleResolver = (item, column) => ((Order)item).Id == 2 && column.PropertyName == "Region"
                ? new KumikoCellStyle { BackgroundColor = Rgb(0, 200, 0) }
                : null,
        };
        var pdf = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(3)), options: options);
        var page = Assert.Single(pdf.Pages);
        Assert.Equal(3, page.Fills.Count(f => f.Color == "C8C800"));   // Id, Customer and Amount carry the row's color
        Assert.Single(page.Fills, f => f.Color == "00C800");           // the Region cell its own
        Assert.Equal("010203", page.Find("Customer 0002").Color);
        Assert.Equal("010203", page.Find("West").Color);
        Assert.Equal("000000", page.Find("Customer 0001").Color);
    }

    [Fact]
    public async Task TheColumnsOwnCellStyleIsCarried_AndTheCallbackCanClearIt()
    {
        static KumikoSource Make()
        {
            var source = Pdf.Source(Pdf.Orders(3));
            source.Columns.Single(c => c.PropertyName == "Region").CellStyle = new KumikoCellStyle { BackgroundColor = Rgb(0, 100, 200), TextColor = Rgb(9, 9, 9) };
            return source;
        }

        var pdf = await Pdf.ExportAsync(Make(), options: new KumikoExportOptions { ApplyCellStyles = true });
        Assert.Equal(3, pdf.Pages[0].Fills.Count(f => f.Color == "0064C8"));
        Assert.Equal("090909", pdf.Pages[0].Find("North").Color);

        // A source belongs to the thread that made it, and this continuation may be on another.
        var cleared = await Pdf.ExportAsync(Make(), options: new KumikoExportOptions
        {
            ApplyCellStyles = true,
            ExportingCell = cell =>
            {
                if (cell.RowKind == KumikoExportRowKind.Data && cell.Column?.PropertyName == "Region" && cell.DataItem is Order { Id: 1 }) cell.Style = null;
            },
        });
        Assert.Equal(2, cleared.Pages[0].Fills.Count(f => f.Color == "0064C8"));
        Assert.Equal("000000", cleared.Pages[0].Find("South").Color);
    }

    [Fact]
    public async Task AlignmentOfACellStyleOverridesTheColumn()
    {
        var options = new KumikoExportOptions
        {
            ApplyCellStyles = true,
            CellStyleResolver = (_, column) => column.PropertyName == "Amount" ? new KumikoCellStyle { TextAlignment = KumikoTextAlignment.Left } : null,
        };
        var pdf = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(20)), options: options);
        var page = pdf.Pages[0];
        // Left-aligned numbers all start at the same x (right-aligned ones would not).
        Assert.Equal(page.Find("10.50").X, page.Find("105.00").X, 0.01f);
    }

    [Fact]
    public async Task HeaderGroupHeaderAndSummaryCellsCanBeStyled()
    {
        var source = Pdf.Source(Pdf.Orders(6));
        source.AddGroupDescription(new GroupDescription(nameof(Order.Region)));
        source.AddTableSummaryRow(new TableSummaryRow
        {
            Name = "t", Position = SummaryPosition.Bottom,
            Columns = { new SummaryColumnDescription("Amount", SummaryType.Sum) },
        });
        var options = new KumikoExportOptions
        {
            ApplyCellStyles = true,
            IncludeSummaries = true,
            ExportingCell = cell =>
            {
                if (cell.RowKind == KumikoExportRowKind.Header && cell.Column?.PropertyName == "Id")
                    cell.Style = new KumikoCellStyle { BackgroundColor = Rgb(10, 20, 30), TextColor = Rgb(250, 250, 250) };
                if (cell.RowKind == KumikoExportRowKind.GroupHeader)
                    cell.Style = new KumikoCellStyle { BackgroundColor = Rgb(30, 40, 50) };
                if (cell.RowKind == KumikoExportRowKind.TableSummary && cell.Column?.PropertyName == "Amount")
                    cell.Style = new KumikoCellStyle { BackgroundColor = Rgb(60, 70, 80), TextColor = Rgb(5, 6, 7) };
            },
        };
        var pdf = await Pdf.ExportAsync(source, options: options);
        var page = pdf.Pages[0];
        Assert.Single(page.Fills, f => f.Color == "0A141E");
        Assert.Equal(3, page.Fills.Count(f => f.Color == "1E2832"));
        Assert.Single(page.Fills, f => f.Color == "3C4650");
        Assert.Equal("FAFAFA", page.Find("Id").Color);
        Assert.Contains(page.Items, i => i.Color == "050607");
    }

    [Fact]
    public async Task TheHeaderRowKeepsItsCallbackTextOnEveryPage()
    {
        var options = new KumikoExportOptions
        {
            ExportingCell = cell =>
            {
                if (cell.RowKind == KumikoExportRowKind.Header && cell.Column?.PropertyName == "Region") cell.Text = "Zone";
            },
        };
        var pdf = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(150)), options: options);
        Assert.True(pdf.Pages.Count > 1);
        Assert.All(pdf.Pages, p => Assert.Contains("Zone", p.Texts));
        Assert.All(pdf.Pages, p => Assert.DoesNotContain("Region", p.Texts));
    }

    [Fact]
    public async Task ASkippedStyledCellStillPaintsItsBackground()
    {
        var options = new KumikoExportOptions
        {
            ApplyCellStyles = true,
            ExportingCell = cell =>
            {
                if (cell.RowKind != KumikoExportRowKind.Data || cell.Column?.PropertyName != "Region") return;
                cell.Skip = true;
                cell.Style = new KumikoCellStyle { BackgroundColor = Rgb(255, 255, 0) };
            },
        };
        var pdf = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(3)), options: options);
        var page = pdf.Pages[0];
        Assert.Equal(3, page.Fills.Count(f => f.Color == "FFFF00"));
        Assert.DoesNotContain("North", page.Texts);
    }

    [Fact]
    public async Task StyledExportWithColumnBandsKeepsTheLooksPerBand()
    {
        var options = new KumikoExportOptions
        {
            ApplyCellStyles = true,
            CellStyleResolver = (_, column) => column.PropertyName == "Amount" ? new KumikoCellStyle { BackgroundColor = Rgb(1, 1, 255) } : null,
        };
        var source = Pdf.Source(Pdf.Orders(5), width: 400f);
        var pdf = await Pdf.ExportAsync(source, Pdf.Options with { ColumnFitting = KumikoPdfColumnFitting.SplitColumns, RepeatColumns = 1 }, options);
        Assert.True(pdf.Pages.Count > 1);
        Assert.Equal(5, pdf.Pages.SelectMany(p => p.Fills).Count(f => f.Color == "0101FF"));
    }

    [Fact]
    public async Task ReadOnCallerThread_RunsTheCallbackAndResolversOnTheCallingThread()
    {
        int caller = Environment.CurrentManagedThreadId;
        var threads = new HashSet<int>();
        var options = new KumikoExportOptions
        {
            ReadOnCallerThread = true,
            ApplyCellStyles = true,
            CellStyleResolver = (_, _) => { lock (threads) threads.Add(Environment.CurrentManagedThreadId); return null; },
            ExportingCell = _ => { lock (threads) threads.Add(Environment.CurrentManagedThreadId); },
        };
        await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(30)), options: options);
        Assert.Equal(new[] { caller }, threads);
    }

    [Fact]
    public async Task ByDefaultTheCallbackRunsOffTheCallingThread()
    {
        int caller = Environment.CurrentManagedThreadId;
        var threads = new HashSet<int>();
        var options = new KumikoExportOptions
        {
            ExportingCell = _ => { lock (threads) threads.Add(Environment.CurrentManagedThreadId); },
        };
        await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(30)), options: options);
        Assert.DoesNotContain(caller, threads);
    }

    [Fact]
    public async Task ACallbackThatThrowsFailsTheExport()
    {
        var options = new KumikoExportOptions { ExportingCell = _ => throw new InvalidOperationException("boom") };
        await Assert.ThrowsAsync<InvalidOperationException>(() => Pdf.ExportAsync(Pdf.Source(Pdf.Orders(3)), options: options));
    }
}
