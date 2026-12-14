using KumikoUI.Core.Data;

namespace KumikoUI.Maui.Tests;

/// <summary>The MAUI grid's data virtualization surface (#360): the bindable properties reach Core's virtual source.</summary>
public class KumikoDataGridVirtualTests
{
    private sealed record Row(int Id);

    private sealed class Table : IKumikoVirtualSource
    {
        public Exception? Error { get; set; }

        public Task<int> GetCountAsync(KumikoQuery query, CancellationToken cancellationToken) =>
            Error is { } error ? Task.FromException<int>(error) : Task.FromResult(2_000_000);

        public Task<IReadOnlyList<object>> GetRangeAsync(int start, int count, KumikoQuery query, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<object>>(Enumerable.Range(start, count).Select(i => (object)new Row(i)).ToArray());
    }

    private static KumikoDataGrid Grid()
    {
        SynchronizationContext.SetSynchronizationContext(null); // results are applied at once
        return new KumikoDataGrid { AnnounceChanges = false, ItemsSource = new[] { new Row(1), new Row(2) } };
    }

    [Fact]
    public void Defaults_MatchTheOptions()
    {
        var grid = Grid();
        var options = new KumikoVirtualizationOptions();

        Assert.Null(grid.VirtualSource);
        Assert.Equal((options.PageSize, options.MaxCachedPages, options.PrefetchPages, options.ScrollDebounce),
            (grid.VirtualPageSize, grid.VirtualMaxCachedPages, grid.VirtualPrefetchPages, grid.VirtualScrollDebounce));
    }

    [Fact]
    public void TheSource_ShowsItsRows_AndTheItemsComeBack()
    {
        var grid = Grid();
        grid.VirtualSource = new Table();
        Assert.Equal(2_000_000, grid.DataSource.RowCount);

        grid.VirtualSource = null;
        Assert.Equal(2, grid.DataSource.RowCount);
    }

    [Fact]
    public void TheOptions_ReachTheSource_AndBadValuesAreRefused()
    {
        var grid = Grid();
        grid.VirtualPageSize = 25;
        grid.VirtualMaxCachedPages = 8;
        grid.VirtualPrefetchPages = 0;
        grid.VirtualScrollDebounce = TimeSpan.Zero;

        var options = grid.DataSource.Virtualization;
        Assert.Equal((25, 8, 0, TimeSpan.Zero), (options.PageSize, options.MaxCachedPages, options.PrefetchPages, options.ScrollDebounce));

        grid.SetValue(KumikoDataGrid.VirtualPageSizeProperty, 0);
        grid.SetValue(KumikoDataGrid.VirtualMaxCachedPagesProperty, 0);
        Assert.Equal((25, 8), (options.PageSize, options.MaxCachedPages));
    }

    [Fact]
    public void AFailure_IsRaisedByTheGrid()
    {
        var grid = Grid();
        KumikoRangeLoadFailedEventArgs? failure = null;
        object? raisedBy = null;
        grid.RangeLoadFailed += (sender, e) => (raisedBy, failure) = (sender, e);

        var error = new InvalidOperationException("offline");
        grid.VirtualSource = new Table { Error = error };

        Assert.Same(grid, raisedBy);
        Assert.Same(error, failure!.Error);
    }

    [Fact]
    public void Paging_ExcludesIt()
    {
        var paged = Grid();
        paged.PageSize = 10;
        Assert.Throws<InvalidOperationException>(() => paged.VirtualSource = new Table());

        var virtualGrid = Grid();
        virtualGrid.VirtualSource = new Table();
        Assert.Throws<InvalidOperationException>(() => virtualGrid.PageSize = 10);
    }
}
