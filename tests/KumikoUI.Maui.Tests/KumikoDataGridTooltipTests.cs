using System.Collections.ObjectModel;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui.Tests;

/// <summary>The MAUI grid's tooltip surface (#344): its bindable properties reach the controller, .</summary>
public class KumikoDataGridTooltipTests
{
    private sealed record Person(string Name, int Age);

    private static KumikoDataGrid Grid()
    {
        var people = new ObservableCollection<Person>(Enumerable.Range(0, 6).Select(i => new Person($"P{i}", 20 + i)));
        var grid = new KumikoDataGrid { ItemsSource = people, AnnounceChanges = false };
        grid.Columns.Add(new KumikoColumn { Header = "Name", PropertyName = "Name", Width = 120 });
        grid.Columns.Add(new KumikoColumn { Header = "Age", PropertyName = "Age", Width = 80 });
        return grid;
    }

    [Fact]
    public void Defaults_AreOff_AndMatchTheController()
    {
        var grid = Grid();

        Assert.Equal(KumikoTooltipMode.Never, grid.CellTooltipMode);
        Assert.Equal(KumikoTooltipMode.Never, grid.HeaderTooltipMode);
        Assert.Equal(TimeSpan.FromMilliseconds(600), grid.TooltipDelay);
        Assert.False(grid.ShowTooltipOnLongPress);
        Assert.Equal(KumikoTooltipMode.Never, grid.InputController.CellTooltipMode);
        Assert.Equal(TimeSpan.FromMilliseconds(600), grid.InputController.TooltipDelay);
    }

    [Fact]
    public void Properties_ReachTheController()
    {
        var grid = Grid();

        grid.CellTooltipMode = KumikoTooltipMode.WhenTruncated;
        grid.HeaderTooltipMode = KumikoTooltipMode.Always;
        grid.TooltipDelay = TimeSpan.FromMilliseconds(250);
        grid.ShowTooltipOnLongPress = true;

        Assert.Equal(KumikoTooltipMode.WhenTruncated, grid.InputController.CellTooltipMode);
        Assert.Equal(KumikoTooltipMode.Always, grid.InputController.HeaderTooltipMode);
        Assert.Equal(TimeSpan.FromMilliseconds(250), grid.InputController.TooltipDelay);
        Assert.True(grid.InputController.ShowTooltipOnLongPress);
    }

    [Fact]
    public void ANegativeDelay_IsZero()
    {
        var grid = Grid();

        grid.TooltipDelay = TimeSpan.FromMilliseconds(-1);

        Assert.Equal(TimeSpan.Zero, grid.InputController.TooltipDelay);
    }

    [Fact]
    public void ABoundProperty_CanBeSetThroughSetValue()
    {
        var grid = Grid();

        grid.SetValue(KumikoDataGrid.CellTooltipModeProperty, KumikoTooltipMode.Always);

        Assert.Equal(KumikoTooltipMode.Always, grid.InputController.CellTooltipMode);
    }
}
