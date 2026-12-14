using KumikoUI.Core.Data;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.Virtualization;

namespace KumikoUI.Core.Tests.Remote;

/// <summary>
/// The filter expression and the filtering search under a remote or virtual source: sent to a source that says it handles
/// them, and otherwise never applied to the loaded window only.
/// </summary>
public class RemoteFilterExpressionAndSearchTests
{
    private const KumikoRemoteCapabilities Basic =
        KumikoRemoteCapabilities.Sort | KumikoRemoteCapabilities.Filter | KumikoRemoteCapabilities.TotalCount;

    private static KumikoFilterExpression AmountAbove(double amount) => KumikoFilterExpression.Where(nameof(Order.Amount),
        new FilterCondition { NumericOperator = NumericFilterOperator.GreaterThan, Value = amount });

    private static List<object> Orders(params int[] ids) =>
        ids.Select(i => (object)new Order(i, i % 2 == 0 ? "East" : "West", i * 10m)).ToList();

    private static (KumikoSource Source, FakeRemoteSource Remote) Create(KumikoRemoteCapabilities capabilities, int total = 100)
    {
        var source = new KumikoSource();
        source.Remote.Scheduler = static (callback, state) => callback(state);
        source.SetColumns(new[]
        {
            new KumikoColumn { PropertyName = nameof(Order.Id), ColumnType = KumikoColumnType.Numeric },
            new KumikoColumn { PropertyName = nameof(Order.Region) },
            new KumikoColumn { PropertyName = nameof(Order.Amount), ColumnType = KumikoColumnType.Numeric },
        });
        var remote = new FakeRemoteSource(capabilities);
        source.RemoteSource = remote;
        remote.Last.Return(Orders(1, 2, 3, 4), total);
        return (source, remote);
    }

    // ── Filter expression ──

    [Theory]
    [InlineData(Basic)]
    [InlineData(KumikoRemoteCapabilities.TotalCount)]
    public void SetFilterExpression_SourceWithoutTheFlag_IsRefusedAndChangesNothing(KumikoRemoteCapabilities capabilities)
    {
        var (source, remote) = Create(capabilities);

        Assert.Throws<InvalidOperationException>(() => source.SetFilterExpression(AmountAbove(25)));

        Assert.Null(source.FilterExpression);
        Assert.Equal(4, source.RowCount);
        Assert.Single(remote.Calls);
    }

    [Fact]
    public void RemoteSource_WithoutTheFlag_IsRefusedWhileAnExpressionIsSet()
    {
        var source = new KumikoSource();
        source.SetColumns(new[] { new KumikoColumn { PropertyName = nameof(Order.Amount), ColumnType = KumikoColumnType.Numeric } });
        source.SetFilterExpression(AmountAbove(25));

        Assert.Throws<InvalidOperationException>(() => source.RemoteSource = new FakeRemoteSource(Basic));
        source.RemoteSource = new FakeRemoteSource(Basic | KumikoRemoteCapabilities.FilterExpression);
        Assert.NotNull(source.RemoteSource);
    }

    [Fact]
    public void SetFilterExpression_SourceWithTheFlag_ReloadsWithIt_AndShowsWhatTheServerReturns()
    {
        var (source, remote) = Create(Basic | KumikoRemoteCapabilities.FilterExpression);
        var changes = new List<KumikoQueryChangedEventArgs>();
        source.QueryChanged += (_, e) => changes.Add(e);

        source.SetFilterExpression(AmountAbove(25));

        Assert.Equal(2, remote.Calls.Count);
        Assert.Equal(KumikoRemoteRequestReason.QueryChanged, remote.Last.Request.Reason);
        Assert.Same(source.FilterExpression, remote.Last.Request.Query.FilterExpression);
        Assert.False(remote.Last.Request.Query.IsEmpty);
        remote.Last.Return(Orders(1, 9), 2); // the server decides, even when the grid would disagree
        Assert.Equal(2, source.RowCount);
        Assert.Equal(KumikoQueryChanges.FilterExpression, Assert.Single(changes).Changes);

        source.ClearAllFilters();
        Assert.Null(remote.Last.Request.Query.FilterExpression);
    }

    [Fact]
    public void SetFilterExpression_WithPaging_AsksForTheFirstPage()
    {
        var (source, remote) = Create(Basic | KumikoRemoteCapabilities.FilterExpression);
        source.Paging.PageSize = 4;
        remote.Last.Return(Orders(1, 2, 3, 4), 100);
        source.Paging.PageIndex = 3;
        remote.Last.Return(Orders(13, 14, 15, 16), 100);

        source.SetFilterExpression(AmountAbove(25));

        Assert.Equal(0, remote.Last.Request.Skip);
    }

    [Fact]
    public void Layout_WithAnExpression_LoadsIntoASourceThatCannotTakeIt_WithoutTheExpression()
    {
        var plain = new KumikoSource();
        plain.SetColumns(new[] { new KumikoColumn { PropertyName = nameof(Order.Amount), ColumnType = KumikoColumnType.Numeric } });
        plain.SetFilterExpression(AmountAbove(25));
        var layout = KumikoLayoutState.Capture(plain);
        var (source, _) = Create(Basic);

        layout.ApplyTo(source);

        Assert.Null(source.FilterExpression);
        Assert.Equal(4, source.RowCount);
    }

