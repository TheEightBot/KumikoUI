using System.Collections.ObjectModel;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui.Tests;

/// <summary>The MAUI grid's pinned rows surface (#356): the properties reach the source, and bound lists stay in step.</summary>
public class KumikoDataGridPinningTests
{
    private sealed record Item(string Name);

    private static (KumikoDataGrid Grid, ObservableCollection<Item> Items) Create()
    {
        var items = new ObservableCollection<Item>(Enumerable.Range(0, 6).Select(i => new Item($"N{i}")));
        var grid = new KumikoDataGrid { ItemsSource = items, AnnounceChanges = false };
        grid.Columns.Add(new KumikoColumn { Header = "Name", PropertyName = "Name" });
        return (grid, items);
    }

    private static string Rows(KumikoDataGrid grid) =>
        string.Join(' ', Enumerable.Range(0, grid.DataSource.RowCount).Select(r => ((Item)grid.DataSource.GetItem(r)).Name));

    [Fact]
    public void Defaults_PinNothing()
    {
        var grid = new KumikoDataGrid();

        Assert.Null(grid.PinnedTopItems);
        Assert.Null(grid.PinnedBottomItems);
        Assert.Null(grid.PinnedItemSelector);
        Assert.False(grid.FilterPinnedItems);
        Assert.Equal(0, grid.FrozenBottomRowCount);
    }

    [Fact]
    public void BoundLists_AreFollowed_AndWrittenTo()
    {
        var (grid, items) = Create();
        var top = new ObservableCollection<Item> { items[4] };

        grid.PinnedTopItems = top;
        grid.PinnedBottomItems = new List<object> { items[0] };
        Assert.Equal("N4 N1 N2 N3 N5 N0", Rows(grid));

        top.Add(items[2]);
        Assert.Equal("N4 N2 N1 N3 N5 N0", Rows(grid));

        grid.Pin(items[5], KumikoPinPosition.Top);
        grid.Unpin(items[4]);
        Assert.Equal(new[] { items[2], items[5] }, top);
        Assert.Equal("N2 N5 N1 N3 N4 N0", Rows(grid));

        grid.PinnedTopItems = null;
        Assert.Equal("N1 N2 N3 N4 N5 N0", Rows(grid));
    }

    [Fact]
    public void Pin_WorksWithoutBoundLists_AndRaisesTheEvent()
    {
        var (grid, items) = Create();
        var events = new List<KumikoPinnedItemsChangedEventArgs>();
        grid.PinnedItemsChanged += (_, e) => events.Add(e);

        grid.Pin(items[3], KumikoPinPosition.Bottom);

        Assert.Equal("N0 N1 N2 N4 N5 N3", Rows(grid));
        Assert.Equal(new object[] { items[3] }, Assert.Single(events).Added);
    }

    [Fact]
    public void Selector_Filter_AndFrozenBottomRows_ReachTheSource_AndSurviveAThemeChange()
    {
        var (grid, _) = Create();
        grid.PinnedItemSelector = o => ((Item)o).Name == "N3" ? KumikoPinPosition.Top : KumikoPinPosition.None;
        grid.FrozenBottomRowCount = 2;
        grid.FilterPinnedItems = true;
        grid.Theme = KumikoThemeMode.Dark;

        Assert.Equal("N3 N0 N1 N2 N4 N5", Rows(grid));
        Assert.True(grid.DataSource.FilterPinnedItems);
        Assert.Equal((1, 2), (grid.DataSource.FixedTopRowCount, grid.DataSource.FixedBottomRowCount));
        Assert.Equal(KumikoTheme.Create(KumikoThemeMode.Dark).PinnedRowBackgroundColor, grid.GridStyle.PinnedRowBackgroundColor);
    }
}
