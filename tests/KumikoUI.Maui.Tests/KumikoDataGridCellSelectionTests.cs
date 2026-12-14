using KumikoUI.Core.Models;

namespace KumikoUI.Maui.Tests;

/// <summary>The MAUI grid's cell selection surface (#336).</summary>
public class KumikoDataGridCellSelectionTests
{
    private sealed record Row(int Id, string Name);

    private static KumikoDataGrid Grid()
    {
        var grid = new KumikoDataGrid
        {
            ItemsSource = Enumerable.Range(0, 5).Select(i => new Row(i, $"R{i}")).ToList(),
            AnnounceChanges = false,
        };
        grid.Columns.Add(new KumikoColumn { Header = "Id", PropertyName = "Id" });
        grid.Columns.Add(new KumikoColumn { Header = "Name", PropertyName = "Name" });
        return grid;
    }

    [Fact]
    public void Defaults_SelectRows()
    {
        var grid = Grid();
        Assert.Equal(KumikoSelectionUnit.Row, grid.GridSelectionUnit);
        Assert.Equal(KumikoHeaderClickAction.Sort, grid.HeaderClickAction);
        grid.Selection.SelectAll();
        Assert.True(grid.CellSelection.IsEmpty);
    }

    [Fact]
    public void CellSelection_IsRepublished_BeforeTheEvent_AndWhenTheViewMoves()
    {
        var grid = Grid();
        grid.GridSelectionUnit = KumikoSelectionUnit.Cell;
        var seen = new List<long>();
        grid.SelectionChanged += (_, _) => seen.Add(grid.CellSelection.CellCount);

        grid.Selection.SelectRange(new CellPosition(0, 0), new CellPosition(1, 0));
        Assert.Equal(new[] { 2L }, seen);
        Assert.Empty(grid.SelectedItems!);

        grid.DataSource.SetSort(grid.Columns[0], KumikoSortDirection.Descending);
        Assert.Equal(new KumikoCellRange(3, 4, 0, 0), Assert.Single(grid.CellSelection.Ranges));

        grid.Selection.SelectRows(1, 2, add: false);
        Assert.Equal(2, grid.SelectedItems!.Count);
        Assert.Equal(2, grid.SelectedIndex); // no current cell: the item added last

        grid.GridSelectionUnit = KumikoSelectionUnit.Row;
        Assert.True(grid.CellSelection.IsEmpty);
        Assert.Null(grid.SelectedItem);
    }

    [Fact]
    public void ABoundListWithManyItems_IsRefilled()
    {
        var grid = new KumikoDataGrid { ItemsSource = Enumerable.Range(0, 3000).Select(i => new Row(i, "")).ToList(), AnnounceChanges = false };
        grid.Columns.Add(new KumikoColumn { Header = "Id", PropertyName = "Id" });
        grid.GridSelectionUnit = KumikoSelectionUnit.Cell;
        var bound = new System.Collections.ObjectModel.ObservableCollection<object>();
        grid.SelectedItems = bound;

        grid.Selection.SelectAll();
        Assert.Equal(3000, bound.Count);
        grid.Selection.SelectCell(5, 0); // the only column: the row is full
        Assert.Single(bound);
        bound.Add(grid.DataSource.GetItem(7));
        Assert.Equal(new[] { 5, 7 }, grid.Selection.SelectedRows);
    }

    [Fact]
    public void HeaderClickAction_ReachesTheModel()
    {
        var grid = Grid();
        grid.HeaderClickAction = KumikoHeaderClickAction.SelectColumn;
        Assert.Equal(KumikoHeaderClickAction.SelectColumn, grid.Selection.HeaderClickAction);
    }
}