    [Fact]
    public void Query_ResolvesColumnKeysToPropertyNames()
    {
        var source = new KumikoSource();
        source.SetColumns(new[] { new KumikoColumn { Key = "total", PropertyName = nameof(Order.Amount) } });

        Assert.Equal(nameof(Order.Amount), source.GetQuery().GetPropertyName("total"));
        Assert.Equal("other", source.GetQuery().GetPropertyName("other"));
    }

    // ── Search ──

    [Fact]
    public void FilteringSearch_SourceWithoutTheFlag_HidesNothing_CountsNothing_AndNeverThrows()
    {
        var (source, remote) = Create(Basic);
        source.SearchFiltersRows = true;

        foreach (string text in new[] { "E", "Ea", "East", "nowhere" })
        {
            source.SearchText = text;
            Assert.Equal(4, source.RowCount);
            Assert.Equal(-1, source.SearchMatchCount); // 4 of 100 rows are loaded: the number is not known
            Assert.False(source.IsFiltered);
            Assert.Equal(string.Empty, source.GetFilterSummary());
        }
        Assert.Single(remote.Calls);
        Assert.Null(remote.Last.Request.Query.SearchText);
    }

    [Fact]
    public void Search_AllRowsOfTheServerLoaded_IsCounted()
    {
        var (source, _) = Create(Basic, total: 4);
        source.SearchText = "East";
        Assert.Equal(2, source.SearchMatchCount);
    }

    [Fact]
    public void FilteringSearch_SourceWithTheFlag_ReloadsWithTheText()
    {
        var (source, remote) = Create(Basic | KumikoRemoteCapabilities.Search);

        source.SearchText = "West"; // only marks matches: the rows stay the same
        Assert.Single(remote.Calls);

        source.SearchFiltersRows = true;
        Assert.Equal("West", remote.Last.Request.Query.SearchText);
        remote.Last.Return(Orders(1, 2), 2); // the server may search columns the grid does not show
        Assert.Equal(2, source.RowCount);
        Assert.True(source.IsFiltered);

        source.SearchText = "";
        Assert.Equal(3, remote.Calls.Count);
        Assert.Null(remote.Last.Request.Query.SearchText);
    }

    [Fact]
    public void SourceWithoutTheFlags_GetsARequestWithoutTheSearch()
    {
        var (source, remote) = Create(Basic);
        source.SearchFiltersRows = true;
        source.SearchText = "East";

        source.SetSort(source.Columns[0], KumikoSortDirection.Ascending);

        Assert.Null(remote.Last.Request.Query.SearchText);
        Assert.Equal("East", source.GetQuery().SearchText); // the grid's own state
    }

    // ── Virtual source ──

    [Fact]
    public void VirtualSourceOverAServer_SendsExpressionAndSearch_WhenItHasTheFlags()
    {
        SynchronizationContext.SetSynchronizationContext(null); // everything runs where the test completes it
        var queries = new List<KumikoQuery>();
        var server = new KumikoRemoteSource(
            Basic | KumikoRemoteCapabilities.FilterExpression | KumikoRemoteCapabilities.Search,
            (request, _) =>
            {
                queries.Add(request.Query);
                return Task.FromResult(new KumikoRemoteResult { Items = Orders(1, 2), TotalCount = 1000 });
            });
        var source = new KumikoSource();
        source.SetColumns(new[] { new KumikoColumn { PropertyName = nameof(Order.Amount), ColumnType = KumikoColumnType.Numeric } });
        source.VirtualSource = new KumikoRemoteVirtualSource(server);

        source.SetFilterExpression(AmountAbove(25));
        Assert.NotNull(queries[^1].FilterExpression);

        source.SearchFiltersRows = true;
        source.SearchText = "5";
        Assert.Equal("5", queries[^1].SearchText);
        Assert.Equal(-1, source.SearchMatchCount);
    }

    [Fact]
    public void VirtualSource_SearchWithoutTheFlag_KeepsTheRowsAndAsksForNothing()
    {
        SynchronizationContext.SetSynchronizationContext(null); // everything runs where the test completes it
        var source = new KumikoSource();
        source.SetColumns(new[] { new KumikoColumn { PropertyName = "Name" } });
        var rows = new FakeVirtualSource(500);
        source.VirtualSource = rows;
        int before = source.RowCount;
        source.SearchFiltersRows = true;
        source.SearchText = "x";
        Assert.Equal(before, source.RowCount);
        Assert.False(source.IsFiltered);
        Assert.Throws<InvalidOperationException>(() => source.SetFilterExpression(AmountAbove(25)));
    }

    [Fact]
    public void LocalSource_ReportsExpressionAndSearchChanges()
    {
        var source = new KumikoSource();
        source.SetColumns(new[] { new KumikoColumn { PropertyName = nameof(Order.Amount), ColumnType = KumikoColumnType.Numeric } });
        source.SetItems(Orders(1, 2, 3));
        var changes = new List<KumikoQueryChangedEventArgs>();
        source.QueryChanged += (_, e) => changes.Add(e);

        using (source.BeginUpdate())
        {
            source.SetFilterExpression(AmountAbove(15));
            source.SearchFiltersRows = true;
            source.SearchText = "3";
        }

        var change = Assert.Single(changes);
        Assert.Equal(KumikoQueryChanges.FilterExpression | KumikoQueryChanges.Search, change.Changes);
        Assert.Equal("3", change.Query.SearchText);
        Assert.NotNull(change.Query.FilterExpression);
        Assert.Equal(1, source.RowCount);
    }
}
