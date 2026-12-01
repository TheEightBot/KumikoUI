using System.Collections.ObjectModel;
using KumikoUI.Core.Models;

namespace KumikoUI.Maui.Tests;

/// <summary>
/// The MAUI grid's cross-thread settings (#410): the bindable properties forward to the data source, and the grid gives
/// the source its dispatcher for posting updates to the UI thread.
/// </summary>
public class KumikoDataGridCrossThreadTests
{
    [Fact]
    public void TheProperties_DefaultLikeTheSource_AndForwardToIt()
    {
        var grid = new KumikoDataGrid();
        Assert.Equal(KumikoCrossThreadChanges.Reject, grid.CrossThreadChanges);
        Assert.Equal(TimeSpan.FromMilliseconds(100), grid.CrossThreadUpdateInterval);
        Assert.Null(grid.CollectionSyncRoot);
        Assert.IsType<KumikoDispatcherContext>(grid.DataSource.HostContext);

        var root = new object();
        grid.CrossThreadChanges = KumikoCrossThreadChanges.Marshal;
        grid.CrossThreadUpdateInterval = TimeSpan.FromMilliseconds(250);
        grid.CollectionSyncRoot = root;
        Assert.Equal(KumikoCrossThreadChanges.Marshal, grid.DataSource.CrossThreadChanges);
        Assert.Equal(TimeSpan.FromMilliseconds(250), grid.DataSource.CrossThreadUpdateInterval);
        Assert.Same(root, grid.DataSource.CollectionSyncRoot);

        grid.CrossThreadUpdateInterval = TimeSpan.FromMilliseconds(-1); // rejected by the property's validation
        Assert.Equal(TimeSpan.FromMilliseconds(250), grid.DataSource.CrossThreadUpdateInterval);
    }

    [Fact]
    public void InMarshalMode_ABackgroundAdd_DoesNotThrow_AndIsShownAfterTheUpdate()
    {
        var items = new ObservableCollection<string> { "a", "b" };
        var root = new object();
        var grid = new KumikoDataGrid
        {
            CrossThreadChanges = KumikoCrossThreadChanges.Marshal,
            CrossThreadUpdateInterval = TimeSpan.FromHours(1), // the timer never fires during the test
            CollectionSyncRoot = root,
            ItemsSource = items,
        };

        var worker = new Thread(() =>
        {
            lock (root) items.Add("c");
        });
        worker.Start();
        worker.Join();

        // Until the update the grid reads its copy; Refresh applies a pending update at once.
        Assert.Equal(2, grid.DataSource.RowCount);
        grid.DataSource.Refresh();
        Assert.Equal(3, grid.DataSource.RowCount);
    }
}
