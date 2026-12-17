using System.Collections.ObjectModel;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Maui.Tests;

/// <summary>The MAUI grid's row details surface (#341): the properties, methods, events and command reach the source.</summary>
public class KumikoDataGridRowDetailsTests
{
    private sealed record Item(string Name);

    private static (KumikoDataGrid Grid, ObservableCollection<Item> Items) Create()
    {
        var items = new ObservableCollection<Item>(Enumerable.Range(0, 4).Select(i => new Item($"N{i}")));
        var grid = new KumikoDataGrid
        {
            ItemsSource = items, AnnounceChanges = false, RowDetailsRenderer = new KumikoFieldListRowDetails(),
        };
        grid.Columns.Add(new KumikoRowDetailsColumn());
        grid.Columns.Add(new KumikoColumn { Header = "Name", PropertyName = "Name" });
        return (grid, items);
    }

    [Fact]
    public void Defaults_MatchCore()
    {
        var grid = new KumikoDataGrid();
        var core = new KumikoSource().RowDetails;

        Assert.Null(grid.RowDetailsRenderer);
        Assert.Equal(core.Triggers, grid.RowDetailsTriggers);
        Assert.Equal(core.HeightMode, grid.RowDetailsHeightMode);
        Assert.Equal(core.Height, grid.RowDetailsHeight);
        Assert.True(double.IsNaN(grid.RowDetailsMinHeight) && double.IsNaN(grid.RowDetailsMaxHeight));
        Assert.Equal(core.AllowMultipleExpanded, grid.AllowMultipleRowDetails);
        Assert.Null(grid.HasRowDetailsPredicate);
        Assert.False(grid.DataSource.RowDetails.IsEnabled);
    }

    [Fact]
    public void Properties_ReachTheSource_AndSurviveAThemeAndItemsChange()
    {
        var (grid, items) = Create();
        grid.RowDetailsTriggers = KumikoRowDetailsTriggers.RowTap | KumikoRowDetailsTriggers.Toggle;
        grid.RowDetailsHeightMode = KumikoRowDetailsHeightMode.Auto;
        grid.RowDetailsHeight = 80;
        grid.RowDetailsMinHeight = 30;
        grid.RowDetailsMaxHeight = 200;
        grid.AllowMultipleRowDetails = false;
        grid.HasRowDetailsPredicate = o => ((Item)o).Name != "N0";
        grid.Theme = KumikoThemeMode.Dark;
        grid.ItemsSource = new List<Item> { items[0], items[1] };

        var details = grid.DataSource.RowDetails;
        Assert.Same(grid.RowDetailsRenderer, details.Renderer);
        Assert.Equal(KumikoRowDetailsTriggers.RowTap | KumikoRowDetailsTriggers.Toggle, details.Triggers);
        Assert.Equal(KumikoRowDetailsHeightMode.Auto, details.HeightMode);
        Assert.Equal((80f, 30f, 200f), (details.Height, details.MinHeight, details.MaxHeight));
        Assert.False(details.AllowMultipleExpanded);
        Assert.False(grid.ExpandRowDetails(items[0]));
        Assert.True(grid.ExpandRowDetails(items[1]));
        grid.RowDetailsMinHeight = double.NaN;
        Assert.Null(details.MinHeight);
        Assert.Equal(KumikoTheme.Create(KumikoThemeMode.Dark).RowDetailsBackgroundColor, grid.GridStyle.RowDetailsBackgroundColor);
    }

    [Fact]
    public void Methods_RaiseTheEvents_AndExecuteTheCommand()
    {
        var (grid, items) = Create();
        var log = new List<string>();
        grid.RowDetailsExpanding += (_, e) =>
        {
            log.Add($"ing {((Item)e.DataItem).Name}");
            e.Cancel = ReferenceEquals(e.DataItem, items[3]);
        };
        grid.RowDetailsExpandedChanged += (_, e) => log.Add($"ed {((Item)e.DataItem).Name} {e.IsExpanded}");
        grid.RowDetailsExpandedCommand = new Command<KumikoRowDetailsChangedEventArgs>(e => log.Add($"cmd {((Item)e.DataItem).Name}"));

        Assert.True(grid.ExpandRowDetails(items[1]));
        Assert.True(grid.IsRowDetailsExpanded(items[1]));
        Assert.False(grid.ToggleRowDetails(items[3]));
        Assert.True(grid.CollapseRowDetails(items[1]));
        Assert.Equal(new[] { "ing N1", "cmd N1", "ed N1 True", "ing N3", "ing N1", "cmd N1", "ed N1 False" }, log);

        grid.ExpandAllRowDetails();
        Assert.Equal(3, grid.DataSource.RowDetails.ExpandedCount);
        grid.CollapseAllRowDetails();
        Assert.Equal(0, grid.DataSource.RowDetails.ExpandedCount);
    }
}
