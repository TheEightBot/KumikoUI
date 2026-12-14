using System.Collections.ObjectModel;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui.Tests;

/// <summary>The stacked headers of the MAUI <see cref="KumikoDataGrid"/> (#346): the <c>ColumnBands</c> collection and band moves.</summary>
public class KumikoDataGridColumnBandsTests
{
    private static KumikoDataGrid NewGrid()
    {
        var grid = new KumikoDataGrid();
        foreach (var (header, band) in new[] { ("A", (string?)null), ("B", "q1"), ("C", "q1"), ("D", "q2") })
            grid.Columns.Add(new KumikoColumn { Header = header, PropertyName = header, Width = 100, BandKey = band });
        grid.ColumnBands.Add(new KumikoColumnBand { Key = "q1", Header = "Q1" });
        grid.ColumnBands.Add(new KumikoColumnBand { Key = "q2", Header = "Q2" });
        return grid;
    }

    [Fact]
    public void TheCollection_StartsEmpty_AndIsNeverNull()
    {
        var grid = new KumikoDataGrid();
        Assert.Empty(grid.ColumnBands);

        grid.ColumnBands = null!;
        Assert.Empty(grid.ColumnBands);
        Assert.Equal(0, grid.DataSource.BandDepth);
    }

    [Fact]
    public void ChangesToTheCollection_ReachTheSource()
    {
        var grid = NewGrid();
        Assert.Equal(1, grid.DataSource.BandDepth);
        Assert.Equal(["q1", "q2"], grid.DataSource.ColumnBands.Select(b => b.Key));

        var first = grid.ColumnBands;
        grid.ColumnBands = new ObservableCollection<KumikoColumnBand> { new() { Key = "q2" } };
        Assert.Equal("q2", Assert.Single(grid.DataSource.ColumnBands).Key);

        first.Clear(); // no longer the grid's
        Assert.Single(grid.DataSource.ColumnBands);
        Assert.Throws<ArgumentException>(() => grid.ColumnBands.Add(new KumikoColumnBand { Key = "x", ParentKey = "y" }));
    }

    [Fact]
    public void ADroppedBand_MovesItsColumns_InTheCollectionToo()
    {
        var grid = NewGrid();
        KumikoColumnReorderedEventArgs? raised = null;
        grid.ColumnReordered += (_, e) => raised = e;
        var controller = grid.InputController;
        var style = grid.GridStyle;
        var scroll = new ScrollState { ViewportWidth = 600, ViewportHeight = 300 };
        var selection = new KumikoSelectionModel(grid.DataSource);

        void Pointer(InputAction action, float x) => controller.HandlePointer(
            new KumikoPointerEventArgs { Action = action, X = x, Y = 10, Button = PointerButton.Primary, ClickCount = 1 },
            scroll, selection, style, grid.DataSource);
        Pointer(InputAction.Pressed, 150);
        Pointer(InputAction.Moved, 170);
        Pointer(InputAction.Moved, 390);
        Pointer(InputAction.Released, 390);

        Assert.Equal(("q1", 2), (raised!.Band!.Key, raised.ColumnCount));
        Assert.Equal("A,D,B,C", string.Join(",", grid.Columns.Select(c => c.Header)));
        Assert.Equal(grid.DataSource.Columns, grid.Columns);
    }
}
