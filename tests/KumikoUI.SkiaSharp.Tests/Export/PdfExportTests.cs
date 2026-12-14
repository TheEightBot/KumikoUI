using System.Text;
using KumikoUI.Core.Export;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.SkiaSharp.Export;
using SkiaSharp;

namespace KumikoUI.SkiaSharp.Tests.Export;

/// <summary>
/// The PDF exporter (#340), read back with a test-only text extractor: the file, the page count, the repeated header,
/// footer and group headers, column fitting, fonts, alignment, wrapping, and the async contract.
/// </summary>
[Collection(SkiaRegistrarCollection.Name)]
public class PdfExportTests : IDisposable
{
    public PdfExportTests() => TestFonts.Reset();

    public void Dispose() => SkiaFontRegistrar.Clear();

    // ── The file ────────────────────────────────────────────────

    [Fact]
    public async Task Output_IsAPdf_WrittenToANonSeekableStream_ThatIsLeftOpen()
    {
        var source = Pdf.Source(Pdf.Orders(5));
        var stream = new ForwardOnlyStream();

        await source.ExportToPdfAsync(stream, pdf: Pdf.Options);

        byte[] bytes = stream.ToArray();
        Assert.False(stream.Disposed);
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
        Assert.Contains("%%EOF", Encoding.ASCII.GetString(bytes, bytes.Length - 16, 16));
        var page = Assert.Single(PdfTextExtractor.Read(bytes).Pages);
        Assert.Equal(new[] { "Id", "Customer", "Region", "Amount" }, page.Texts.Skip(1).Take(4));
        Assert.Contains("Customer 0003", page.Texts);
        Assert.Contains("31.50", page.Texts);
    }

    [Fact]
    public void Exporter_DescribesItsFormat()
    {
        IKumikoExporter exporter = new KumikoPdfExporter();
        Assert.Equal("PDF", exporter.FormatName);
        Assert.Equal(".pdf", exporter.FileExtension);
        Assert.Equal("application/pdf", exporter.MediaType);
    }

    [Fact]
    public async Task NoRows_StillWritesOnePageWithTheHeaderRow()
    {
        var pdf = await Pdf.ExportAsync(Pdf.Source([]));

        var page = Assert.Single(pdf.Pages);
        Assert.Contains("Customer", page.Texts);
        Assert.Contains("Page 1 of 1", page.Texts);
    }

