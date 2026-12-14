using System.Collections.ObjectModel;
using KumikoUI.Core.Data;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Remote;

/// <summary>
/// The remote view contract (#359): the query snapshot and its change event, and a source that pushes sort, filter,
/// grouping, summaries and row windows to a fake server with latency, cancellation, failure and retry.
/// </summary>
public class RemoteViewTests
{
    private const KumikoRemoteCapabilities ServerQuery =
        KumikoRemoteCapabilities.Sort | KumikoRemoteCapabilities.Filter | KumikoRemoteCapabilities.TotalCount;

    private static (KumikoSource Source, KumikoColumn Id, KumikoColumn Region, KumikoColumn Amount) CreateSource(
        bool immediate = true)
    {
        var source = new KumikoSource();
        if (immediate) source.Remote.Scheduler = static (callback, state) => callback(state); // xUnit installs a context
        var id = new KumikoColumn { PropertyName = nameof(Order.Id), Header = "Id" };
        var region = new KumikoColumn { PropertyName = nameof(Order.Region), Header = "Region" };
        var amount = new KumikoColumn { PropertyName = nameof(Order.Amount), Header = "Amount" };
        source.SetColumns(new[] { id, region, amount });
        return (source, id, region, amount);
    }

    private static List<object> Orders(params int[] ids) =>
        ids.Select(i => (object)new Order(i, i % 2 == 0 ? "East" : "West", i * 10m)).ToList();

    private static List<int> RowIds(KumikoSource source) =>
        Enumerable.Range(0, source.RowCount).Where(r => !source.IsNonDataRow(r)).Select(r => ((Order)source.GetItem(r)).Id).ToList();

    // ── Query snapshot and QueryChanged ──

    [Fact]
    public void GetQuery_SnapshotsSortsInPriorityOrder_FiltersAndGroups()
    {
        var (source, id, region, amount) = CreateSource();
        var keyed = new KumikoColumn { ValueAccessor = o => ((Order)o).Id, Key = "OrderId", Header = "Key" };
        source.SetColumns(new[] { id, region, amount, keyed });
        source.SetSort(amount, KumikoSortDirection.Descending, 1);
        source.SetSort(keyed, KumikoSortDirection.Ascending, 2);
        var filter = new FilterDescription(region) { SelectedValues = new HashSet<string> { "East" } };
        source.SetColumnFilter(region, filter);
        source.AddGroupDescription(new GroupDescription(nameof(Order.Region)));

        var query = source.GetQuery();

        Assert.Equal(new[]
        {
            new KumikoSortState("Amount", KumikoSortDirection.Descending),
            new KumikoSortState("OrderId", KumikoSortDirection.Ascending),
        }, query.Sorts);
        Assert.Same(filter, Assert.Single(query.Filters));
        Assert.Same(filter, query.FindFilter("region"));
        Assert.Equal(nameof(Order.Region), Assert.Single(query.Groups).PropertyName);
        Assert.False(query.IsEmpty);
        Assert.True(KumikoQuery.Empty.IsEmpty);
    }

    [Fact]
    public void QueryChanged_IsRaisedOncePerChange_AfterTheChangedEvent()
    {
        var (source, id, region, _) = CreateSource();
        source.SetItems(Orders(1, 2, 3));
        var log = new List<string>();
        source.SortColumnsChanged += (_, _) => log.Add("SortColumnsChanged");
        source.FilterChanged += (_, _) => log.Add("FilterChanged");
        source.QueryChanged += (_, e) => log.Add($"QueryChanged:{e.Changes}:{e.Query.Sorts.Count}");

        source.ToggleSort(id);
        source.SetColumnFilter(region, new FilterDescription(region) { SelectedValues = new HashSet<string> { "East" } });
        source.AddGroupDescription(new GroupDescription(nameof(Order.Region)));

        Assert.Equal(new[]
        {
            "SortColumnsChanged", "QueryChanged:Sort:1",
            "FilterChanged", "QueryChanged:Filter:1",
            "QueryChanged:Group:1",
        }, log);
    }

    [Fact]
    public void QueryChanged_InABatch_IsRaisedOnceAtEndUpdate_WithEveryChange()
    {
        var (source, id, region, _) = CreateSource();
        source.SetItems(Orders(1, 2, 3));
        var raised = new List<KumikoQueryChanges>();
        source.QueryChanged += (_, e) => raised.Add(e.Changes);

        using (source.BeginUpdate())
        {
            source.ToggleSort(id);
            source.SetColumnFilter(region, new FilterDescription(region) { SelectedValues = new HashSet<string> { "West" } });
            Assert.Empty(raised);
        }

        Assert.Equal(KumikoQueryChanges.Sort | KumikoQueryChanges.Filter, Assert.Single(raised));
    }

