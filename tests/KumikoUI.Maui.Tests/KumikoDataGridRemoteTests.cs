using KumikoUI.Core.Data;

namespace KumikoUI.Maui.Tests;

/// <summary>The MAUI grid's remote view surface (#359): the bindable properties reach Core's remote view and its state is mirrored back.</summary>
public class KumikoDataGridRemoteTests
{
    private sealed record Row(int Id);

    private sealed class PendingRemoteSource : IKumikoRemoteSource
    {
        public KumikoRemoteCapabilities Capabilities => KumikoRemoteCapabilities.Sort;
        public List<(KumikoRemoteRequest Request, TaskCompletionSource<KumikoRemoteResult> Pending)> Calls { get; } = new();

        public Task<KumikoRemoteResult> QueryAsync(KumikoRemoteRequest request, CancellationToken cancellationToken)
        {
            var pending = new TaskCompletionSource<KumikoRemoteResult>();
            Calls.Add((request, pending));
            return pending.Task;
        }
    }

    private static KumikoDataGrid Grid()
    {
        var grid = new KumikoDataGrid { ItemsSource = new List<Row> { new(1) }, AnnounceChanges = false };
        grid.DataSource.Remote.Scheduler = static (callback, state) => callback(state);
        return grid;
    }

    [Fact]
    public void Defaults_MatchTheRemoteView()
    {
        var grid = Grid();

        Assert.Null(grid.RemoteSource);
        Assert.Equal(KumikoRemoteView.DefaultWindowSize, grid.RemoteWindowSize);
        Assert.Equal(KumikoRemoteState.Idle, grid.RemoteState);
    }

    [Fact]
    public void RemoteSource_ReachesTheSource_AndTheStateIsMirrored()
    {
        var grid = Grid();
        var server = new PendingRemoteSource();
        grid.RemoteWindowSize = 25;

        grid.RemoteSource = server;

        Assert.Same(server, grid.DataSource.RemoteSource);
        var (request, pending) = Assert.Single(server.Calls);
        Assert.Equal(25, request.Take);
        Assert.Equal(KumikoRemoteState.Loading, grid.RemoteState);
        Assert.Equal(0, grid.DataSource.RowCount);

        pending.SetResult(new KumikoRemoteResult { Items = new object[] { new Row(7), new Row(8) } });

        Assert.Equal(KumikoRemoteState.Idle, grid.RemoteState);
        Assert.Equal(2, grid.DataSource.RowCount);

        grid.RemoteSource = null;
        Assert.Equal(1, grid.DataSource.RowCount); // the ItemsSource again
    }

    [Fact]
    public void FilterExpression_RefusedByTheRemoteSource_LeavesThePropertyAtTheOneInForce()
    {
        var grid = Grid();
        grid.RemoteSource = new PendingRemoteSource();

        Assert.Throws<InvalidOperationException>(() => grid.FilterExpression =
            KumikoUI.Core.Models.KumikoFilterExpression.Where("Id", new KumikoUI.Core.Models.FilterCondition { Value = 1d }));

        Assert.Null(grid.FilterExpression);
        Assert.Null(grid.DataSource.FilterExpression);
    }

    [Fact]
    public async Task RemoteQueryFailed_IsRaisedWithTheGridAsSender_AndReloadRetries()
    {
        var grid = Grid();
        var server = new PendingRemoteSource();
        grid.RemoteSource = server;
        object? sender = null;
        grid.RemoteQueryFailed += (s, _) => sender = s;

        server.Calls[0].Pending.SetException(new TimeoutException());

        Assert.Same(grid, sender);
        Assert.Equal(KumikoRemoteState.Failed, grid.RemoteState);

        var reload = grid.ReloadRemoteAsync();
        Assert.Equal(2, server.Calls.Count);
        server.Calls[1].Pending.SetResult(new KumikoRemoteResult());
        await reload.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(KumikoRemoteState.Idle, grid.RemoteState);
    }
}
