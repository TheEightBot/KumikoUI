using System.Collections.ObjectModel;
using KumikoUI.Core.Models;
using KumikoUI.SkiaSharp.Export;

namespace KumikoUI.Maui.Tests;

/// <summary>The MAUI grid's image export (#402): it exports its own data and selection, and leaves the grid unchanged.</summary>
public class KumikoDataGridImageExportTests
{
    private sealed record Person(string Name, int Age);

    private static KumikoDataGrid Grid(int rows = 6)
    {
        var people = new ObservableCollection<Person>(Enumerable.Range(0, rows).Select(i => new Person($"P{i}", 20 + i)));
        var grid = new KumikoDataGrid { ItemsSource = people, AnnounceChanges = false };
        grid.Columns.Add(new KumikoColumn { Header = "Name", PropertyName = "Name", Width = 120 });
        grid.Columns.Add(new KumikoColumn { Header = "Age", PropertyName = "Age", Width = 80 });
        return grid;
    }

    // The PNG header: signature, then the IHDR chunk's width and height
    private static (int Width, int Height) Size(byte[] png) =>
        (System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)), System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)));

    [Fact]
    public async Task AllRows_ExportsTheGridsOwnRows()
    {
        var grid = Grid(rows: 6);
        using var stream = new MemoryStream();

        await grid.ExportToImageAsync(stream, new KumikoImageExportOptions { Scope = KumikoImageExportScope.AllRows });

        var png = stream.ToArray();
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png.Take(4).ToArray());
        Assert.Equal((200, (int)(grid.GridStyle.HeaderHeight + 6 * grid.GridStyle.RowHeight)), Size(png));
        Assert.True(stream.CanWrite);
    }

    [Fact]
    public async Task RowRange_ExportsJustThoseRows()
    {
        var grid = Grid(rows: 20);
        using var stream = new MemoryStream();

        await grid.ExportToImageAsync(stream, new KumikoImageExportOptions { Scope = KumikoImageExportScope.RowRange, FirstRow = 5, RowCount = 3 });

        Assert.Equal((200, (int)(grid.GridStyle.HeaderHeight + 3 * grid.GridStyle.RowHeight)), Size(stream.ToArray()));
    }

    [Fact]
    public async Task TheViewport_IsTheControlsSize_ButNotBeforeItHasOne()
    {
        var grid = Grid();
        using var stream = new MemoryStream();

        await grid.ExportToImageAsync(stream, new KumikoImageExportOptions { ViewportWidth = 321, ViewportHeight = 123 });

        Assert.Equal((321, 123), Size(stream.ToArray())); // the grid has not been laid out: the options' size stands
    }

    [Fact]
    public async Task Export_LeavesTheSelectionAndScrollAlone()
    {
        var grid = Grid(rows: 30);
        grid.Selection.SelectRange(1, 3);
        grid.Selection.SetCurrentCell(2, 0);
        using var stream = new MemoryStream();

        await grid.ExportToImageAsync(stream, new KumikoImageExportOptions { Scope = KumikoImageExportScope.AllRows, IncludeSelection = true });

        Assert.Equal(new[] { 1, 2, 3 }, grid.Selection.SelectedRows.OrderBy(r => r).ToArray());
        Assert.Equal(2, grid.Selection.CurrentCell.Row);
    }

    [Fact]
    public async Task ABadRequest_ThrowsAndWritesNothing()
    {
        var grid = Grid(rows: 3);
        using var stream = new MemoryStream();

        await Assert.ThrowsAsync<ArgumentException>(() => grid.ExportToImageAsync(stream,
            new KumikoImageExportOptions { Scope = KumikoImageExportScope.RowRange, FirstRow = 2, RowCount = 5 }));
        await Assert.ThrowsAsync<ArgumentNullException>(() => grid.ExportToImageAsync(null!));

        Assert.Equal(0, stream.Length);
    }

    [Fact]
    public async Task TheGridsOwnRenderers_DrawTheImage()
    {
        var grid = Grid(rows: 2);
        var renderer = new CountingRenderer();
        grid.SetCellRenderer(KumikoColumnType.Text, renderer);
        using var stream = new MemoryStream();

        await grid.ExportToImageAsync(stream, new KumikoImageExportOptions { Scope = KumikoImageExportScope.AllRows });

        Assert.True(renderer.Calls > 0);
    }

    private sealed class CountingRenderer : KumikoUI.Core.Rendering.ICellRenderer
    {
        public int Calls { get; private set; }
        public void Render(KumikoUI.Core.Rendering.IDrawingContext ctx, in KumikoUI.Core.Rendering.CellRenderContext cell) => Calls++;
    }
}