    [Fact]
    public void QueryChanged_IsNotRaised_WhenTheChangeIsCanceledOrChangesNothing()
    {
        var (source, id, _, _) = CreateSource();
        source.SetItems(Orders(1, 2));
        int raised = 0;
        source.QueryChanged += (_, _) => raised++;
        source.SortColumnsChanging += (_, e) => e.Cancel = true;

        source.ToggleSort(id);
        source.ClearAllFilters();       // nothing to clear
        source.ClearGroupDescriptions(); // no groups
        source.RemoveGroupDescription("Missing");

        Assert.Equal(0, raised);
    }

    [Fact]
    public void WithoutARemoteSource_TheViewIsLocalAsBefore()
    {
        var (source, id, _, _) = CreateSource();
        source.SetItems(Orders(3, 1, 2));

        source.ToggleSort(id);

        Assert.Equal(new[] { 1, 2, 3 }, RowIds(source));
        Assert.False(source.Remote.IsActive);
        Assert.Equal(KumikoRemoteState.Idle, source.Remote.State);
        Assert.Null(source.RemoteSource);
    }

    // ── Loading ──

    [Fact]
    public void SettingTheRemoteSource_SendsTheFirstWindow_AndShowsItsRowsInServerOrder()
    {
        var (source, id, _, _) = CreateSource();
        source.SetItems(Orders(1, 2, 3));
        source.SetSort(id, KumikoSortDirection.Ascending);
        var server = new FakeRemoteSource(ServerQuery);

        source.RemoteSource = server;

        var call = Assert.Single(server.Calls);
        Assert.Equal(KumikoRemoteRequestReason.Load, call.Request.Reason);
        Assert.Equal(0, call.Request.Skip);
        Assert.Equal(KumikoRemoteView.DefaultWindowSize, call.Request.Take);
        Assert.True(call.Request.IncludeTotalCount);
        Assert.Null(call.Request.GroupPath);
        Assert.False(call.Request.ReturnsGroups);
        Assert.Single(call.Request.Query.Sorts);
        Assert.Equal(0, source.RowCount); // the bound items are kept aside
        Assert.True(source.Remote.IsLoading);

        call.Return(Orders(30, 10, 20), total: 1234);

        Assert.Equal(new[] { 30, 10, 20 }, RowIds(source)); // the server sorted: no local re-sort
        Assert.Equal(1234, source.Remote.TotalCount);
        Assert.Equal(KumikoRemoteState.Idle, source.Remote.State);
    }

    [Fact]
    public void ClearingTheRemoteSource_ShowsTheBoundItemsAgain_IncludingItemsBoundMeanwhile()
    {
        var (source, _, _, _) = CreateSource();
        source.SetItems(Orders(1, 2));
        var server = new FakeRemoteSource(ServerQuery);
        source.RemoteSource = server;
        server.Last.Return(Orders(9));
        var later = new ObservableCollection<object>(Orders(5, 6, 7));

        source.SetItems(later); // kept aside, not shown
        Assert.Equal(new[] { 9 }, RowIds(source));

        source.RemoteSource = null;
        Assert.Equal(new[] { 5, 6, 7 }, RowIds(source));
        later.Add(new Order(8, "East", 1));
        Assert.Equal(new[] { 5, 6, 7, 8 }, RowIds(source)); // observed again
    }

    [Fact]
    public void ASortChange_SendsOneRequestWithTheNewSort_AndResetsTheWindow()
    {
        var (source, _, _, amount) = CreateSource();
        var server = new FakeRemoteSource(ServerQuery);
        source.RemoteSource = server;
        server.Last.Return(Orders(1, 2));
        source.Remote.SetWindow(200, 50);
        server.Last.Return(Orders(3));
        Assert.Equal(200, server.Last.Request.Skip);

        source.ToggleSort(amount);

        Assert.Equal(3, server.Calls.Count);
        var request = server.Last.Request;
        Assert.Equal(KumikoRemoteRequestReason.QueryChanged, request.Reason);
        Assert.Equal(new KumikoSortState("Amount", KumikoSortDirection.Ascending), Assert.Single(request.Query.Sorts));
        Assert.Equal(0, request.Skip);
        Assert.Equal(50, request.Take);
    }

    [Fact]
    public void SortFilterAndGroupChangesInOneBatch_SendOneCoalescedRequest()
    {
        var (source, id, region, _) = CreateSource();
        var server = new FakeRemoteSource(ServerQuery);
        source.RemoteSource = server;
        server.Last.Return(Orders(1));

        using (source.BeginUpdate())
        {
            source.ToggleSort(id);
            source.SetColumnFilter(region, new FilterDescription(region) { SelectedValues = new HashSet<string> { "East" } });
            source.AddGroupDescription(new GroupDescription(nameof(Order.Region)));
        }

        Assert.Equal(2, server.Calls.Count);
        var query = server.Last.Request.Query;
        Assert.Single(query.Sorts);
        Assert.Single(query.Filters);
        Assert.Single(query.Groups);
    }

