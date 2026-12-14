using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui.Tests;

/// <summary>Freezing columns by the user (#381) on the MAUI grid: the property, the event and the grid's own column order.</summary>
public class KumikoDataGridFreezingTests
{
    [Fact]
    public void AllowColumnFreezing_IsOffByDefault_AndReachesTheController()
    {
        var grid = new KumikoDataGrid();
        Assert.False(grid.AllowColumnFreezing);
        Assert.False(grid.InputController.AllowColumnFreezing);
        grid.AllowColumnFreezing = true;
        Assert.True(grid.InputController.AllowColumnFreezing);
    }

    [Fact]
    public void SetColumnFreezeMode_MovesTheColumnInTheGridsColumnsToo()
    {
        var grid = new KumikoDataGrid { AnnounceChanges = false };
        grid.Columns.Add(new KumikoColumn { Header = "A" });
        grid.Columns.Add(new KumikoColumn { Header = "B", FreezeMode = ColumnFreezeMode.Left });
        grid.Columns.Add(new KumikoColumn { Header = "C" });
        grid.DataSource.SetColumnFreezeMode(grid.Columns[0], ColumnFreezeMode.Left);
        Assert.Equal(new[] { "B", "A", "C" }, grid.Columns.Select(c => c.Header));
        Assert.Equal(grid.Columns, grid.DataSource.Columns);
    }
}
