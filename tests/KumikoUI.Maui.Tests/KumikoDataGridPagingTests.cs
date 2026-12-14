using System.Collections.ObjectModel;
using System.Windows.Input;
using KumikoUI.Core.Data;

namespace KumikoUI.Maui.Tests;

/// <summary>The MAUI grid's paging surface (#345): the bindable properties reach Core's pager and its state is mirrored back.</summary>
public class KumikoDataGridPagingTests
{
    private sealed record Row(int Id);

    private sealed class ViewModel : BindableObject
    {
        public static readonly BindableProperty PageProperty = BindableProperty.Create(nameof(Page), typeof(int), typeof(ViewModel), 0);
        public int Page { get => (int)GetValue(PageProperty); set => SetValue(PageProperty, value); }
        public static readonly BindableProperty SizeProperty = BindableProperty.Create(nameof(Size), typeof(int), typeof(ViewModel), 0);
        public int Size { get => (int)GetValue(SizeProperty); set => SetValue(SizeProperty, value); }
    }

    private sealed class EmptyIncrementalSource : IKumikoIncrementalSource
    {
        public bool HasMoreItems => true;
        public Task<int> LoadMoreItemsAsync(int count, CancellationToken cancellationToken) => Task.FromResult(0);
    }

    private static List<Row> Rows(int count) => Enumerable.Range(1, count).Select(i => new Row(i)).ToList();

    private static KumikoDataGrid Grid(int rows = 120) => new() { AnnounceChanges = false, ItemsSource = Rows(rows) };

    [Fact]
    public void Defaults_AreOff()
    {
        var grid = Grid();

        Assert.Equal((0, 0, 1, 120, false), (grid.PageSize, grid.PageIndex, grid.DataSource.Paging.PageCount, grid.DataSource.Paging.TotalItemCount, grid.IsPageLoading));
        Assert.Equal(KumikoPagerPosition.Bottom, grid.PagerPosition);
        Assert.Null(grid.PageSizeOptions);
        Assert.Equal(120, grid.DataSource.RowCount);
    }

    [Fact]
    public void TheProperties_FollowThePager_BothWays()
    {
        var grid = Grid();
        var events = new List<(object?, int)>();
        grid.PageChanged += (s, e) => events.Add((s, e.PageIndex));

        grid.PageSize = 50;
        Assert.Equal((3, 120, 50), (grid.PageCount, grid.TotalItemCount, grid.DataSource.RowCount));

        grid.PageIndex = 9; // clamped
        Assert.Equal(2, grid.PageIndex);
        Assert.Equal(20, grid.DataSource.RowCount);
        Assert.True(grid.PreviousPage());
        Assert.Equal(1, grid.PageIndex);
        Assert.True(grid.NextPage());
        Assert.False(grid.NextPage());
        Assert.True(grid.GoToPage(0));
        Assert.Equal(new[] { 2, 1, 2, 0 }, events.Select(e => e.Item2));
        Assert.All(events, e => Assert.Same(grid, e.Item1));
    }

    [Fact]
    public void BoundPages_AreKept_WhateverTheOrder_AndWrittenBack()
    {
        var vm = new ViewModel { Page = 2, Size = 50 };
        var grid = new KumikoDataGrid { AnnounceChanges = false, BindingContext = vm };
        grid.SetBinding(KumikoDataGrid.PageIndexProperty, nameof(ViewModel.Page));
        grid.SetBinding(KumikoDataGrid.PageSizeProperty, nameof(ViewModel.Size));
        grid.ItemsSource = Rows(120);

        Assert.Equal(2, vm.Page);
        Assert.Equal(101, ((Row)grid.DataSource.GetItem(0)).Id);

        grid.DataSource.Paging.GoToFirst(); // as the drawn pager
        grid.DataSource.Paging.PageSize = 25;

        Assert.Equal((0, 25), (vm.Page, vm.Size));
        vm.Page = 4;
        Assert.Equal(101, ((Row)grid.DataSource.GetItem(0)).Id);
    }

    [Fact]
    public void ARefusedPage_PutsThePropertyBack()
    {
        var grid = Grid();
        grid.PageSize = 50;
        grid.PageChanging += (_, e) => e.Cancel = true;

        grid.PageIndex = 1;

        Assert.Equal(0, grid.PageIndex);
        Assert.Equal(1, ((Row)grid.DataSource.GetItem(0)).Id);
    }

    [Fact]
    public void TheCommand_GetsThePageIndex()
    {
        var grid = Grid();
        var pages = new List<object?>();
        grid.PageSize = 50;
        grid.PageChangedCommand = new Command<object?>(pages.Add);

        grid.GoToPage(1);

        Assert.Equal(new object?[] { 1 }, pages);
    }

    [Fact]
    public void PagingOverAnIncrementalSource_DoesNotThrow_InEitherOrder()
    {
        var first = Grid();
        first.IncrementalSource = new EmptyIncrementalSource();
        first.PageSize = 50;
        Assert.Equal(50, first.DataSource.RowCount);

        var second = Grid();
        second.PageSize = 50;
        second.IncrementalSource = new EmptyIncrementalSource();
        Assert.Equal(50, second.DataSource.RowCount);
        Assert.Equal(KumikoLoadMoreState.Idle, second.LoadMoreState);
    }

    [Fact]
    public void Options_AndPosition_ReachThePager()
    {
        var grid = Grid();
        grid.PageSizeOptions = new[] { 5, 15 };
        grid.PagerPosition = KumikoPagerPosition.None;
        Assert.Equal(new[] { 5, 15 }, grid.DataSource.Paging.PageSizeOptions);
        Assert.Equal(KumikoPagerPosition.None, grid.DataSource.Paging.Position);

        grid.PageSizeOptions = null;
        Assert.Equal(new[] { 10, 25, 50, 100 }, grid.DataSource.Paging.PageSizeOptions);
    }

    [Fact]
    public void AServerPage_MirrorsLoadingAndFailure()
    {
        var pending = new Queue<TaskCompletionSource<KumikoRemoteResult>>();
        var grid = new KumikoDataGrid { AnnounceChanges = false };
        grid.DataSource.Remote.Scheduler = static (callback, state) => callback(state);
        grid.PageSize = 10;
        grid.RemoteSource = new KumikoRemoteSource(KumikoRemoteCapabilities.TotalCount, (_, _) =>
        {
            pending.Enqueue(new TaskCompletionSource<KumikoRemoteResult>());
            return pending.Last().Task;
        });
        int failed = 0;
        grid.PageLoadFailed += (s, _) => { Assert.Same(grid, s); failed++; };

        Assert.True(grid.IsPageLoading);
        Assert.Equal(-1, grid.PageCount);
        pending.Dequeue().SetResult(new KumikoRemoteResult { Items = Rows(10).Cast<object>().ToList(), TotalCount = 35 });
        Assert.Equal((false, 4, 35), (grid.IsPageLoading, grid.PageCount, grid.TotalItemCount));

        grid.NextPage();
        Assert.Equal((true, 1), (grid.IsPageLoading, grid.PageIndex));
        pending.Dequeue().SetException(new TimeoutException());
        Assert.Equal((false, 1), (grid.IsPageLoading, failed));
    }
}
