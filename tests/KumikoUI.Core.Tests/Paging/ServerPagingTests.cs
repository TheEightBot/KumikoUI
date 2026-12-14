using KumikoUI.Core.Data;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.Remote;

namespace KumikoUI.Core.Tests.Paging;

/// <summary>Server paging (#345): a remote source with a page size asks for one page at a time.</summary>
public class ServerPagingTests
{
    private const KumikoRemoteCapabilities Server =
        KumikoRemoteCapabilities.Sort | KumikoRemoteCapabilities.Filter | KumikoRemoteCapabilities.TotalCount;

    private static (KumikoSource Source, FakeRemoteSource Remote) Create(int pageSize = 10, KumikoRemoteCapabilities capabilities = Server)
    {
        var source = new KumikoSource();
        source.Remote.Scheduler = static (callback, state) => callback(state);
        source.SetColumns(new[]
        {
            new KumikoColumn { PropertyName = nameof(Order.Id), Header = "Id" },
            new KumikoColumn { PropertyName = nameof(Order.Region), Header = "Region" },
            new KumikoColumn { PropertyName = nameof(Order.Amount), Header = "Amount" },
        });
        var remote = new FakeRemoteSource(capabilities);
        source.Paging.PageSize = pageSize;
        source.RemoteSource = remote;
        return (source, remote);
    }

    private static List<object> Page(int from, int count) =>
        Enumerable.Range(from, count).Select(i => (object)new Order(i, i % 2 == 0 ? "East" : "West", i)).ToList();

    private static int[] Ids(KumikoSource source) => Enumerable.Range(0, source.RowCount)
        .Where(r => !source.IsNonDataRow(r)).Select(r => ((Order)source.GetItem(r)).Id).ToArray();

    [Fact]
    public void APage_IsOneRequest_AndItsRowsAreShownAsTheyCame()
    {
        var (source, remote) = Create();
        var call = Assert.Single(remote.Calls);
        Assert.Equal((0, 10, true), (call.Request.Skip, call.Request.Take, call.Request.IncludeTotalCount));
        Assert.Equal((KumikoPagingMode.Server, KumikoPagerState.Loading), (source.Paging.Mode, source.Paging.State));
        Assert.Equal(-1, source.Paging.PageCount);

        call.Return(Page(1, 10), total: 35);

        Assert.Equal((KumikoPagerState.Idle, 4, 35), (source.Paging.State, source.Paging.PageCount, source.Paging.TotalItemCount));
        var pages = new List<int>();
        source.Paging.PageChanged += (_, e) => pages.Add(e.PageIndex);
        Assert.True(source.Paging.GoToPage(3));

        Assert.Equal(2, remote.Calls.Count);
        Assert.Equal((30, 10), (remote.Last.Request.Skip, remote.Last.Request.Take));
        Assert.True(source.Paging.IsLoading);
        Assert.Equal(1, Ids(source)[0]); // the old page stays while the new one loads
        Assert.Empty(pages);

        remote.Last.Return(Page(31, 5), total: 35);

        Assert.Equal(new[] { 31, 32, 33, 34, 35 }, Ids(source));
        Assert.Equal((31, 35), (source.Paging.FirstRowNumber, source.Paging.LastRowNumber));
        Assert.Equal(new[] { 3 }, pages);
        Assert.Equal(2, remote.Calls.Count); // the end of the page loads nothing more
    }

    [Fact]
    public void ANewerPage_CancelsTheOneInFlight_AndALateAnswerIsDropped()
    {
        var (source, remote) = Create();
        remote.Last.Return(Page(1, 10), total: 100);
        source.Paging.GoToPage(2);
        var old = remote.Last;

        source.Paging.GoToPage(5);

        Assert.True(old.Token.IsCancellationRequested);
        remote.Last.Return(Page(51, 10), total: 100);
        old.Return(Page(21, 10), total: 100);
        Assert.Equal(51, Ids(source)[0]);
        Assert.Equal(5, source.Paging.PageIndex);
    }