    [Fact]
    public async Task Metadata_IsWrittenIntoTheDocument()
    {
        var options = Pdf.Options with { Metadata = new KumikoPdfMetadata { Title = "Orders Report", Author = "Accounts" } };

        var pdf = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(2)), options);

        string raw = Encoding.Latin1.GetString(pdf.Bytes);
        Assert.Contains("Orders Report", raw);
        Assert.Contains("Accounts", raw);
    }

    // ── Pages ───────────────────────────────────────────────────

    [Fact]
    public async Task PageCount_MatchesThePredictionForFixedRowHeight()
    {
        const int rows = 500;
        var pdf = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(rows)));

        // The prediction from the font metrics alone: A4 portrait, 36 pt margins, the footer line and its gap, the header
        // row, rows of one line plus 2.5 pt padding above and below.
        float line = LineHeight(Pdf.Style.CellFont);
        float rowHeight = Math.Max(line, LineHeight(Pdf.Style.SummaryFont)) + 5f;
        float headerHeight = LineHeight(Pdf.Style.HeaderFont) + 5f;
        float body = 841.89f - 2 * 36f - (LineHeight(Pdf.Style.PageTextFont) + 6f);
        int perPage = (int)Math.Floor((body - headerHeight) / rowHeight);
        int expected = (rows + perPage - 1) / perPage;

        Assert.Equal(expected, pdf.Pages.Count);
        Assert.All(pdf.Pages.SkipLast(1), p => Assert.Equal(perPage, DataRows(p)));
        Assert.Equal(rows - perPage * (expected - 1), DataRows(pdf.Pages[^1]));
    }

    [Fact]
    public async Task HeaderAndFooter_RepeatOnEveryPage_WithTheirPlaceholders()
    {
        var options = Pdf.Options with
        {
            Header = "{title} report",
            Metadata = new KumikoPdfMetadata { Title = "Q3" },
        };

        var pdf = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(300)), options);

        Assert.True(pdf.Pages.Count > 2);
        for (int i = 0; i < pdf.Pages.Count; i++)
        {
            var texts = pdf.Pages[i].Texts;
            Assert.Contains("Q3 report", texts);
            Assert.Contains($"Page {i + 1} of {pdf.Pages.Count}", texts);
            Assert.Contains("Customer", texts); // the column header row
        }
    }

    [Fact]
    public async Task ColumnHeader_IsOnlyOnTheFirstPage_WithoutRepeatHeader()
    {
        var pdf = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(300)), Pdf.Options with { RepeatHeader = false });

        Assert.Contains("Customer", pdf.Pages[0].Texts);
        Assert.All(pdf.Pages.Skip(1), p => Assert.DoesNotContain("Customer", p.Texts));
    }

    [Fact]
    public async Task Footer_CanBeChangedOrTurnedOff()
    {
        var custom = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(3)), Pdf.Options with { Footer = "{page}/{pages}" });
        Assert.Contains("1/1", custom.Pages[0].Texts);

        var none = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(3)), Pdf.Options with { Footer = "" });
        Assert.DoesNotContain(none.Pages[0].Texts, t => t.StartsWith("Page", StringComparison.Ordinal));
    }

    [Fact]
    public async Task DefaultFooter_IsLocalizedThroughTheStringsTable()
    {
        var source = Pdf.Source(Pdf.Orders(3));
        source.Strings = KumikoStrings.Default with { ExportPageFooter = "Seite {page} von {pages}" };

        var pdf = await Pdf.ExportAsync(source);

        Assert.Contains("Seite 1 von 1", pdf.Pages[0].Texts);
    }

    [Fact]
    public async Task GroupHeaders_RepeatWithContinued_WhenAGroupRunsOntoTheNextPage()
    {
        var source = Pdf.Source(Pdf.Orders(240));
        source.AddGroupDescription(new GroupDescription(nameof(Order.Region)));

        var pdf = await Pdf.ExportAsync(source);

        Assert.True(pdf.Pages.Count > 2);
        // Every page after the first starts inside a group (80 rows a group, fewer rows a page): right after the column
        // header comes the open group's header with "(continued)".
        foreach (var page in pdf.Pages.Skip(1))
        {
            var texts = page.Texts.ToList();
            int header = texts.IndexOf("Amount");
            Assert.Matches(@"^Region: (North|South|West) \(80\) \(continued\)$", texts[header + 1]);
        }

        // Every group's header is printed once without "(continued)".
        var all = pdf.Pages.SelectMany(p => p.Texts).ToList();
        Assert.Equal(3, all.Count(t => t.StartsWith("Region: ", StringComparison.Ordinal) && !t.EndsWith("(continued)", StringComparison.Ordinal)));
        Assert.Equal($"Page {pdf.Pages.Count} of {pdf.Pages.Count}", pdf.Pages[^1].Texts[0]);
    }

    [Fact]
    public async Task GroupHeaders_AreNotRepeated_WithoutRepeatGroupHeader()
    {
        var source = Pdf.Source(Pdf.Orders(240));
        source.AddGroupDescription(new GroupDescription(nameof(Order.Region)));

        var pdf = await Pdf.ExportAsync(source, Pdf.Options with { RepeatGroupHeader = false });

        Assert.DoesNotContain(pdf.Pages.SelectMany(p => p.Texts), t => t.EndsWith("(continued)", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Continued_IsLocalizedThroughTheStringsTable_AndNestedGroupsRepeatOutermostFirst()
    {
        var source = Pdf.Source(Pdf.Orders(400));
        source.Strings = KumikoStrings.Default with { ExportGroupContinued = "(Fortsetzung)" };
        source.AddGroupDescription(new GroupDescription(nameof(Order.Region)));
        // Every order has the same (empty) notes: one inner group per region, which runs over several pages.
        source.AddGroupDescription(new GroupDescription(nameof(Order.Notes), "Notes"));

        var pdf = await Pdf.ExportAsync(source);

        var page = pdf.Pages[1].Texts.ToList();
        int header = page.IndexOf("Amount");
        Assert.EndsWith("(Fortsetzung)", page[header + 1], StringComparison.Ordinal);
        Assert.StartsWith("Region: ", page[header + 1], StringComparison.Ordinal);
        Assert.EndsWith("(Fortsetzung)", page[header + 2], StringComparison.Ordinal);
        Assert.StartsWith("Notes: ", page[header + 2], StringComparison.Ordinal);
    }

    [Fact]
    public async Task GroupAndTableSummaries_ArePrinted()
    {
        var source = Pdf.Source(Pdf.Orders(6));
        source.AddGroupDescription(new GroupDescription(nameof(Order.Region)));
        source.AddGroupSummaryRow(new GroupSummaryRow("sum") { Title = "Subtotal", Columns = { new SummaryColumnDescription(nameof(Order.Amount), SummaryType.Sum) } });
        source.AddTableSummaryRow(new TableSummaryRow
        {
            Name = "total", Title = "Total", Position = SummaryPosition.Bottom,
            Columns = { new SummaryColumnDescription(nameof(Order.Amount), SummaryType.Sum) },
        });

        var pdf = await Pdf.ExportAsync(source);

        var texts = pdf.Pages[0].Texts;
        // The summary text is what the grid shows: 10.5 x (1 + ... + 6) in all; South holds orders 1 and 4.
        Assert.Contains("Sum: 220.5", texts);
        Assert.Contains("Sum: 52.5", texts);
        Assert.Contains("Total", texts);
        // The group summary title runs on over the empty cells after the narrow Id column instead of being cut.
        Assert.Equal(3, texts.Count(t => t == "Subtotal"));
    }

    // ── Column fitting ──────────────────────────────────────────

    [Fact]
    public void ShrinkToFit_NeverExceedsTheContentWidth_AndKeepsMinimumWidths()
    {
        var random = new Random(340);
        for (int run = 0; run < 200; run++)
        {
            var columns = Enumerable.Range(0, random.Next(1, 12)).Select(_ =>
            {
                float natural = random.Next(20, 300);
                return new KumikoUI.SkiaSharp.Export.Internal.PdfColumn(0, null!, natural, random.Next(5, 60),
                    KumikoTextAlignment.Left, null);
            }).ToList();
            float content = random.Next(200, 800);

            if (KumikoUI.SkiaSharp.Export.Internal.PdfLayout.TryShrink(columns, content, 0.5f, out float scale))
            {
                Assert.True(columns.Sum(c => c.Width) <= content + 0.01f, $"run {run}: {columns.Sum(c => c.Width)} > {content}");
                Assert.All(columns, c => Assert.True(c.Width >= c.MinWidth * 0.999f || columns.Sum(x => x.Width) >= content - 0.01f));
                Assert.InRange(scale, 0.5f, 1f);
            }
        }
    }

    [Fact]
    public async Task ShrinkToFit_PutsEveryColumnOnOnePage_WithSmallerText()
    {
        // 60 + 4 x 160 grid units = 525 pt at 0.75 pt a unit, wider than a portrait A4 content area (523 pt) by a little.
        var source = Pdf.Source(Pdf.Orders(5), withNotes: true, width: 160);
        var options = Pdf.Options with { Orientation = KumikoPageOrientation.Portrait };

        var pdf = await Pdf.ExportAsync(source, options);

        var page = Assert.Single(pdf.Pages);
        Assert.Equal(595f, page.Width, 1f);
        Assert.Contains("Notes", page.Texts);
        Assert.True(page.Find("Customer 0001").Size < 9f);
        Assert.True(page.Find("Customer 0001").Size >= 9f * 0.7f);
    }

    [Fact]
    public async Task ShrinkToFit_SplitsColumns_WhenTheTextWouldGetSmallerThanMinFontScale()
    {
        var source = Pdf.Source(Pdf.Orders(5), withNotes: true, width: 300);
        var options = Pdf.Options with { Orientation = KumikoPageOrientation.Portrait, MinFontScale = 0.9f };

        var pdf = await Pdf.ExportAsync(source, options);

        Assert.True(pdf.Pages.Count > 1);
        Assert.All(pdf.Pages, p => Assert.Equal(9f, p.Find("1").Size, 0.01f));
    }

    [Fact]
    public async Task SplitColumns_RepeatsTheKeyColumnsOnEveryBand()
    {
        var source = Pdf.Source(Pdf.Orders(5), withNotes: true, width: 300);
        var options = Pdf.Options with
        {
            ColumnFitting = KumikoPdfColumnFitting.SplitColumns,
            Orientation = KumikoPageOrientation.Portrait,
            RepeatColumns = 1,
        };

        var pdf = await Pdf.ExportAsync(source, options);

        Assert.True(pdf.Pages.Count >= 2);
        Assert.All(pdf.Pages, p =>
        {
            Assert.Contains("Id", p.Texts);
            Assert.Contains("5", p.Texts);
        });
        // Every other column is printed on exactly one band.
        foreach (string header in new[] { "Customer", "Region", "Amount", "Notes" })
            Assert.Single(pdf.Pages, p => p.Texts.Contains(header));
        Assert.Equal($"Page 1 of {pdf.Pages.Count}", pdf.Pages[0].Texts[0]);
    }

    [Fact]
    public async Task SplitColumns_PrintsEachSliceOfRowsBandByBand()
    {
        var source = Pdf.Source(Pdf.Orders(120), withNotes: true, width: 300);
        var options = Pdf.Options with
        {
            ColumnFitting = KumikoPdfColumnFitting.SplitColumns,
            Orientation = KumikoPageOrientation.Portrait,
        };

        var pdf = await Pdf.ExportAsync(source, options);

        int bands = pdf.Pages.TakeWhile(p => !p.Texts.Contains("Notes")).Count() + 1;
        Assert.True(pdf.Pages.Count > bands);
        // The pages of one slice show the same rows.
        Assert.Equal(pdf.Pages[0].Texts.Where(t => t == "1").Count(), pdf.Pages[bands - 1].Texts.Where(t => t == "1").Count());
        Assert.DoesNotContain("1", pdf.Pages[bands].Texts.Where((_, i) => i > 0));
    }

    [Fact]
    public async Task Fixed_KeepsTheWidths_AndCutsTheTableAtTheMargin()
    {
        var source = Pdf.Source(Pdf.Orders(5), withNotes: true, width: 300);
        var options = Pdf.Options with { ColumnFitting = KumikoPdfColumnFitting.Fixed, Orientation = KumikoPageOrientation.Portrait };

        var pdf = await Pdf.ExportAsync(source, options);

        var page = Assert.Single(pdf.Pages);
        Assert.Equal(9f, page.Find("Customer 0001").Size, 0.01f);
    }

    [Fact]
    public async Task AutoOrientation_PicksLandscapeForWideGrids()
    {
        var narrow = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(3)));
        Assert.Equal(595f, narrow.Pages[0].Width, 1f);

        var wide = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(3), withNotes: true, width: 200));
        Assert.Equal(842f, wide.Pages[0].Width, 1f);
        Assert.Equal(595f, wide.Pages[0].Height, 1f);

        var letter = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(3)),
            Pdf.Options with { PageSize = KumikoPageSize.Letter, Orientation = KumikoPageOrientation.Landscape });
        Assert.Equal(792f, letter.Pages[0].Width, 1f);
    }

    // ── Fonts and text ──────────────────────────────────────────

    [Fact]
    public async Task RegisteredFont_IsEmbedded()
    {
        var pdf = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(3)));

        Assert.Contains(pdf.FontNames, n => n.EndsWith("OpenSans-Regular", StringComparison.Ordinal));
        Assert.Contains("/FontFile2", Encoding.Latin1.GetString(pdf.Bytes)); // the TrueType program, as a subset
    }

    [Fact]
    public async Task NumericColumns_AreRightAligned_TextColumnsLeftAligned()
    {
        var pdf = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(20)));

        var page = pdf.Pages[0];
        // Right-aligned: a longer value starts further left. Left-aligned: every value starts at the same x.
        Assert.True(page.Find("105.00").X < page.Find("10.50").X);
        Assert.True(page.Find("10").X < page.Find("9").X);
        Assert.Equal(page.Find("Customer 0001").X, page.Find("Customer 0010").X, 0.01f);
    }

    [Fact]
    public async Task CellStyle_AlignmentAndExplicitColumnAlignment_AreHonored()
    {
        var source = Pdf.Source(Pdf.Orders(20));
        source.Columns[1].CellStyle = new KumikoCellStyle { TextAlignment = KumikoTextAlignment.Right };
        source.Columns[3].TextAlignment = KumikoTextAlignment.Center;

        var pdf = await Pdf.ExportAsync(source);

        var page = pdf.Pages[0];
        Assert.NotEqual(page.Find("Customer 0001").X, page.Find("Region").X, 0.5f);
        float center10 = page.Find("10.50").X, center100 = page.Find("105.00").X;
        Assert.True(center100 < center10);
    }

    [Fact]
    public async Task LongText_EndsWithAnEllipsis_WithoutWrapping()
    {
        string notes = string.Join(" ", Enumerable.Repeat("lorem ipsum dolor", 12));
        var pdf = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(3, _ => notes), withNotes: true));

        var cut = pdf.Pages[0].Texts.Where(t => t.StartsWith("lorem", StringComparison.Ordinal)).ToList();
        Assert.Equal(3, cut.Count);
        Assert.All(cut, t =>
        {
            Assert.EndsWith("…", t, StringComparison.Ordinal);
            Assert.True(t.Length < notes.Length);
        });
    }

    [Fact]
    public async Task WrapText_GrowsRows_AndOmitsThePageCount()
    {
        string notes = string.Join(" ", Enumerable.Repeat("lorem ipsum dolor", 12));

        var plain = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(200, _ => notes), withNotes: true));
        var wrapped = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(200, _ => notes), withNotes: true), Pdf.Options with { WrapText = true });

        Assert.True(wrapped.Pages.Count > plain.Pages.Count);
        var texts = wrapped.Pages[0].Texts;
        Assert.DoesNotContain(texts, t => t.EndsWith("…", StringComparison.Ordinal));
        Assert.True(texts.Count(t => t.StartsWith("lorem", StringComparison.Ordinal)) > DataRows(wrapped.Pages[0]));
        Assert.Contains("Page 1", texts);
        Assert.DoesNotContain(texts, t => t.StartsWith("Page 1 of", StringComparison.Ordinal));
    }

    [Fact]
    public async Task WrapText_WithMeasurePageCount_KnowsThePageCount()
    {
        string notes = string.Join(" ", Enumerable.Repeat("lorem ipsum dolor", 12));
        var source = Pdf.Source(Pdf.Orders(200, _ => notes), withNotes: true);

        var pdf = await Pdf.ExportAsync(source, Pdf.Options with { WrapText = true, MeasurePageCount = true });

        Assert.All(pdf.Pages.Select((p, i) => (p, i)), x => Assert.Contains($"Page {x.i + 1} of {pdf.Pages.Count}", x.p.Texts));
    }

    // ── Columns ─────────────────────────────────────────────────

    [Fact]
    public async Task ProgressBarColumns_AreSkipped_UnlessListed()
    {
        // A source is bound to the thread that first uses it, and an await may resume elsewhere: one source per export.
        static KumikoSource WithProgress()
        {
            var source = Pdf.Source(Pdf.Orders(3));
            var columns = source.Columns.ToList();
            columns.Add(new KumikoColumn { PropertyName = nameof(Order.Amount), Header = "Progress", ColumnType = KumikoColumnType.ProgressBar });
            source.SetColumns(columns);
            return source;
        }

        var skipped = await Pdf.ExportAsync(WithProgress());
        Assert.DoesNotContain("Progress", skipped.Pages[0].Texts);

        var source = WithProgress();
        var listed = await Pdf.ExportAsync(source, options: new KumikoExportOptions { Columns = [source.Columns[0], source.Columns[4]] });
        Assert.Contains("Progress", listed.Pages[0].Texts);
    }

    // ── Async contract ──────────────────────────────────────────

    [Fact]
    public async Task Progress_IsMonotonic_AndEndsAtTheRowTotal()
    {
        var source = Pdf.Source(Pdf.Orders(3000));
        var progress = new RecordingProgress();

        await new KumikoPdfExporter(Pdf.Options).ExportAsync(source, Stream.Null, progress: progress);

        Assert.NotEmpty(progress.Reports);
        for (int i = 1; i < progress.Reports.Count; i++)
            Assert.True(progress.Reports[i].RowsWritten >= progress.Reports[i - 1].RowsWritten);
        Assert.Equal(3000, progress.Reports[^1].RowsWritten);
        Assert.All(progress.Reports, r => Assert.Equal(3000, r.TotalRows));
    }

    [Fact]
    public async Task Cancellation_StopsBetweenPages_AndLeavesTheStreamOpen()
    {
        using var cts = new CancellationTokenSource();
        var source = Pdf.Source(Pdf.Orders(2000));
        var columns = source.Columns.ToList();
        // Cancel while the rows of the second page are read; the export stops when that page would be written.
        columns[1] = new KumikoColumn
        {
            Header = "Customer",
            ValueAccessor = item =>
            {
                var order = (Order)item;
                if (order.Id == 70) cts.Cancel();
                return order.Customer;
            },
        };
        source.SetColumns(columns);
        var stream = new ForwardOnlyStream();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            source.ExportToPdfAsync(stream, pdf: Pdf.Options, cancellationToken: cts.Token));

        Assert.False(stream.Disposed);
    }

    [Fact]
    public async Task CanceledToken_ThrowsBeforeAnythingIsWritten()
    {
        var stream = new ForwardOnlyStream();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Pdf.Source(Pdf.Orders(5)).ExportToPdfAsync(stream, pdf: Pdf.Options, cancellationToken: new CancellationToken(true)));
        Assert.Empty(stream.ToArray());
    }

    [Fact]
    public async Task MaxPages_ThrowsBeforeWriting_WhenThePageCountIsKnown()
    {
        var stream = new ForwardOnlyStream();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            Pdf.Source(Pdf.Orders(500)).ExportToPdfAsync(stream, pdf: Pdf.Options with { MaxPages = 2 }));

        Assert.Empty(stream.ToArray());
    }

    [Fact]
    public async Task MaxPages_StopsTheExport_WhenThePageCountIsNotKnown()
    {
        string notes = string.Join(" ", Enumerable.Repeat("lorem ipsum dolor", 12));
        var source = Pdf.Source(Pdf.Orders(500, _ => notes), withNotes: true);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            source.ExportToPdfAsync(Stream.Null, pdf: Pdf.Options with { WrapText = true, MaxPages = 2 }));
    }

    [Fact]
    public async Task ReadOnCallerThread_WritesTheSameDocument()
    {
        var pooled = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(5000)));
        var caller = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(5000)), options: new KumikoExportOptions { ReadOnCallerThread = true });

        Assert.Equal(pooled.Pages.Count, caller.Pages.Count);
        Assert.Equal(pooled.Pages[^1].Texts, caller.Pages[^1].Texts);
    }

    [Fact]
    public async Task Margins_CanDifferPerSide()
    {
        var even = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(200)), Pdf.Options with { Margins = 36 });
        var own = await Pdf.ExportAsync(Pdf.Source(Pdf.Orders(200)), Pdf.Options with { Margins = new KumikoPageMargins(60, 100, 36, 72) });

        var evenHeader = even.Pages[0].Items.First(i => i.Text == "Id");
        var ownHeader = own.Pages[0].Items.First(i => i.Text == "Id");
        Assert.Equal(64f, ownHeader.Y - evenHeader.Y, 0.5f);
        Assert.Equal(-36f, own.Pages[0].Items.First(i => i.Text.StartsWith("Page 1")).Y - even.Pages[0].Items.First(i => i.Text.StartsWith("Page 1")).Y, 0.5f);
        Assert.True(ownHeader.X >= 60f);
        Assert.True(DataRows(own.Pages[0]) < DataRows(even.Pages[0]));
        Assert.Equal(new KumikoPageMargins(36, 36, 36, 36), Pdf.Options.Margins);
        await Assert.ThrowsAsync<ArgumentException>(() => Pdf.ExportAsync(Pdf.Source([]), Pdf.Options with { Margins = new(1, 1, -1, 1) }));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(1.5f)]
    public async Task InvalidMinFontScale_Throws(float scale)
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            Pdf.Source(Pdf.Orders(1)).ExportToPdfAsync(Stream.Null, pdf: Pdf.Options with { MinFontScale = scale }));
    }

    [Fact]
    public async Task InvalidOptions_Throw()
    {
        var source = Pdf.Source(Pdf.Orders(1));
        await Assert.ThrowsAsync<ArgumentException>(() => source.ExportToPdfAsync(Stream.Null, pdf: Pdf.Options with { MaxPages = 0 }));
        await Assert.ThrowsAsync<ArgumentException>(() => source.ExportToPdfAsync(Stream.Null, pdf: Pdf.Options with { Margins = 400 }));
        await Assert.ThrowsAsync<ArgumentException>(() => source.ExportToPdfAsync(Stream.Null, pdf: Pdf.Options with { RepeatColumns = -1 }));
        await Assert.ThrowsAsync<ArgumentException>(() => source.ExportToPdfAsync(Stream.Null, pdf: Pdf.Options with { PageSize = default }));
        Assert.Throws<ArgumentOutOfRangeException>(() => KumikoPageSize.Custom(0, 100));
    }

    [Fact]
    public void FromGridStyle_TakesTheGridsFontsAndColors()
    {
        var grid = new KumikoStyle { HeaderBackgroundColor = new KumikoColor(10, 20, 30), CellFont = new KumikoFont("Mono", 16) };

        var style = KumikoPdfStyle.FromGridStyle(grid);

        Assert.Equal(new KumikoColor(10, 20, 30), style.HeaderBackgroundColor);
        Assert.Equal("Mono", style.CellFont.Family);
        Assert.Equal(12f, style.CellFont.Size, 0.01f);
    }

    // ── Helpers ─────────────────────────────────────────────────

    /// <summary>The number of data rows on a page: the texts in the Customer column.</summary>
    private static int DataRows(PdfPage page) => page.Texts.Count(t => t.StartsWith("Customer ", StringComparison.Ordinal));

    private static float LineHeight(KumikoFont font)
    {
        using var bitmap = new SKBitmap(1, 1);
        using var canvas = new SKCanvas(bitmap);
        using var context = new SkiaDrawingContext(canvas);
        return context.GetFontMetrics(new KumikoPaint { Font = font }).LineHeight;
    }
}
