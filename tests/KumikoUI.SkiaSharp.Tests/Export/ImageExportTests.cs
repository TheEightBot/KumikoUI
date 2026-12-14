using KumikoUI.Core;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.SkiaSharp.Export;
using SkiaSharp;

namespace KumikoUI.SkiaSharp.Tests.Export;

/// <summary>Rendering a grid, or a row range, to a PNG image (#402).</summary>
[Collection(SkiaRegistrarCollection.Name)]
public class ImageExportTests : IDisposable
{
    public sealed class Person
    {
        public string Name { get; set; } = "";
        public int Age { get; set; }
        public string City { get; set; } = "";
        public string Notes { get; set; } = "";
        public object? Photo { get; set; }
    }

    public ImageExportTests() => TestFonts.Reset(withCjkFallback: true);

    public void Dispose() => SkiaFontRegistrar.Clear();

    private static KumikoStyle NewStyle() => new()
    {
        HeaderFont = new KumikoFont(TestFonts.Latin, 14, bold: true),
        CellFont = new KumikoFont(TestFonts.Latin, 13),
    };

    // Columns 120 + 60 + 120 = 300 wide; header 40, rows 36
    private static KumikoSource NewSource(int rows = 4, bool star = false)
    {
        var source = new KumikoSource();
        source.SetColumns(new[]
        {
            star
                ? new KumikoColumn { Header = "Name", PropertyName = nameof(Person.Name), SizeMode = ColumnSizeMode.Star }
                : new KumikoColumn { Header = "Name", PropertyName = nameof(Person.Name), Width = 120 },
            new KumikoColumn { Header = "Age", PropertyName = nameof(Person.Age), Width = 60, ColumnType = KumikoColumnType.Numeric },
            new KumikoColumn { Header = "City", PropertyName = nameof(Person.City), Width = 120 },
        });
        source.SetItems(Enumerable.Range(0, rows).Select(i => new Person
        {
            Name = $"Person {i}",
            Age = 20 + i,
            City = i % 2 == 0 ? "Oslo" : "Rome",
        }).ToList());
        return source;
    }

    private static async Task<(byte[] Bytes, SKBitmap Image)> Export(KumikoSource source, KumikoStyle style, KumikoImageExportOptions? options)
    {
        using var stream = new MemoryStream();
        await KumikoImageExporter.ExportToImageAsync(source, style, stream, options);
        var bytes = stream.ToArray();
        var image = SKBitmap.Decode(bytes);
        Assert.NotNull(image);
        return (bytes, image);
    }

    // ── The image ──

