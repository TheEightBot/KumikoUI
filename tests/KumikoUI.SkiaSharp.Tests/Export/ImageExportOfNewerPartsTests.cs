using KumikoUI.Core.Data;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.SkiaSharp.Export;
using SkiaSharp;

namespace KumikoUI.SkiaSharp.Tests.Export;

/// <summary>The image export (#402) of a grid with the bands, rows and styles made beside it.</summary>
[Collection(SkiaRegistrarCollection.Name)]
public class ImageExportOfNewerPartsTests : IDisposable
{
    private sealed class Item
    {
        public string Name { get; set; } = "";
        public int Age { get; set; }
    }

    public ImageExportOfNewerPartsTests() => TestFonts.Reset();

    public void Dispose() => SkiaFontRegistrar.Clear();

    private static readonly KumikoColor Orange = new(255, 128, 0);

    private static KumikoStyle NewStyle() => new()
    {
        HeaderFont = new KumikoFont(TestFonts.Latin, 14, bold: true),
        CellFont = new KumikoFont(TestFonts.Latin, 13),
        AlternateRowBackground = false,
    };

    private static KumikoSource NewSource(int rows = 10)
    {
        var source = new KumikoSource();
        source.SetColumns([
            new KumikoColumn { Header = "Name", PropertyName = "Name", Width = 120 },
            new KumikoColumn { Header = "Age", PropertyName = "Age", Width = 80 },
        ]);
        source.SetItems(new System.Collections.ObjectModel.ObservableCollection<Item>(
            Enumerable.Range(0, rows).Select(i => new Item { Name = "P" + i, Age = i })));
        return source;
    }

    private static async Task<SKBitmap> Export(KumikoSource source, KumikoStyle style, KumikoImageExportOptions options)
    {
        using var stream = new MemoryStream();
        await KumikoImageExporter.ExportToImageAsync(source, style, stream, options);
        return SKBitmap.Decode(stream.ToArray());
    }

    private static readonly KumikoImageExportOptions All = new() { Scope = KumikoImageExportScope.AllRows };

    private static KumikoImageExportOptions Range(int first, int count) =>
        new() { Scope = KumikoImageExportScope.RowRange, FirstRow = first, RowCount = count };

    private static KumikoColor At(SKBitmap image, float x, float y)
    {
        var c = image.GetPixel((int)x, (int)y);
        return new KumikoColor(c.Red, c.Green, c.Blue, c.Alpha);
    }

    [Fact]
    public async Task TheBandsTheGridShows_AreInTheImage()
    {
        var source = NewSource(3);
        var style = NewStyle();
        source.SetColumnBands([new KumikoColumnBand { Key = "b", Header = "Band" }]);
        source.Columns[0].BandKey = source.Columns[1].BandKey = "b";
        style.BandHeaderBackgroundColor = Orange;
        style.ShowFilterRow = true;
        style.FilterRowBackgroundColor = new KumikoColor(0, 0, 255);
        style.FilterPanelVisibility = KumikoFilterPanelVisibility.Always;
        style.FilterPanelBackgroundColor = new KumikoColor(0, 128, 0);
        source.NewRowPosition = KumikoNewRowPosition.Bottom;
        style.NewRowBackgroundColor = new KumikoColor(255, 0, 255);
        source.Paging.PageSize = 100; // the pager is left out

        using var image = await Export(source, style, All);

        float header = style.BandHeaderHeight + style.HeaderHeight, rows = header + style.FilterRowHeight;
        float newRow = rows + 3 * style.RowHeight, panel = newRow + style.RowHeight;
        Assert.Equal((int)Math.Ceiling(panel + style.FilterPanelHeight), image.Height);
        Assert.Equal(Orange, At(image, 3, 3));
        Assert.Equal(style.FilterRowBackgroundColor, At(image, 3, header + 3));
        Assert.Equal(style.NewRowBackgroundColor, At(image, 3, newRow + 3));
        Assert.Equal(style.FilterPanelBackgroundColor, At(image, image.Width - 3, panel + 4));
    }

    [Theory]
    [InlineData(4, 2, 4 * 36)]       // between the pinned rows: those and the two asked for
    [InlineData(7, 2, 4 * 36)]       // ends with the last scrolling row
    [InlineData(7, 3, 4 * 36)]       // reaches into the row pinned at the bottom
    [InlineData(9, 1, 2 * 36)]       // only the row pinned at the bottom
    public async Task ARange_HasThePinnedRowsAroundIt(int first, int count, float rowsHeight)
    {
        var source = NewSource();
        var style = NewStyle();
        source.Pin(source.GetItem(5), KumikoPinPosition.Top);
        source.Pin(source.GetItem(2), KumikoPinPosition.Bottom);
        style.PinnedRowBackgroundColor = Orange;

        using var image = await Export(source, style, Range(first, count));

        Assert.Equal(style.HeaderHeight + rowsHeight, image.Height);
        Assert.Equal(Orange, At(image, 3, style.HeaderHeight + 6));
        Assert.Equal(Orange, At(image, 3, image.Height - 6));
        if (count + first > 4 && rowsHeight > 100) Assert.NotEqual(Orange, At(image, 3, style.HeaderHeight + 36 + 10));
    }