    [Fact]
    public void WithAContext_ChangesInOneTurn_SendOneRequest()
    {
        using var ui = new TestUiThread();
        var server = new FakeRemoteSource(ServerQuery);
        var (source, id, region) = ui.Invoke(() =>
        {
            var (s, i, r, _) = CreateSource(immediate: false);
            s.SetItems(Array.Empty<object>());
            s.RemoteSource = server;
            return (s, i, r);
        });
        ui.Invoke(() => { server.Last.Return(Orders(1)); return 0; });

        int calls = ui.Invoke(() =>
        {
            source.ToggleSort(id);
            source.SetColumnFilter(region, new FilterDescription(region) { SelectedValues = new HashSet<string> { "East" } });
            return server.Calls.Count; // posted, not sent yet
        });
        Assert.Equal(1, calls);

        calls = ui.Invoke(() => server.Calls.Count);
        Assert.Equal(2, calls);
        Assert.Single(server.Last.Request.Query.Filters);
    }

    [Fact]
    public async Task ACompletionOnAnotherThread_IsAppliedOnTheSourcesThread()
    {
        using var ui = new TestUiThread();
        var server = new FakeRemoteSource(ServerQuery);
        var source = ui.Invoke(() =>
        {
            var (s, _, _, _) = CreateSource(immediate: false);
            s.SetItems(Array.Empty<object>());
            s.RemoteSource = server;
            return s;
        });
        SpinWait.SpinUntil(() => ui.Invoke(() => server.Calls.Count) == 1, 2000);
        int appliedOn = 0;
        ui.Invoke(() => { source.Remote.ResultApplied += (_, _) => appliedOn = Environment.CurrentManagedThreadId; return 0; });

        await Task.Run(() => server.Last.Return(Orders(4, 5)));
        var ids = ui.Invoke(() => RowIds(source));

        Assert.Equal(new[] { 4, 5 }, ids);
        Assert.Equal(ui.ManagedThreadId, appliedOn);
    }

    // ── Concurrency ──

    [Fact]
    public void ANewerQuery_CancelsTheOlderOne_AndItsLateResultIsIgnored()
    {
        var (source, id, _, _) = CreateSource();
        var server = new FakeRemoteSource(ServerQuery);
        source.RemoteSource = server;
        var first = server.Last;

        source.ToggleSort(id);
        var second = server.Last;

        Assert.True(first.Token.IsCancellationRequested);
        Assert.False(second.Token.IsCancellationRequested);
        second.Return(Orders(2));
        first.Return(Orders(1)); // stale
        Assert.Equal(new[] { 2 }, RowIds(source));
        Assert.Equal(KumikoRemoteState.Idle, source.Remote.State);
    }

    [Fact]
    public async Task AFailure_KeepsTheRows_RaisesQueryFailed_AndReloadRetries()
    {
        var (source, id, _, _) = CreateSource();
        var server = new FakeRemoteSource(ServerQuery);
        source.RemoteSource = server;
        server.Last.Return(Orders(1, 2));
        KumikoRemoteQueryFailedEventArgs? failed = null;
        source.Remote.QueryFailed += (_, e) => { failed = e; e.ErrorText = "Server offline"; };
        var states = new List<KumikoRemoteState>();
        source.Remote.StateChanged += (_, _) => states.Add(source.Remote.State);

        source.ToggleSort(id);
        var error = new HttpRequestException("503");
        server.Last.Fail(error);

        Assert.Equal(new[] { 1, 2 }, RowIds(source));
        Assert.NotNull(failed);
        Assert.Same(error, failed!.Error);
        Assert.Same(server.Last.Request, failed.Request);
        Assert.Equal(KumikoRemoteState.Failed, source.Remote.State);
        Assert.Same(error, source.Remote.LastError);
        Assert.Equal("Server offline", source.Remote.ErrorText);
        Assert.Equal(new[] { KumikoRemoteState.Loading, KumikoRemoteState.Failed }, states);

        var reload = source.Remote.ReloadAsync();
        Assert.False(reload.IsCompleted);
        Assert.Equal(KumikoRemoteRequestReason.Load, server.Last.Request.Reason);
        server.Last.Return(Orders(2, 1));

        await reload.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(new[] { 2, 1 }, RowIds(source));
        Assert.Equal(KumikoRemoteState.Idle, source.Remote.State);
        Assert.Null(source.Remote.LastError);
    }