    [Fact]
    public async Task Export_WritesAPng()
    {
        var (bytes, image) = await Export(NewSource(), NewStyle(), null);
        using (image)
        {
            Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, bytes.Take(8).ToArray());
            Assert.Equal((800, 600), (image.Width, image.Height)); // the default viewport
        }
    }

    [Theory]
    [InlineData(1f, 420, 200)]
    [InlineData(2f, 840, 400)]
    [InlineData(0.5f, 210, 100)]
    [InlineData(1.5f, 630, 300)]
    public async Task Viewport_IsTheViewportSizeTimesTheScale(float scale, int width, int height)
    {
        var (_, image) = await Export(NewSource(), NewStyle(), new KumikoImageExportOptions { ViewportWidth = 420, ViewportHeight = 200, Scale = scale });
        using (image) Assert.Equal((width, height), (image.Width, image.Height));
    }

    [Fact]
    public async Task Viewport_FollowsTheScrollOffsets()
    {
        var source = NewSource(rows: 40);
        var style = NewStyle();
        var options = new KumikoImageExportOptions { ViewportWidth = 300, ViewportHeight = 200 };
        var (_, top) = await Export(source, style, options);
        var (_, scrolled) = await Export(source, style, options with { OffsetY = 72 }); // two rows down
        using (top)
        using (scrolled)
        {
            // Row 2 of the unscrolled image (y 112..148) is row 0 of the scrolled one (y 40..76) under the header (the rows are compared inside their grid lines)
            Assert.Equal(PixelsOf(top, 0, 114, 300, 33), PixelsOf(scrolled, 0, 42, 300, 33));
        }
    }

    [Fact]
    public async Task AllRows_IsTheWholeContent_NotTheViewport()
    {
        var (_, image) = await Export(NewSource(rows: 4), NewStyle(), new KumikoImageExportOptions { Scope = KumikoImageExportScope.AllRows, ViewportWidth = 420 });
        using (image) Assert.Equal((300, 40 + 4 * 36), (image.Width, image.Height));
    }

    [Fact]
    public async Task AllRows_FitsStarColumnsToTheViewportWidth()
    {
        var (_, image) = await Export(NewSource(rows: 3, star: true), NewStyle(), new KumikoImageExportOptions { Scope = KumikoImageExportScope.AllRows, ViewportWidth = 500 });
        using (image) Assert.Equal((500, 40 + 3 * 36), (image.Width, image.Height));
    }

    [Fact]
    public async Task AllRows_ScalesTheWholeContent()
    {
        var (_, image) = await Export(NewSource(rows: 4), NewStyle(), new KumikoImageExportOptions { Scope = KumikoImageExportScope.AllRows, Scale = 2 });
        using (image) Assert.Equal((600, 2 * (40 + 4 * 36)), (image.Width, image.Height));
    }

    [Fact]
    public async Task AllRows_IncludesTheGroupPanelAndSummaries()
    {
        var source = NewSource(rows: 4);
        source.AddGroupDescription(new GroupDescription(nameof(Person.City)));
        var style = NewStyle();

        var (_, image) = await Export(source, style, new KumikoImageExportOptions { Scope = KumikoImageExportScope.AllRows });

        using (image)
        {
            float expected = style.GroupPanelHeight + style.HeaderHeight + source.RowCount * style.RowHeight;
            Assert.Equal((int)Math.Ceiling(expected), image.Height);
        }
    }

    [Fact]
    public async Task AllRows_OfRowsOfVaryingHeight_UsesTheMeasuredHeights()
    {
        var people = Enumerable.Range(0, 6).Select(i => new Person { Name = $"P{i}", Age = i, City = "A city with a rather long name" }).ToList();
        var source = NewSource(rows: 0);
        source.SetItems(people);
        source.Columns[2].TextWrap = KumikoTextWrap.Word;
        source.Columns[2].Width = 70;
        var style = NewStyle();
        style.RowHeightMode = KumikoRowHeightMode.Auto;

        var (_, image) = await Export(source, style, new KumikoImageExportOptions { Scope = KumikoImageExportScope.AllRows });

        // What a frame that shows every row reports as the content height
        var scroll = new ScrollState { ViewportWidth = 250, ViewportHeight = 5000 };
        using (var renderer = new KumikoRenderer())
        using (var bitmap = new SKBitmap(10, 10))
        using (var canvas = new SKCanvas(bitmap))
        using (var cache = new SkiaResourceCache())
        using (var ctx = new SkiaDrawingContext(canvas, cache))
            renderer.Render(ctx, source, scroll, new KumikoSelectionModel(source), style);
        using (image)
        {
            Assert.True(scroll.ContentHeight > 40 + 6 * style.RowHeight + 10, "the wrapped rows are taller than a fixed row");
            Assert.Equal((int)Math.Ceiling(scroll.ContentHeight), image.Height);
        }
    }

    // ── Row ranges ──

    [Fact]
    public async Task RowRange_IsTheHeaderAndTheRows()
    {
        var (_, image) = await Export(NewSource(rows: 10), NewStyle(),
            new KumikoImageExportOptions { Scope = KumikoImageExportScope.RowRange, FirstRow = 3, RowCount = 2 });
        using (image) Assert.Equal((300, 40 + 2 * 36), (image.Width, image.Height));
    }

    [Fact]
    public async Task RowRange_ShowsTheSameRowsTheWholeGridDoes()
    {
        var source = NewSource(rows: 10);
        var style = NewStyle();
        var (_, all) = await Export(source, style, new KumikoImageExportOptions { Scope = KumikoImageExportScope.AllRows });
        var (_, range) = await Export(source, style, new KumikoImageExportOptions { Scope = KumikoImageExportScope.RowRange, FirstRow = 3, RowCount = 2 });
        using (all)
        using (range)
        {
            Assert.Equal(PixelsOf(all, 0, 0, 300, 39), PixelsOf(range, 0, 0, 300, 39));                      // the header
            Assert.Equal(PixelsOf(all, 0, 42 + 3 * 36, 300, 68), PixelsOf(range, 0, 42, 300, 68));          // rows 3 and 4
        }
    }

    [Fact]
    public async Task RowRange_ToTheLastRow_Works()
    {
        var (_, image) = await Export(NewSource(rows: 10), NewStyle(),
            new KumikoImageExportOptions { Scope = KumikoImageExportScope.RowRange, FirstRow = 9, RowCount = 1 });
        using (image) Assert.Equal((300, 40 + 36), (image.Width, image.Height));
    }

    [Fact]
    public async Task RowRange_RepeatsTheFrozenRowsAboveARangeBelowThem()
    {
        var source = NewSource(rows: 10);
        source.FrozenRowCount = 2;
        var style = NewStyle();

        var (_, below) = await Export(source, style, new KumikoImageExportOptions { Scope = KumikoImageExportScope.RowRange, FirstRow = 5, RowCount = 2 });
        var (_, inside) = await Export(source, style, new KumikoImageExportOptions { Scope = KumikoImageExportScope.RowRange, FirstRow = 1, RowCount = 3 });

        using (below) using (inside)
        {
            Assert.Equal(40 + 2 * 36 + 2 * 36, below.Height);  // header, the two frozen rows, the range
            Assert.Equal(40 + 4 * 36, inside.Height);           // a range inside the frozen rows starts at the first row: rows 0 to 3
        }
    }

    [Theory]
    [InlineData(-1, 1)]
    [InlineData(0, 0)]
    [InlineData(0, -2)]
    [InlineData(10, 1)]
    [InlineData(8, 3)]
    [InlineData(2, int.MaxValue)]
    public async Task RowRange_OutsideTheRows_ThrowsBeforeWriting(int first, int count)
    {
        using var stream = new MemoryStream();

        await Assert.ThrowsAsync<ArgumentException>(() => KumikoImageExporter.ExportToImageAsync(NewSource(rows: 10), NewStyle(), stream,
            new KumikoImageExportOptions { Scope = KumikoImageExportScope.RowRange, FirstRow = first, RowCount = count }));

        Assert.Equal(0, stream.Length);
    }

    // ── Selection ──

    [Fact]
    public async Task Selection_IsLeftOut_ByDefault()
    {
        var source = NewSource();
        var style = NewStyle();
        var selection = new KumikoSelectionModel(source);
        var options = new KumikoImageExportOptions { Scope = KumikoImageExportScope.AllRows };
        var (_, plain) = await Export(source, style, options);

        selection.SelectRange(1, 2);
        selection.SetCurrentCell(1, 1);
        var (_, hidden) = await Export(source, style, options with { SelectionModel = selection });
        var (_, shown) = await Export(source, style, options with { SelectionModel = selection, IncludeSelection = true });

        using (plain) using (hidden) using (shown)
        {
            Assert.Equal(plain.Pixels, hidden.Pixels);
            Assert.NotEqual(plain.Pixels, shown.Pixels);
            // A selected row looks different, an unselected one does not
            Assert.Equal(plain.GetPixel(5, 40 + 4), shown.GetPixel(5, 40 + 4));
            Assert.NotEqual(hidden.GetPixel(5, 40 + 36 + 4), shown.GetPixel(5, 40 + 36 + 4));
            Assert.Equal(plain.GetPixel(5, 40 + 36 + 4), hidden.GetPixel(5, 40 + 36 + 4));
        }
    }

    [Fact]
    public async Task Selection_ShownWithoutAModel_DrawsNothingSelected()
    {
        var source = NewSource();
        var style = NewStyle();
        var options = new KumikoImageExportOptions { Scope = KumikoImageExportScope.AllRows };
        var (_, plain) = await Export(source, style, options);
        var (_, flagged) = await Export(source, style, options with { IncludeSelection = true });

        using (plain) using (flagged) Assert.Equal(plain.Pixels, flagged.Pixels);
    }

    [Fact]
    public async Task Export_ChangesNothingInTheGrid()
    {
        var source = NewSource(rows: 40);
        var style = NewStyle();
        var selection = new KumikoSelectionModel(source);
        selection.SelectRange(2, 4);
        selection.SetCurrentCell(3, 1);
        var scroll = new ScrollState { ViewportWidth = 300, ViewportHeight = 200, OffsetY = 36 };
        int changes = 0;
        selection.SelectionChanged += (_, _) => changes++;
        selection.CurrentCellChanged += (_, _) => changes++;
        source.ViewChanged += (_, _) => changes++;

        foreach (var scope in new[] { KumikoImageExportScope.Viewport, KumikoImageExportScope.AllRows, KumikoImageExportScope.RowRange })
            await Export(source, style, new KumikoImageExportOptions { Scope = scope, FirstRow = 10, RowCount = 5, IncludeSelection = true, SelectionModel = selection, OffsetY = 36 });

        Assert.Equal(0, changes);
        Assert.Equal(new[] { 2, 3, 4 }, selection.SelectedRows.OrderBy(r => r).ToArray());
        Assert.Equal(3, selection.CurrentCell.Row);
        Assert.Equal(36, scroll.OffsetY);
        Assert.Equal(40, source.RowCount);
    }

    [Fact]
    public async Task ExportingTwice_GivesTheSameImage_AndLeavesNoSelectionModelBehindPerCall()
    {
        var source = NewSource();
        var style = NewStyle();
        var options = new KumikoImageExportOptions { Scope = KumikoImageExportScope.AllRows };

        var (first, a) = await Export(source, style, options);
        for (int i = 0; i < 20; i++) (await Export(source, style, options)).Image.Dispose();
        var (second, b) = await Export(source, style, options);

        a.Dispose(); b.Dispose();
        Assert.Equal(first, second);
    }

    // ── Limits ──

    [Fact]
    public async Task ATooBigImage_ThrowsBeforeDrawing_ForAnyScope()
    {
        var big = NewSource(rows: 100_000);
        var style = NewStyle();
        using var stream = new MemoryStream();

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var allRows = await Assert.ThrowsAsync<ArgumentException>(() => KumikoImageExporter.ExportToImageAsync(big, style, stream,
            new KumikoImageExportOptions { Scope = KumikoImageExportScope.AllRows }));
        await Assert.ThrowsAsync<ArgumentException>(() => KumikoImageExporter.ExportToImageAsync(big, style, stream,
            new KumikoImageExportOptions { Scope = KumikoImageExportScope.RowRange, FirstRow = 0, RowCount = 100_000 }));
        await Assert.ThrowsAsync<ArgumentException>(() => KumikoImageExporter.ExportToImageAsync(big, style, stream,
            new KumikoImageExportOptions { ViewportWidth = 20000 }));
        await Assert.ThrowsAsync<ArgumentException>(() => KumikoImageExporter.ExportToImageAsync(big, style, stream,
            new KumikoImageExportOptions { ViewportWidth = 3000, ViewportHeight = 3000, Scale = 4 }));

        Assert.Contains("MaxPixelSize", allRows.Message);
        Assert.Equal(0, stream.Length);
        Assert.True(watch.ElapsedMilliseconds < 2000, "failing fast: nothing was laid out or allocated");
    }

    [Fact]
    public async Task ThePixelBudget_IsSeparateFromTheSideLimit()
    {
        using var stream = new MemoryStream();

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => KumikoImageExporter.ExportToImageAsync(NewSource(), NewStyle(), stream,
            new KumikoImageExportOptions { ViewportWidth = 800, ViewportHeight = 600, MaxPixels = 100_000 }));

        Assert.Contains("MaxPixels", ex.Message);
        Assert.Equal(0, stream.Length);
    }

    [Fact]
    public async Task TheLimits_CanBeRaisedOrLowered()
    {
        using var stream = new MemoryStream();
        await Assert.ThrowsAsync<ArgumentException>(() => KumikoImageExporter.ExportToImageAsync(NewSource(), NewStyle(), stream,
            new KumikoImageExportOptions { ViewportWidth = 300, ViewportHeight = 200, MaxPixelSize = 299 }));

        var (_, image) = await Export(NewSource(), NewStyle(), new KumikoImageExportOptions { ViewportWidth = 300, ViewportHeight = 200, MaxPixelSize = 300 });
        using (image) Assert.Equal((300, 200), (image.Width, image.Height));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(17f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public async Task AnInvalidScale_Throws(float scale)
    {
        using var stream = new MemoryStream();
        await Assert.ThrowsAsync<ArgumentException>(() => KumikoImageExporter.ExportToImageAsync(NewSource(), NewStyle(), stream,
            new KumikoImageExportOptions { Scale = scale }));
        Assert.Equal(0, stream.Length);
    }

    [Theory]
    [InlineData(0f, 100f)]
    [InlineData(100f, 0f)]
    [InlineData(float.NaN, 100f)]
    [InlineData(-5f, 100f)]
    public async Task AnInvalidViewport_Throws(float width, float height)
    {
        using var stream = new MemoryStream();
        await Assert.ThrowsAsync<ArgumentException>(() => KumikoImageExporter.ExportToImageAsync(NewSource(), NewStyle(), stream,
            new KumikoImageExportOptions { ViewportWidth = width, ViewportHeight = height }));
    }

    [Fact]
    public async Task TheViewportHeight_OnlyMattersForTheViewportScope()
    {
        var (_, image) = await Export(NewSource(), NewStyle(), new KumikoImageExportOptions { Scope = KumikoImageExportScope.AllRows, ViewportHeight = 0 });
        using (image) Assert.Equal(300, image.Width);
    }

    // ── The stream and the arguments ──

    private sealed class WriteOnlyStream : Stream
    {
        public MemoryStream Inner { get; } = new();
        public bool Disposed { get; private set; }
        public int Flushes { get; private set; }
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => !Disposed;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => Flushes++;
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => Inner.Write(buffer, offset, count);
        protected override void Dispose(bool disposing) { Disposed = true; base.Dispose(disposing); }
    }

    [Fact]
    public async Task TheStream_StaysOpen_NeedNotSeek_AndIsFlushed()
    {
        var stream = new WriteOnlyStream();

        await KumikoImageExporter.ExportToImageAsync(NewSource(), NewStyle(), stream, new KumikoImageExportOptions { ViewportWidth = 200, ViewportHeight = 100 });

        Assert.False(stream.Disposed);
        Assert.True(stream.Flushes > 0);
        using var image = SKBitmap.Decode(stream.Inner.ToArray());
        Assert.Equal((200, 100), (image.Width, image.Height));
    }

    [Fact]
    public async Task AMemoryStream_IsLeftOpenAtItsEnd()
    {
        using var stream = new MemoryStream();

        await KumikoImageExporter.ExportToImageAsync(NewSource(), NewStyle(), stream, new KumikoImageExportOptions { ViewportWidth = 200, ViewportHeight = 100 });

        Assert.True(stream.CanWrite);
        Assert.Equal(stream.Length, stream.Position);
    }

    [Fact]
    public async Task TheImage_IsWrittenFromTheStreamsCurrentPosition()
    {
        using var stream = new MemoryStream();
        stream.Write(new byte[] { 1, 2, 3 });

        await KumikoImageExporter.ExportToImageAsync(NewSource(), NewStyle(), stream, new KumikoImageExportOptions { ViewportWidth = 200, ViewportHeight = 100 });

        var bytes = stream.ToArray();
        Assert.Equal(new byte[] { 1, 2, 3, 0x89, 0x50 }, bytes.Take(5).ToArray());
    }

    [Fact]
    public async Task ACanceledToken_ThrowsBeforeDrawingOrWriting()
    {
        using var stream = new MemoryStream();
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => KumikoImageExporter.ExportToImageAsync(NewSource(), NewStyle(), stream, null, null, cts.Token));

        Assert.Equal(0, stream.Length);
    }

    [Fact]
    public async Task ABadArgument_Throws()
    {
        using var stream = new MemoryStream();
        using var readOnly = new MemoryStream(new byte[10], writable: false);

        await Assert.ThrowsAsync<ArgumentNullException>(() => KumikoImageExporter.ExportToImageAsync(null!, NewStyle(), stream));
        await Assert.ThrowsAsync<ArgumentNullException>(() => KumikoImageExporter.ExportToImageAsync(NewSource(), null!, stream));
        await Assert.ThrowsAsync<ArgumentNullException>(() => KumikoImageExporter.ExportToImageAsync(NewSource(), NewStyle(), null!));
        await Assert.ThrowsAsync<ArgumentException>(() => KumikoImageExporter.ExportToImageAsync(NewSource(), NewStyle(), readOnly));
        await Assert.ThrowsAsync<ArgumentException>(() => KumikoImageExporter.ExportToImageAsync(NewSource(), NewStyle(), stream,
            new KumikoImageExportOptions { Scope = (KumikoImageExportScope)99 }));
    }

    [Fact]
    public async Task AnEmptyGrid_ExportsItsHeader()
    {
        var (_, image) = await Export(NewSource(rows: 0), NewStyle(), new KumikoImageExportOptions { Scope = KumikoImageExportScope.AllRows });
        using (image) Assert.Equal((300, 40), (image.Width, image.Height));
    }

    // ── Images in cells ──

    private sealed class CountingResolver : IKumikoImageResolver
    {
        public int Calls;

        public KumikoImageStatus Resolve(object source, out object? image)
        {
            Calls++;
            image = null;
            return KumikoImageStatus.Pending;
        }
    }

    [Fact]
    public async Task ImageCells_ResolveThroughTheResolverGiven()
    {
        var source = new KumikoSource();
        source.SetColumns(new[] { new KumikoColumn { Header = "Photo", PropertyName = nameof(Person.Photo), Width = 100, ColumnType = KumikoColumnType.Image } });
        source.SetItems(new List<Person> { new() { Photo = "a.png" }, new() { Photo = "b.png" } });
        var resolver = new CountingResolver();
        using var stream = new MemoryStream();

        await KumikoImageExporter.ExportToImageAsync(source, NewStyle(), stream,
            new KumikoImageExportOptions { Scope = KumikoImageExportScope.AllRows }, resolver);

        Assert.True(resolver.Calls >= 2);
    }

    // ── Golden ──

    // Compared like the other grid goldens (GoldenImage): block averages with a tolerance, so the glyph rasterizers of
    // macOS, Windows and Linux agree. The test fonts are embedded, and the size is compared exactly.
    [Fact]
    public async Task AllRows_MatchesTheGoldenImage()
    {
        var source = new KumikoSource();
        source.SetColumns(new[]
        {
            new KumikoColumn { Header = "Name", PropertyName = nameof(Person.Name), Width = 130 },
            new KumikoColumn { Header = "Age", PropertyName = nameof(Person.Age), Width = 60, ColumnType = KumikoColumnType.Numeric },
            new KumikoColumn { Header = "City", PropertyName = nameof(Person.City), Width = 130 },
        });
        source.SetItems(new List<Person>
        {
            new() { Name = "Ada Lovelace", Age = 36, City = "London" },
            new() { Name = "Grace Hopper", Age = 85, City = "Arlington" },
            new() { Name = "A very long name that is cut", Age = 29, City = "Oslo" },
            new() { Name = "José Müller", Age = 41, City = "東京 Tokyo" },
        });
        var (_, image) = await Export(source, NewStyle(), new KumikoImageExportOptions { Scope = KumikoImageExportScope.AllRows });

        using (image) GoldenImage.AssertMatches("image-export-all-rows", image);
    }

    private static byte[] PixelsOf(SKBitmap bitmap, int x, int y, int width, int height)
    {
        var bytes = new List<byte>(width * height * 4);
        for (int row = y; row < y + height; row++)
            for (int col = x; col < x + width; col++)
            {
                var p = bitmap.GetPixel(col, row);
                bytes.Add(p.Red); bytes.Add(p.Green); bytes.Add(p.Blue); bytes.Add(p.Alpha);
            }
        return bytes.ToArray();
    }
}