    [Fact]
    public async Task ARange_EndsWithItsLastRow_NotWithWhatScrollsBelowTheRows()
    {
        var source = NewSource();
        var style = NewStyle();
        style.PinBottomSummaryRows = false;
        source.NewRowPosition = KumikoNewRowPosition.Bottom;
        source.AddTableSummaryRow(new TableSummaryRow
        {
            Position = SummaryPosition.Bottom, Columns = { new SummaryColumnDescription { PropertyName = "Age", SummaryType = SummaryType.Sum } },
        });
        using var middle = await Export(source, style, Range(2, 2));
        using var end = await Export(source, style, Range(8, 2));
        Assert.Equal(style.HeaderHeight + 2 * 36, middle.Height);
        Assert.Equal(style.HeaderHeight + 3 * 36 + style.SummaryRowHeight, end.Height);
    }

    [Fact]
    public async Task OpenRowDetails_AreInTheImage()
    {
        var source = NewSource(3);
        var style = NewStyle();
        source.RowDetails.Renderer = new KumikoFieldListRowDetails();
        source.RowDetails.Height = 50;
        source.RowDetails.SetExpanded(source.GetItem(1), true);
        using var image = await Export(source, style, All);
        Assert.Equal(style.HeaderHeight + 3 * 36 + 50, image.Height);
    }

    [Fact]
    public async Task ACellRange_IsDrawn_WithIncludeSelection()
    {
        var source = NewSource(4);
        var style = NewStyle();
        var selection = new KumikoSelectionModel(source) { Unit = KumikoSelectionUnit.Cell };
        selection.SetSelectedRanges([new KumikoCellRange(1, 2, 1, 1)]);
        var options = All with { SelectionModel = selection };
        using var plain = await Export(source, style, options);
        using var shown = await Export(source, style, options with { IncludeSelection = true });
        float y = style.HeaderHeight + 36 + 8;
        Assert.Equal(At(plain, 8, y), At(shown, 8, y));
        Assert.NotEqual(At(plain, 195, y), At(shown, 195, y));
    }

    [Fact]
    public async Task LockedCells_HaveTheirStyle()
    {
        var source = NewSource(2);
        var style = NewStyle();
        style.ReadOnlyCellStyle = new KumikoCellStyle { BackgroundColor = Orange };
        using var image = await Export(source, style, All with { CellReadOnlyResolver = (_, column) => column.PropertyName == "Age" });
        Assert.NotEqual(Orange, At(image, 4, style.HeaderHeight + 6));
        Assert.Equal(Orange, At(image, 124, style.HeaderHeight + 6));
    }

    // ── The grid's settings, and no side effects ──

    private sealed class FillRenderer(KumikoColor color) : ICellRenderer
    {
        private readonly KumikoPaint _paint = new() { Color = color };
        public void Render(IDrawingContext ctx, in CellRenderContext cell) => ctx.FillRect(cell.Bounds, _paint);
    }

    [Fact]
    public async Task TheRenderersOfTheGrid_AreUsed()
    {
        var source = NewSource(2);
        source.Columns[1].ColumnType = KumikoColumnType.Numeric;
        using var grid = new KumikoUI.Core.KumikoRenderer { AllowFiltering = false };
        grid.SetCellRenderer(KumikoColumnType.Numeric, new FillRenderer(Orange));

        using var plain = await Export(source, NewStyle(), All);
        using var custom = await Export(source, NewStyle(), All with { Renderer = grid });

        float row = NewStyle().HeaderHeight + 18;
        Assert.NotEqual(Orange, At(plain, 140, row));
        Assert.Equal(Orange, At(custom, 140, row));
        // The header without its filter icon
        int Header(SKBitmap image) => Enumerable.Range(100, 18).Sum(x => Enumerable.Range(5, 30).Count(y => image.GetPixel(x, y) != image.GetPixel(2, 2)));
        Assert.True(Header(custom) < Header(plain));
    }

    [Fact]
    public async Task TheEmptyViewOfTheGrid_IsUsed()
    {
        var source = NewSource(0);
        var options = new KumikoImageExportOptions { ViewportWidth = 200, ViewportHeight = 200 };
        using var none = new KumikoUI.Core.KumikoRenderer { EmptyViewText = " " };
        using var busy = new KumikoUI.Core.KumikoRenderer { IsBusy = true };

        using var plain = await Export(source, NewStyle(), options);
        using var custom = await Export(source, NewStyle(), options with { Renderer = none });
        using var whileBusy = await Export(source, NewStyle(), options with { Renderer = busy });

        static int Ink(SKBitmap image) => Enumerable.Range(0, 200).Sum(x => Enumerable.Range(60, 130).Count(y => image.GetPixel(x, y) != image.GetPixel(1, 195)));
        Assert.True(Ink(plain) > 0);
        Assert.Equal(0, Ink(custom));
        Assert.Equal(0, Ink(whileBusy));
    }

    [Fact]
    public async Task Exporting_StartsNoLoad()
    {
        SynchronizationContext.SetSynchronizationContext(null);
        var rows = new CountingSource();
        var source = new KumikoSource();
        source.SetColumns([new KumikoColumn { Header = "Name", PropertyName = "Name", Width = 120 }]);
        source.VirtualSource = rows;
        Assert.Equal(1000, source.RowCount);
        int before = rows.Requests;

        using var image = await Export(source, NewStyle(), Range(700, 5));
        await Task.Delay(200);

        Assert.Equal(before, rows.Requests);
    }

    private sealed class CountingSource : IKumikoVirtualSource
    {
        private int _requests;
        public int Requests => Volatile.Read(ref _requests);
        public Task<int> GetCountAsync(KumikoQuery query, CancellationToken cancellationToken) => Task.FromResult(1000);
        public Task<IReadOnlyList<object>> GetRangeAsync(int start, int count, KumikoQuery query, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _requests);
            return Task.FromResult<IReadOnlyList<object>>(Enumerable.Range(start, count).Select(i => new Item { Name = "P" + i }).ToArray());
        }
    }
}
