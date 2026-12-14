using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui.Tests;

/// <summary>The MAUI grid's cut and clear surface (#387).</summary>
public class KumikoDataGridClearingTests
{
    private sealed class Row { public string? Name { get; set; } = "old"; public int Age { get; set; } = 5; }

    private sealed class FakeClipboard : IKumikoClipboard
    {
        public string? Text;
        public bool TrySetText(string value) { Text = value; return true; }
        public Task<string?> GetTextAsync() => Task.FromResult(Text);
    }

    [Fact]
    public void CutSelection_AndClearSelectedCells_ChangeTheSelectedCells()
    {
        var rows = new List<Row> { new(), new() };
        var clipboard = new FakeClipboard();
        var grid = new KumikoDataGrid { ItemsSource = rows, AnnounceChanges = false, Clipboard = clipboard };
        grid.Columns.Add(new KumikoColumn { PropertyName = "Name" });
        grid.Columns.Add(new KumikoColumn { PropertyName = "Age", ColumnType = KumikoColumnType.Numeric });
        var cleared = new List<bool>();
        grid.CellsCleared += (_, e) => cleared.Add(e.IsCut);

        grid.Selection.SelectAll();
        Assert.False(grid.CutSelection() || grid.ClearSelectedCells()); // rows are selected

        grid.GridSelectionUnit = KumikoSelectionUnit.Cell;
        grid.Selection.SelectCell(0, 0);
        Assert.True(grid.CutSelection());
        Assert.Equal("old\r\n", clipboard.Text);
        grid.Selection.SelectCell(1, 1);
        Assert.True(grid.ClearSelectedCells());
        Assert.Equal((null, 5, "old", 0), (rows[0].Name, rows[0].Age, rows[1].Name, rows[1].Age));
        Assert.Equal(new[] { true, false }, cleared);

        grid.CellsClearing += (_, e) => e.Cancel = true;
        Assert.False(grid.ClearSelectedCells());
    }

    [Fact]
    public void AllowCellClearing_ReachesTheController()
    {
        Assert.True(new KumikoDataGrid().InputController.AllowCellClearing);
        Assert.False(new KumikoDataGrid { AllowCellClearing = false }.InputController.AllowCellClearing);
    }
}