    [Fact]
    public async Task ACanceledReload_CancelsItsRequest_AndKeepsTheRows()
    {
        SynchronizationContext.SetSynchronizationContext(null);
        var (source, _, _, _) = CreateSource();
        var server = new FakeRemoteSource(ServerQuery);
        source.RemoteSource = server;
        server.Last.Return(Orders(1, 2));
        using var cancellation = new CancellationTokenSource();

        var reload = source.Remote.ReloadAsync(cancellation.Token);
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => reload);
        Assert.True(server.Last.Token.IsCancellationRequested);
        Assert.Equal(KumikoRemoteState.Idle, source.Remote.State);
        server.Last.Return(Orders(3)); // ignored
        Assert.Equal(new[] { 1, 2 }, RowIds(source));
        int sent = server.Calls.Count;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => source.Remote.ReloadAsync(cancellation.Token));
        Assert.Equal(sent, server.Calls.Count);
    }

    [Fact]
    public async Task ACanceledReload_KeepsARequestTheGridNeeds()
    {
        SynchronizationContext.SetSynchronizationContext(null);
        var (source, id, _, _) = CreateSource();
        var server = new FakeRemoteSource(ServerQuery);
        source.RemoteSource = server;
        server.Last.Return(Orders(1, 2));
        source.ToggleSort(id); // in flight: the rows on screen do not answer it
        using var cancellation = new CancellationTokenSource();

        var reload = source.Remote.ReloadAsync(cancellation.Token);
        var idle = source.Remote.WhenIdleAsync(cancellation.Token);
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => reload);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => idle);
        Assert.False(server.Last.Token.IsCancellationRequested);
        server.Last.Return(Orders(2, 1));
        Assert.Equal(new[] { 2, 1 }, RowIds(source));
    }

    [Fact]
    public void ACancellationTheSourceThrowsForAStaleRequest_RaisesNothing()
    {
        var (source, id, _, _) = CreateSource();
        var server = new FakeRemoteSource(ServerQuery);
        source.RemoteSource = server;
        var first = server.Last;
        int failures = 0;
        source.Remote.QueryFailed += (_, _) => failures++;

        source.ToggleSort(id);
        first.Completion.SetCanceled(first.Token);

        Assert.Equal(0, failures);
        Assert.True(source.Remote.IsLoading); // the newer request is still in flight
    }

    [Fact]
    public void Dispose_CancelsTheRequestInFlight()
    {
        var (source, _, _, _) = CreateSource();
        var server = new FakeRemoteSource(ServerQuery);
        source.RemoteSource = server;
        var idle = source.Remote.WhenIdleAsync();

        source.Dispose();

        Assert.True(server.Last.Token.IsCancellationRequested);
        Assert.True(idle.IsCompleted);
        server.Last.Return(Orders(1)); // ignored
        Assert.Equal(0, source.RowCount);
    }

    // ── What runs where ──

    [Fact]
    public void WithoutSortAndFilterCapabilities_TheLoadedRowsAreSortedAndFilteredLocally()
    {
        var (source, id, region, _) = CreateSource();
        var server = new FakeRemoteSource(KumikoRemoteCapabilities.None);
        source.RemoteSource = server;
        server.Last.Return(Orders(3, 1, 4, 2));

        source.SetSort(id, KumikoSortDirection.Ascending);
        source.SetColumnFilter(region, new FilterDescription(region) { SelectedValues = new HashSet<string> { "East" } });
        server.Last.Return(Orders(3, 1, 4, 2));

        Assert.Equal(new[] { 2, 4 }, RowIds(source));
        Assert.False(server.Last.Request.IncludeTotalCount);
        Assert.Null(source.Remote.TotalCount);
    }

    [Fact]
    public void AnEditOfASortedProperty_UnderAServerSort_KeepsTheRowsWhereTheyAre()
    {
        var (source, id, _, _) = CreateSource();
        source.SetSort(id, KumikoSortDirection.Ascending);
        var server = new FakeRemoteSource(ServerQuery);
        source.RemoteSource = server;
        var a = new NotifyingOrder(2);
        var b = new NotifyingOrder(1);
        server.Last.Return(new object[] { a, b });
        var kinds = new List<KumikoViewChangeKind>();
        source.ViewChanged += (_, e) => kinds.Add(e.Kind);

        a.Id = 0;

        Assert.Equal(KumikoViewChangeKind.Redraw, Assert.Single(kinds));
        Assert.Same(a, source.GetItem(0));
        Assert.Single(server.Calls); // an edit requests nothing
    }

    [Fact]
    public void APredicate_CannotBeSentToASourceThatFilters()
    {
        var (source, _, _, _) = CreateSource();
        source.SetFilter(o => true);
        Assert.Throws<InvalidOperationException>(() => source.RemoteSource = new FakeRemoteSource(ServerQuery));

        source.SetFilter(null);
        source.RemoteSource = new FakeRemoteSource(ServerQuery);
        Assert.Throws<InvalidOperationException>(() => source.SetFilter(o => true));
    }

    [Fact]
    public void APredicate_FiltersLocally_UnderASourceThatDoesNotFilter()
    {
        var (source, _, _, _) = CreateSource();
        var server = new FakeRemoteSource(KumikoRemoteCapabilities.Sort);
        source.RemoteSource = server;
        server.Last.Return(Orders(1, 2, 3));

        source.SetFilter(o => ((Order)o).Id != 2);

        Assert.Equal(new[] { 1, 3 }, RowIds(source));
    }

    [Fact]
    public void AKeySelector_CannotBeSentToASourceThatGroups()
    {
        var (source, _, _, _) = CreateSource();
        var selector = new GroupDescription(nameof(Order.Amount)) { KeySelector = v => v };
        source.AddGroupDescription(selector);
        Assert.Throws<InvalidOperationException>(() => source.RemoteSource = new FakeRemoteSource(KumikoRemoteCapabilities.Group));

        source.ClearGroupDescriptions();
        source.RemoteSource = new FakeRemoteSource(KumikoRemoteCapabilities.Group);
        Assert.Throws<InvalidOperationException>(() => source.AddGroupDescription(selector));
    }

    [Fact]
    public async Task IncrementalLoading_IsInactiveWhileARemoteSourceIsSet()
    {
        var (source, _, _, _) = CreateSource();
        int loads = 0;
        source.IncrementalSource = new CountingIncrementalSource(() => loads++);
        source.RemoteSource = new FakeRemoteSource(ServerQuery);

        Assert.Equal(0, await source.IncrementalLoading.LoadMoreAsync());
        Assert.Equal(0, loads);
    }

    // ── Totals and summaries ──

    [Fact]
    public void ServerSummaries_FillTheTableSummaryRows_InsteadOfAggregatingTheLoadedRows()
    {
        var (source, _, _, _) = CreateSource();
        var total = new TableSummaryRow("Totals");
        total.Columns.Add(new SummaryColumnDescription(nameof(Order.Amount), SummaryType.Sum));
        total.Columns.Add(new SummaryColumnDescription(nameof(Order.Id), SummaryType.Count));
        source.AddTableSummaryRow(total);
        var server = new FakeRemoteSource(ServerQuery | KumikoRemoteCapabilities.Summaries);

        source.RemoteSource = server;
        var request = server.Last.Request;
        Assert.Equal(new[] { "Amount:Sum", "Id:Count" }, request.Summaries.Select(KumikoRemoteResult.SummaryKey));
        server.Last.Return(Orders(1, 2), total: 5000, summaries: new Dictionary<string, object?>
        {
            ["amount:sum"] = 987654m, // keys compare ignoring case
            [KumikoRemoteResult.SummaryKey(nameof(Order.Id), SummaryType.Count)] = 5000,
        });

        var row = Assert.Single(source.ComputedBottomSummaries);
        Assert.Equal(987654m, row.GetRawValue(nameof(Order.Amount), SummaryType.Sum));
        Assert.Equal(5000, row.GetRawValue(nameof(Order.Id), SummaryType.Count));
    }

    [Fact]
    public void WithoutTheSummariesCapability_TableSummariesAggregateTheLoadedRows()
    {
        var (source, _, _, _) = CreateSource();
        var total = new TableSummaryRow("Totals");
        total.Columns.Add(new SummaryColumnDescription(nameof(Order.Amount), SummaryType.Sum));
        source.AddTableSummaryRow(total);
        var server = new FakeRemoteSource(ServerQuery);

        source.RemoteSource = server;
        Assert.Empty(server.Last.Request.Summaries);
        server.Last.Return(Orders(1, 2));

        Assert.Equal(30m, Assert.Single(source.ComputedBottomSummaries).GetRawValue(nameof(Order.Amount), SummaryType.Sum));
    }

    // ── Server grouping ──

    [Fact]
    public void ServerGroups_ShowHeadersWithTheServersCounts_AndCollapsedGroupsLoadNothing()
    {
        var (source, _, _, _) = CreateSource();
        source.CollapseAllGroups();
        source.AddGroupDescription(new GroupDescription(nameof(Order.Region)));
        var server = new FakeRemoteSource(ServerQuery | KumikoRemoteCapabilities.Group);

        source.RemoteSource = server;
        Assert.True(server.Last.Request.ReturnsGroups);
        Assert.Equal(0, server.Last.Request.Skip);
        server.Last.ReturnGroups(new KumikoRemoteGroup("East", 1200), new KumikoRemoteGroup("West", 800));

        Assert.Equal(2, source.RowCount);
        Assert.Equal(new[] { "East", "West" }, Enumerable.Range(0, 2).Select(r => source.GetGroupHeaderInfo(r)!.Key));
        Assert.Equal(1200, source.GetGroupHeaderInfo(0)!.ItemCount);
        Assert.Single(server.Calls); // collapsed: nothing more
        Assert.Equal(KumikoRemoteState.Idle, source.Remote.State);
    }

    [Fact]
    public void ExpandingAServerGroup_RequestsItsRows_AndShowsThemUnderItsHeader()
    {
        var (source, _, _, _) = CreateSource();
        source.CollapseAllGroups();
        source.AddGroupDescription(new GroupDescription(nameof(Order.Region)));
        var server = new FakeRemoteSource(ServerQuery | KumikoRemoteCapabilities.Group);
        source.RemoteSource = server;
        server.Last.ReturnGroups(new KumikoRemoteGroup("East", 2), new KumikoRemoteGroup("West", 1));

        source.ToggleGroupExpansion(1); // West

        var request = server.Last.Request;
        Assert.Equal(KumikoRemoteRequestReason.GroupExpanded, request.Reason);
        Assert.Equal(new object?[] { "West" }, request.GroupPath);
        Assert.False(request.ReturnsGroups);
        Assert.Equal(2, source.RowCount); // the header shows expanded while its rows load
        Assert.True(source.Remote.IsLoading);

        server.Last.Return(Orders(7));

        Assert.Equal(3, source.RowCount);
        Assert.True(source.IsGroupHeaderRow(1));
        Assert.Equal(7, ((Order)source.GetItem(2)).Id);

        // Collapsing and expanding again uses the loaded rows.
        source.ToggleGroupExpansion(1);
        source.ToggleGroupExpansion(1);
        Assert.Equal(2, server.Calls.Count);
        Assert.Equal(3, source.RowCount);
    }

    [Fact]
    public void NestedServerGroups_LoadOneLevelAtATime()
    {
        var (source, _, _, _) = CreateSource();
        source.CollapseAllGroups();
        source.AddGroupDescription(new GroupDescription(nameof(Order.Region)));
        source.AddGroupDescription(new GroupDescription(nameof(Order.Id)));
        var server = new FakeRemoteSource(ServerQuery | KumikoRemoteCapabilities.Group);
        source.RemoteSource = server;
        server.Last.ReturnGroups(new KumikoRemoteGroup("East", 2));

        source.ToggleGroupExpansion(0);
        Assert.True(server.Last.Request.ReturnsGroups);
        Assert.Equal(1, server.Last.Request.GroupLevel);
        server.Last.ReturnGroups(new KumikoRemoteGroup(2, 1), new KumikoRemoteGroup(4, 1));
        Assert.Equal(3, source.RowCount);
        Assert.Equal(1, source.GetGroupHeaderInfo(2)!.Level);

        source.ToggleGroupExpansion(2);
        Assert.Equal(new object?[] { "East", 4 }, server.Last.Request.GroupPath);
        server.Last.Return(Orders(4));

        Assert.Equal(4, source.RowCount);
        Assert.Equal(4, ((Order)source.GetItem(3)).Id);
    }

    [Fact]
    public void ExpandedServerGroups_LoadTheirRowsWhenTheGroupsArrive()
    {
        var (source, _, _, _) = CreateSource();
        source.AddGroupDescription(new GroupDescription(nameof(Order.Region))); // expanded by default
        var server = new FakeRemoteSource(ServerQuery | KumikoRemoteCapabilities.Group);
        source.RemoteSource = server;

        server.Last.ReturnGroups(new KumikoRemoteGroup("East", 1), new KumikoRemoteGroup("West", 1));

        Assert.Equal(3, server.Calls.Count);
        server.Calls[2].Return(Orders(3));
        server.Calls[1].Return(Orders(2));
        Assert.Equal(new[] { 2, 3 }, RowIds(source));
        Assert.Equal(KumikoRemoteState.Idle, source.Remote.State);
    }

    [Fact]
    public void ASourceThatAnswersSynchronously_LoadsNestedExpandedGroupsWithoutReentrancyTrouble()
    {
        var (source, _, _, _) = CreateSource();
        source.AddGroupDescription(new GroupDescription(nameof(Order.Region)));
        source.AddGroupDescription(new GroupDescription(nameof(Order.Id)));
        var all = Orders(1, 2, 3, 4).Cast<Order>().ToList();
        int calls = 0;
        source.RemoteSource = new KumikoRemoteSource(KumikoRemoteCapabilities.Group | KumikoRemoteCapabilities.Sort, (request, _) =>
        {
            calls++;
            IEnumerable<Order> rows = all;
            if (request.GroupLevel >= 1) rows = rows.Where(o => o.Region == (string?)request.GroupPath![0]);
            if (request.GroupLevel >= 2) rows = rows.Where(o => Equals(o.Id, request.GroupPath![1]));
            var matched = rows.ToList();
            if (!request.ReturnsGroups)
                return Task.FromResult(new KumikoRemoteResult { Items = matched });
            Func<Order, object?> key = request.GroupLevel == 0 ? o => o.Region : o => o.Id;
            return Task.FromResult(new KumikoRemoteResult
            {
                Groups = matched.GroupBy(key).OrderBy(g => g.Key).Select(g => new KumikoRemoteGroup(g.Key, g.Count())).ToList(),
            });
        });

        // 1 top request, 2 regions, 4 ids: every group is expanded by default.
        Assert.Equal(7, calls);
        Assert.Equal(new[] { 2, 4, 1, 3 }, RowIds(source));
        Assert.Equal(2 + 4 + 4, source.RowCount);
        Assert.Equal(KumikoRemoteState.Idle, source.Remote.State);
    }

    [Fact]
    public void RemoteRows_CannotBeRemovedOrReorderedByTheGrid()
    {
        var (source, _, _, _) = CreateSource();
        var server = new FakeRemoteSource(ServerQuery);
        source.RemoteSource = server;
        server.Last.Return(Orders(1, 2));

        Assert.Equal(KumikoRemoveResult.NotSupportedSource, source.RemoveItems(new[] { source.GetItem(0) }));
        Assert.Equal(KumikoReorderResult.NotSupportedSource, source.ReorderRow(0, 1));
        Assert.Equal(2, source.RowCount);
    }

    [Fact]
    public void AFailedGroupRequest_IsRetriedWhenTheGroupIsExpandedAgain()
    {
        var (source, _, _, _) = CreateSource();
        source.CollapseAllGroups();
        source.AddGroupDescription(new GroupDescription(nameof(Order.Region)));
        var server = new FakeRemoteSource(ServerQuery | KumikoRemoteCapabilities.Group);
        source.RemoteSource = server;
        server.Last.ReturnGroups(new KumikoRemoteGroup("East", 1));
        source.ToggleGroupExpansion(0);
        server.Last.Fail(new TimeoutException());
        Assert.Equal(KumikoRemoteState.Failed, source.Remote.State);

        source.ToggleGroupExpansion(0);
        source.ToggleGroupExpansion(0);

        Assert.Equal(new object?[] { "East" }, server.Last.Request.GroupPath);
        server.Last.Return(Orders(2));
        Assert.Equal(new[] { 2 }, RowIds(source));
        Assert.Equal(KumikoRemoteState.Idle, source.Remote.State);
    }

    [Fact]
    public void ServerGroupSummaries_FillTheCaptionAndTheGroupSummaryRows()
    {
        var (source, _, _, _) = CreateSource();
        source.CollapseAllGroups();
        source.AddGroupDescription(new GroupDescription(nameof(Order.Region)));
        var groupRow = new GroupSummaryRow("Subtotal");
        groupRow.Columns.Add(new SummaryColumnDescription(nameof(Order.Amount), SummaryType.Sum));
        source.AddGroupSummaryRow(groupRow);
        source.CaptionSummary = new CaptionSummaryDescription
        {
            Columns = { new SummaryColumnDescription(nameof(Order.Amount), SummaryType.Average) { Label = "Avg " } },
        };
        var table = new TableSummaryRow("Totals");
        table.Columns.Add(new SummaryColumnDescription(nameof(Order.Id), SummaryType.Count));
        source.AddTableSummaryRow(table);
        var server = new FakeRemoteSource(ServerQuery | KumikoRemoteCapabilities.Group | KumikoRemoteCapabilities.Summaries);
        source.RemoteSource = server;

        Assert.Equal(new[] { "Id:Count", "Amount:Sum", "Amount:Average" },
            server.Last.Request.Summaries.Select(KumikoRemoteResult.SummaryKey));
        server.Last.Completion.SetResult(new KumikoRemoteResult
        {
            Groups = new[]
            {
                new KumikoRemoteGroup("East", 3) { Summaries = new Dictionary<string, object?> { ["Amount:Sum"] = 600m, ["Amount:Average"] = 200m } },
            },
            Summaries = new Dictionary<string, object?> { ["Id:Count"] = 3 },
        });

        Assert.Equal("Avg 200", source.GetCaptionSummaryText(source.GetGroupHeaderInfo(0)!.GroupPath));
        Assert.Equal(3, Assert.Single(source.ComputedBottomSummaries).GetRawValue(nameof(Order.Id), SummaryType.Count));

        source.ToggleGroupExpansion(0);
        server.Last.Return(Orders(1, 2, 3));
        Assert.Equal(5, source.RowCount); // header, 3 rows, the group summary row
        Assert.True(source.IsGroupSummaryRow(4));
        var summaries = source.GetGroupSummaries(source.GetGroupHeaderInfo(0)!.GroupPath);
        Assert.Equal(600m, Assert.Single(summaries!).GetRawValue(nameof(Order.Amount), SummaryType.Sum));
    }

    [Fact]
    public void AGroupingChange_KeepsTheOldGroupsOnScreenUntilTheNewResultArrives()
    {
        var (source, _, _, _) = CreateSource();
        source.CollapseAllGroups();
        source.AddGroupDescription(new GroupDescription(nameof(Order.Region)));
        var server = new FakeRemoteSource(ServerQuery | KumikoRemoteCapabilities.Group);
        source.RemoteSource = server;
        server.Last.ReturnGroups(new KumikoRemoteGroup("East", 1), new KumikoRemoteGroup("West", 1));

        source.ClearGroupDescriptions();

        Assert.Equal(2, source.RowCount); // the old groups, until the ungrouped rows arrive
        Assert.False(server.Last.Request.ReturnsGroups);
        server.Last.Return(Orders(1, 2, 3));
        Assert.Equal(new[] { 1, 2, 3 }, RowIds(source));
        Assert.False(source.IsGroupHeaderRow(0));
    }

    [Fact]
    public void WithoutTheGroupCapability_TheLoadedRowsAreGroupedLocally()
    {
        var (source, _, _, _) = CreateSource();
        source.AddGroupDescription(new GroupDescription(nameof(Order.Region)));
        var server = new FakeRemoteSource(ServerQuery);
        source.RemoteSource = server;

        Assert.False(server.Last.Request.ReturnsGroups); // the groups are in the query, but rows are asked for
        Assert.Single(server.Last.Request.Query.Groups);
        server.Last.Return(Orders(1, 2, 3));

        Assert.Equal(5, source.RowCount); // East (2), West (1, 3)
        Assert.True(source.IsGroupHeaderRow(0));
        Assert.Single(server.Calls);
    }

    // ── Distinct values ──

    [Fact]
    public async Task DistinctValues_ComeFromTheServer_WithoutTheColumnsOwnFilter()
    {
        var (source, _, region, amount) = CreateSource();
        KumikoQuery? asked = null;
        var server = new KumikoRemoteSource(ServerQuery,
            (_, _) => Task.FromResult(new KumikoRemoteResult { Items = Orders(1) }),
            (property, query, _) =>
            {
                asked = query;
                return Task.FromResult(KumikoDistinctValuesResult.FromValues(new[] { property, "North" }));
            });
        source.RemoteSource = server;
        source.SetColumnFilter(region, new FilterDescription(region) { SelectedValues = new HashSet<string> { "West" } });
        source.SetColumnFilter(amount, new FilterDescription(amount) { SelectedValues = new HashSet<string> { "10" } });

        var values = await source.Remote.GetDistinctValuesAsync(region);

        Assert.Equal(new KumikoDistinctValue[] { new("Region", "Region"), new("North", "North") }, values.Values);
        Assert.False(values.IsTruncated);
        Assert.True(server.Capabilities.HasFlag(KumikoRemoteCapabilities.DistinctValues));
        Assert.Same(amount, Assert.Single(asked!.Filters).Column);
    }

    [Fact]
    public async Task DistinctValues_WithoutAServerList_AreTheLoadedValues()
    {
        var (source, _, region, amount) = CreateSource();
        var server = new FakeRemoteSource(ServerQuery);
        source.RemoteSource = server;
        server.Last.Return(Orders(1, 2));

        var values = await source.Remote.GetDistinctValuesAsync(region);

        Assert.Equal(new[] { "East", "West" }, values.Values.Select(v => v.Text));
        Assert.All((await source.Remote.GetDistinctValuesAsync(amount)).Values, v => Assert.IsType<decimal>(v.Value));
    }

    // ── Contract types ──

    [Fact]
    public void Request_ValidatesItsWindowAndScope()
    {
        var query = new KumikoQuery(null, null, new[] { new GroupDescription("Region") });
        Assert.Throws<ArgumentOutOfRangeException>(() => new KumikoRemoteRequest(query, -1, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => new KumikoRemoteRequest(query, 0, 0));
        Assert.Throws<ArgumentException>(() => new KumikoRemoteRequest(query, 0, 10) { GroupPath = new object?[] { "A", "B" } });

        var top = new KumikoRemoteRequest(query, 0, 10) { ReturnsGroups = true };
        var rows = new KumikoRemoteRequest(query, 0, 10);
        var group = new KumikoRemoteRequest(query, 0, 10) { GroupPath = new object?[] { null }, ReturnsGroups = true };
        Assert.True(top.ReturnsGroups);
        Assert.False(rows.ReturnsGroups);
        Assert.False(group.ReturnsGroups);
        Assert.Equal(1, group.GroupLevel);
    }

    [Fact]
    public void Announcements_DescribeLoadingLoadedAndFailed()
    {
        var (source, _, _, _) = CreateSource();
        var strings = KumikoStrings.Default;
        Assert.Null(KumikoAnnouncements.RemoteStateChanged(strings, source.Remote, 0));

        var server = new FakeRemoteSource(ServerQuery);
        source.RemoteSource = server;
        Assert.Equal("Loading rows.", KumikoAnnouncements.RemoteStateChanged(strings, source.Remote, 0));

        server.Last.Return(Orders(1), total: 1500);
        Assert.Equal("1,500 rows.", KumikoAnnouncements.RemoteStateChanged(strings, source.Remote, 1, System.Globalization.CultureInfo.InvariantCulture));

        source.Remote.QueryFailed += (_, e) => e.ErrorText = "Offline";
        _ = source.Remote.ReloadAsync();
        server.Last.Fail(new InvalidOperationException());
        Assert.Equal("Could not load rows. Offline", KumikoAnnouncements.RemoteStateChanged(strings, source.Remote, 1));
    }

    private sealed class NotifyingOrder(int id) : System.ComponentModel.INotifyPropertyChanged
    {
        private int _id = id;

        public int Id
        {
            get => _id;
            set
            {
                _id = value;
                PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Id)));
            }
        }

        public string Region => "East";
        public decimal Amount => 1m;

        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
    }

    private sealed class CountingIncrementalSource(Action onLoad) : IKumikoIncrementalSource
    {
        public bool HasMoreItems => true;

        public Task<int> LoadMoreItemsAsync(int count, CancellationToken cancellationToken)
        {
            onLoad();
            return Task.FromResult(0);
        }
    }
}