    [Fact]
    public void AFailedPage_KeepsTheRows_AndReloadRetriesIt()
    {
        var (source, remote) = Create();
        remote.Last.Return(Page(1, 10), total: 100);
        KumikoPageLoadFailedEventArgs? failed = null;
        source.Paging.PageLoadFailed += (_, e) =>
        {
            failed = e;
            e.ErrorText = "No connection";
        };
        source.Paging.GoToNext();

        remote.Last.Fail(new InvalidOperationException("boom"));

        Assert.Equal(1, failed!.PageIndex);
        Assert.Equal("boom", failed.Error.Message);
        Assert.Equal((KumikoPagerState.Failed, "No connection"), (source.Paging.State, source.Paging.ErrorText));
        Assert.Equal(1, Ids(source)[0]);

        source.Paging.Reload();
        Assert.Equal(10, remote.Last.Request.Skip);
        remote.Last.Return(Page(11, 10), total: 100);

        Assert.Equal(KumikoPagerState.Idle, source.Paging.State);
        Assert.Null(source.Paging.LastError);
        Assert.Equal(11, Ids(source)[0]);
    }

    [Fact]
    public void ASort_AsksForTheFirstPage()
    {
        var (source, remote) = Create();
        remote.Last.Return(Page(1, 10), total: 100);
        source.Paging.GoToPage(4);
        remote.Last.Return(Page(41, 10), total: 100);

        source.SetSort(source.Columns[0], KumikoSortDirection.Descending, 1);

        Assert.Equal(0, source.Paging.PageIndex);
        Assert.Equal(0, remote.Last.Request.Skip);
        Assert.Single(remote.Last.Request.Query.Sorts);
        Assert.Equal(3, remote.Calls.Count);
    }

    [Fact]
    public void AnUnknownTotal_StepsUntilAShortPage()
    {
        var (source, remote) = Create(capabilities: KumikoRemoteCapabilities.Sort);
        remote.Last.Return(Page(1, 10));

        Assert.Equal(-1, source.Paging.PageCount);
        Assert.True(source.Paging.CanGoNext);
        Assert.False(source.Paging.CanGoLast);
        Assert.False(source.Paging.GoToLast());

        source.Paging.GoToNext();
        remote.Last.Return(Page(11, 4));

        Assert.False(source.Paging.CanGoNext);
        Assert.Equal((11, 14), (source.Paging.FirstRowNumber, source.Paging.LastRowNumber));
    }

    [Fact]
    public void RowsDeletedOnTheServer_MoveToTheLastPageThereIs()
    {
        var (source, remote) = Create();
        remote.Last.Return(Page(1, 10), total: 100);
        source.Paging.GoToLast();

        remote.Last.Return(Page(0, 0), total: 25);

        Assert.Equal(2, source.Paging.PageIndex);
        Assert.Equal(20, remote.Last.Request.Skip);
        remote.Last.Return(Page(21, 5), total: 25);
        Assert.Equal(21, Ids(source)[0]);
        Assert.Equal(3, source.Paging.PageCount);
    }

    [Fact]
    public void APageSizeChange_AsksForThePageWithTheFirstRow()
    {
        var (source, remote) = Create();
        remote.Last.Return(Page(1, 10), total: 100);
        source.Paging.GoToPage(7);
        remote.Last.Return(Page(71, 10), total: 100);

        source.Paging.PageSize = 25;

        Assert.Equal((50, 25), (remote.Last.Request.Skip, remote.Last.Request.Take));
        Assert.Equal(2, source.Paging.PageIndex);
    }

    [Fact]
    public void Groups_AreMadeOfTheLoadedPage()
    {
        var (source, remote) = Create(capabilities: Server | KumikoRemoteCapabilities.Group);
        source.AddGroupDescription(new GroupDescription(nameof(Order.Region)));
        Assert.False(remote.Last.Request.ReturnsGroups);

        remote.Last.Return(Page(1, 10), total: 100);

        Assert.Equal(10, Ids(source).Length);
        Assert.Equal(12, source.RowCount);
    }

    [Fact]
    public void ThePageBeforeTheSource_IsAskedForFirst()
    {
        var source = new KumikoSource();
        source.Remote.Scheduler = static (callback, state) => callback(state);
        source.Paging.PageSize = 10;
        source.Paging.PageIndex = 3;
        var remote = new FakeRemoteSource(Server);

        source.RemoteSource = remote;

        Assert.Equal(30, Assert.Single(remote.Calls).Request.Skip);
        remote.Last.Return(Page(31, 10), total: 100);
        Assert.Equal(3, source.Paging.PageIndex);
    }
}
