using System.ComponentModel;
using KumikoUI.Core.Data;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.Kernel;
using KumikoUI.Core.Tests.Remote;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Virtualization;

/// <summary>Rows loaded on demand from an <see cref="IKumikoVirtualSource"/> (#360).</summary>
public class VirtualSourceTests
{
    private const int Million2 = 2_000_000;

    private sealed class Grid
    {
        public required KumikoGridEngine Engine;
        public required FakeEngineHost Host;
        public required ManualTimeProvider Clock;
        public KumikoSource Source => Engine.Source;

        /// <summary>Scroll so that <paramref name="row"/> is the first one, and paint.</summary>
        public RecordingDrawingContext ShowRow(int row)
        {
            Engine.Scroll.ScrollTo(0, row * Engine.Style.RowHeight);
            return Host.Paint();
        }

        /// <summary>Let the scroll settle.</summary>
        public void Settle() => Clock.Advance(TimeSpan.FromMilliseconds(200));
    }

    // 400 high: 10 rows of 36 below a header of 40
    private static Grid Create(IKumikoVirtualSource? virtualSource, Action<KumikoSource>? configure = null)
    {
        SynchronizationContext.SetSynchronizationContext(null); // everything runs where the test completes it
        var source = new KumikoSource { Culture = System.Globalization.CultureInfo.InvariantCulture };
        source.SetColumns(new[]
        {
            new KumikoColumn { Header = "Id", PropertyName = nameof(VirtualRow.Id), Width = 100, ColumnType = KumikoColumnType.Numeric },
            new KumikoColumn { Header = "Name", PropertyName = nameof(VirtualRow.Name), Width = 200 },
        });
        configure?.Invoke(source);
        var engine = new KumikoGridEngine(source);
        engine.Style.EnableAnimations = false;
        var clock = new ManualTimeProvider();
        source.VirtualSource = virtualSource;
        if (source.VirtualRowsOrNull is { } rows) rows.TimeProvider = clock;
        var host = new FakeEngineHost(engine, 400, 400);
        host.Attach();
        var grid = new Grid { Engine = engine, Host = host, Clock = clock };
        host.Paint();
        clock.Advance(TimeSpan.FromSeconds(1));
        return grid;
    }

    private static FilterDescription NameIsX(KumikoSource source) =>
        new(source.Columns[1]) { SelectedValues = new HashSet<string> { "x" } };

    // ── Extent and loading ──

    [Fact]
    public void TwoMillionRows_HaveTheirExtentAtOnce_AndLoadOnlyWhatIsShownAndNext()
    {
        var virtualSource = new FakeVirtualSource(Million2);
        var grid = Create(virtualSource);

        Assert.Equal(Million2, grid.Source.RowCount);
        Assert.Equal(Million2, grid.Source.DataRowCount);
        Assert.Single(virtualSource.Counts);
        Assert.Equal(new[] { 0, 100 }, virtualSource.Starts); // the screen's page and the next one
        Assert.All(virtualSource.Ranges, r => Assert.Equal(100, r.Count));
        Assert.Equal(Million2 * (double)grid.Engine.Style.RowHeight, grid.Source.RowLayout.GetRowTop(Million2, grid.Engine.Style));
        Assert.NotEmpty(grid.Host.Paint().TextsEqual("Row 0"));

        grid.ShowRow(1_500_000);

        Assert.True(grid.Source.IsRowLoaded(1_500_000));
        Assert.Equal(1_500_000, ((VirtualRow)grid.Source.GetItem(1_500_000)).Id);
        Assert.Equal(new[] { 0, 100, 1_500_000, 1_500_100 }, virtualSource.Starts);
        Assert.NotEmpty(grid.Host.Paint().TextsEqual("Row 1500000"));
        Assert.Equal(1_500_000, grid.Source.IndexOfItem(grid.Source.GetItem(1_500_000)));
    }

    [Fact]
    public void APageIsNotAskedForTwice_WhileItIsLoadingOrLoaded()
    {
        var virtualSource = new FakeVirtualSource(1000);
        var grid = Create(virtualSource);
        for (int i = 0; i < 5; i++) grid.Host.Paint();
        grid.Settle();
        Assert.Equal(2, virtualSource.Ranges.Count);

        virtualSource.Immediate = false;
        grid.ShowRow(500);
        for (int i = 0; i < 5; i++) grid.Host.Paint();
        grid.Settle();
        Assert.Equal(new[] { 0, 100, 500, 600 }, virtualSource.Starts);
    }

    [Fact]
    public void ScrollingBack_PrefetchesUpwards()
    {
        var virtualSource = new FakeVirtualSource(10_000);
        var grid = Create(virtualSource);
        grid.ShowRow(5000);
        grid.Settle();
        virtualSource.Ranges.Clear();

        grid.ShowRow(3020);
        Assert.Equal(new[] { 3000, 2900 }, virtualSource.Starts);
    }

    [Fact]
    public void TheLastPage_AsksForTheRowsThereAre()
    {
        var virtualSource = new FakeVirtualSource(1030);
        var grid = Create(virtualSource);
        grid.ShowRow(2000); // clamped to the end
        Assert.Equal((1000, 30), (virtualSource.Ranges[^1].Start, virtualSource.Ranges[^1].Count));
        Assert.True(grid.Source.IsRowLoaded(1029));
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.Source.GetItem(1030));
        Assert.False(grid.Source.IsRowLoaded(1030));
    }

    [Fact]
    public void FrozenRows_AreLoadedAndStay()
    {
        var virtualSource = new FakeVirtualSource(100_000);
        var grid = Create(virtualSource, s =>
        {
            s.FrozenRowCount = 2;
            s.Virtualization.MaxCachedPages = 1;
        });
        for (int row = 5000; row < 9000; row += 1000)
        {
            grid.ShowRow(row);
            grid.Settle();
        }
        Assert.True(grid.Source.IsRowLoaded(0));
        Assert.Equal(1, virtualSource.Starts.Count(s => s == 0));
    }

    [Fact]
    public void AnEmptyTable_ShowsTheEmptyView()
    {
        var virtualSource = new FakeVirtualSource(0);
        var grid = Create(virtualSource);
        Assert.Equal(0, grid.Source.RowCount);
        Assert.Empty(virtualSource.Ranges);
        Assert.Equal(KumikoEmptyViewKind.NoItems, grid.Source.EmptyViewKind);
        grid.Source.SetColumnFilter(grid.Source.Columns[1], NameIsX(grid.Source));
        Assert.Equal(KumikoEmptyViewKind.NoMatches, grid.Source.EmptyViewKind);
    }

    [Fact]
    public void TheEmptyView_WaitsForTheCount()
    {
        var virtualSource = new FakeVirtualSource(0) { Immediate = false };
        var grid = Create(virtualSource);
        string text = grid.Source.Strings.EmptyViewNoItems;
        Assert.Empty(grid.Host.Paint().TextsEqual(text));

        virtualSource.Counts[^1].Completion.SetResult(0);
        Assert.Single(grid.Host.Paint().TextsEqual(text));
    }

    // ── Cache ──

    [Fact]
    public void TheCache_IsBoundedByMaxCachedPages_AndForgetsTheOldestFirst()
    {
        var virtualSource = new FakeVirtualSource(Million2) { Item = static i => new ObservableRow { Id = i } };
        var grid = Create(virtualSource, s => s.Virtualization.MaxCachedPages = 5);
        var first = (ObservableRow)grid.Source.GetItem(0);
        Assert.True(first.IsObserved);

        for (int row = 10_000; row <= 200_000; row += 10_000)
        {
            grid.ShowRow(row);
            grid.Settle();
            Assert.InRange(grid.Source.VirtualRowsOrNull!.LoadedPageCount, 1, 5);
        }

        Assert.False(grid.Source.IsRowLoaded(0));
        Assert.False(first.IsObserved); // nothing keeps it
        Assert.True(grid.Source.IsRowLoaded(190_000));
        Assert.Equal(500, grid.Source.VirtualRowsOrNull!.LoadedItems().Length);

        grid.ShowRow(0);
        Assert.True(grid.Source.IsRowLoaded(0));
    }

    [Fact]
    public void MoreShownPagesThanTheCacheHolds_AllStay()
    {
        var virtualSource = new FakeVirtualSource(1000);
        var grid = Create(virtualSource, s =>
        {
            s.Virtualization.PageSize = 3;
            s.Virtualization.MaxCachedPages = 1;
        });
        for (int row = 0; row < 10; row++) Assert.True(grid.Source.IsRowLoaded(row));
        int calls = virtualSource.Ranges.Count;
        grid.Host.Paint();
        grid.Settle();
        Assert.Equal(calls, virtualSource.Ranges.Count);
    }

    [Fact]
    public void APropertyChange_OfALoadedItem_Redraws()
    {
        var virtualSource = new FakeVirtualSource(1000) { Item = static i => new ObservableRow { Id = i } };
        var grid = Create(virtualSource);
        int redraws = 0;
        grid.Source.ViewChanged += (_, e) => redraws += e.IsStructural ? 100 : 1;
        ((ObservableRow)grid.Source.GetItem(3)).Name = "changed";
        Assert.Equal(1, redraws);
        Assert.NotEmpty(grid.Host.Paint().TextsEqual("changed"));
    }

    // ── Scrolling fast ──

    [Fact]
    public void AFling_AsksOnlyForWhereItStartsAndEnds()
    {
        var virtualSource = new FakeVirtualSource(Million2) { Immediate = false };
        var grid = Create(virtualSource);
        virtualSource.Counts[0].Completion.SetResult(Million2);
        grid.Host.Paint();
        virtualSource.Ranges.Clear();

        for (int frame = 1; frame <= 120; frame++)
        {
            grid.ShowRow(frame * 250);
            grid.Clock.Advance(TimeSpan.FromMilliseconds(16));
        }
        Assert.InRange(virtualSource.Ranges.Count, 0, 2); // the first change after a pause is asked for at once
        var early = virtualSource.Ranges.ToArray();
        virtualSource.Ranges.Clear();

        grid.Settle();
        Assert.Equal(new[] { 30_000, 30_100 }, virtualSource.Starts);
        Assert.All(early, r => Assert.True(r.Token.IsCancellationRequested));
    }

    [Fact]
    public void NoDebounce_AsksOnEveryPageChange()
    {
        var virtualSource = new FakeVirtualSource(Million2);
        var grid = Create(virtualSource, s => s.Virtualization.ScrollDebounce = TimeSpan.Zero);
        virtualSource.Ranges.Clear();
        grid.ShowRow(1000);
        grid.ShowRow(2000);
        Assert.Equal(new[] { 1000, 1100, 2000, 2100 }, virtualSource.Starts);
    }

    [Fact]
    public void ACanceledRange_IsIgnored_WhenItArrivesAnyway()
    {
        var virtualSource = new FakeVirtualSource(Million2);
        var grid = Create(virtualSource);
        virtualSource.Immediate = false;
        grid.ShowRow(1000);
        var left = virtualSource.Ranges[^2];
        Assert.Equal(1000, left.Start);
        grid.ShowRow(50_000);
        grid.Settle();

        Assert.True(left.Token.IsCancellationRequested);
        left.Return();
        Assert.False(grid.Source.IsRowLoaded(1000));
        Assert.False(grid.Source.IsRowLoaded(50_000));
    }

    [Fact]
    public void SlowScrolling_MovesOn_InMillionsOfRows()
    {
        // At 60 million pixels a float holds steps of 4: deltas of 1 must not get lost
        var grid = Create(new FakeVirtualSource(Million2));
        grid.ShowRow(1_600_000);
        var scroll = grid.Engine.Scroll;
        float start = scroll.OffsetY;
        for (int i = 0; i < 100; i++) scroll.ScrollBy(0, 1);
        Assert.Equal(100, scroll.OffsetY - start);
        for (int i = 0; i < 100; i++) scroll.ScrollBy(0, -1);
        Assert.Equal(start, scroll.OffsetY);

        var frame = grid.Host.Paint();
        float y = frame.SingleText("Row 1600000").Rect.Y, next = frame.SingleText("Row 1600001").Rect.Y;
        Assert.Equal(grid.Engine.Style.RowHeight, next - y);
    }

    [Fact]
    public async Task ResultsFromAnotherThread_AreAppliedOnTheSourcesThread()
    {
        using var ui = new TestUiThread();
        var source = ui.Invoke(() =>
        {
            var created = new KumikoSource();
            created.SetColumns(new[] { new KumikoColumn { PropertyName = nameof(VirtualRow.Id) } });
            created.VirtualSource = new SlowSource();
            return created;
        });
        await WaitFor(() => source.RowCount == 500);
        ui.Invoke(() => source.VirtualRowsOrNull!.ObserveFrame(0, 10, 0));
        await WaitFor(() => source.IsRowLoaded(10));

        async Task WaitFor(Func<bool> condition)
        {
            for (int i = 0; i < 500 && !ui.Invoke(condition); i++) await Task.Delay(10);
            Assert.True(ui.Invoke(condition));
        }
    }

    private sealed class SlowSource : IKumikoVirtualSource
    {
        public Task<int> GetCountAsync(KumikoQuery query, CancellationToken cancellationToken) =>
            Task.Run(async () => { await Task.Delay(5, cancellationToken); return 500; }, cancellationToken);

        public Task<IReadOnlyList<object>> GetRangeAsync(int start, int count, KumikoQuery query, CancellationToken cancellationToken) =>
            Task.Run<IReadOnlyList<object>>(() => Rows(start, count), cancellationToken);
    }

    // ── Query changes ──

    [Fact]
    public void ASort_ClearsTheRows_AsksForTheCount_AndLoadsTheShownRowsAgain()
    {
        var virtualSource = new FakeVirtualSource(Million2);
        var grid = Create(virtualSource);
        grid.Engine.Selection.Select(grid.Source.GetItem(3));
        virtualSource.Immediate = false;
        int ranges = virtualSource.Ranges.Count;

        grid.Source.ToggleSort(grid.Source.Columns[1]);

        Assert.Equal(2, virtualSource.Counts.Count);
        Assert.Equal(nameof(VirtualRow.Name), Assert.Single(virtualSource.Counts[^1].Query.Sorts).PropertyName);
        Assert.False(grid.Source.IsRowLoaded(0));
        Assert.Empty(grid.Engine.Selection.SelectedItems);
        Assert.Equal(Million2, grid.Source.RowCount); // until the new count is there
        grid.Host.Paint();
        Assert.Equal(ranges, virtualSource.Ranges.Count);

        virtualSource.Counts[^1].Completion.SetResult(70);
        Assert.Equal(70, grid.Source.RowCount);
        grid.Host.Paint();
        Assert.Equal((0, 70), (virtualSource.Ranges[^1].Start, virtualSource.Ranges[^1].Count));
        Assert.Single(virtualSource.Ranges[^1].Query.Sorts);
    }

    [Fact]
    public void ChangesInOneBatch_AskOnce_AndAnOlderCountIsIgnored()
    {
        var virtualSource = new FakeVirtualSource(1000) { Immediate = false };
        var grid = Create(virtualSource);
        grid.Source.BeginUpdate();
        grid.Source.ToggleSort(grid.Source.Columns[0]);
        grid.Source.SetColumnFilter(grid.Source.Columns[1], NameIsX(grid.Source));
        grid.Source.EndUpdate();

        Assert.Equal(2, virtualSource.Counts.Count);
        Assert.True(virtualSource.Counts[0].Token.IsCancellationRequested);
        Assert.Single(virtualSource.Counts[1].Query.Filters);
        virtualSource.Counts[0].Completion.SetResult(500);
        Assert.Equal(0, grid.Source.RowCount);
        virtualSource.Counts[1].Completion.SetResult(20);
        Assert.Equal(20, grid.Source.RowCount);
    }

    [Fact]
    public void Grouping_IsOff_AndNotSent()
    {
        var virtualSource = new FakeVirtualSource(1000);
        var grid = Create(virtualSource, s => s.AddGroupDescription(new GroupDescription(nameof(VirtualRow.Name))));
        Assert.False(grid.Source.IsGroupingActive);
        Assert.Empty(virtualSource.Counts[0].Query.Groups);
        grid.Source.ClearGroupDescriptions();
        Assert.Single(virtualSource.Counts);
        Assert.True(grid.Source.IsRowLoaded(0));
    }

    // ── Failures ──

    [Fact]
    public void AFailedRange_IsReportedOnce_AndInvalidateRangeRetries()
    {
        var virtualSource = new FakeVirtualSource(1000);
        var grid = Create(virtualSource, s => s.Virtualization.PrefetchPages = 0);
        var failures = new List<KumikoRangeLoadFailedEventArgs>();
        grid.Source.RangeLoadFailed += (_, e) => failures.Add(e);
        virtualSource.Immediate = false;
        grid.ShowRow(500);
        virtualSource.Ranges[^1].Fail();

        var failure = Assert.Single(failures);
        Assert.Equal((500, 100, "offline"), (failure.Start, failure.Count, failure.Error.Message));
        Assert.Equal(grid.Source.Strings.RemoteLoadFailed, KumikoAnnouncements.RangeLoadFailed(grid.Source.Strings, failure));
        failure.ErrorText = "No network";
        Assert.Contains("No network", KumikoAnnouncements.RangeLoadFailed(grid.Source.Strings, failure));
        int calls = virtualSource.Ranges.Count;
        grid.Host.Paint();
        grid.Settle();
        Assert.Equal(calls, virtualSource.Ranges.Count); // no storm of retries

        virtualSource.Immediate = true;
        grid.Source.InvalidateRange(failure.Start, failure.Count);
        Assert.True(grid.Source.IsRowLoaded(500));
        Assert.Equal(calls + 1, virtualSource.Ranges.Count);
    }

    [Fact]
    public void AFailedRange_IsTriedAgain_WhenTheUserComesBack()
    {
        var virtualSource = new FakeVirtualSource(10_000);
        var grid = Create(virtualSource);
        virtualSource.Immediate = false;
        grid.ShowRow(5000);
        foreach (var range in virtualSource.Ranges.Where(r => r.Start >= 5000)) range.Fail();
        virtualSource.Immediate = true;
        grid.Settle();
        grid.ShowRow(0);
        grid.Settle();
        grid.ShowRow(5000);
        Assert.True(grid.Source.IsRowLoaded(5000));
    }

    [Fact]
    public void AFailedCount_IsReported_AndRetried()
    {
        var virtualSource = new FakeVirtualSource(1000) { Immediate = false };
        var grid = Create(virtualSource);
        KumikoRangeLoadFailedEventArgs? failure = null;
        grid.Source.RangeLoadFailed += (_, e) => failure = e;
        virtualSource.Counts[0].Completion.SetException(new TimeoutException());
        Assert.Equal((0, 0), (failure!.Start, failure.Count));

        virtualSource.Immediate = true;
        grid.Source.InvalidateRange(0, 0);
        grid.Host.Paint();
        Assert.Equal(1000, grid.Source.RowCount);
        Assert.True(grid.Source.IsRowLoaded(0));
    }

    [Fact]
    public void InvalidateRange_KeepsTheShownValuesUntilTheNewOnesArrive()
    {
        var virtualSource = new FakeVirtualSource(1000);
        var grid = Create(virtualSource);
        virtualSource.Immediate = false;
        virtualSource.Item = static i => new VirtualRow(i, "New " + i);
        virtualSource.Ranges.Clear();
        grid.Engine.Selection.Select(grid.Source.GetItem(2));
        grid.Source.InvalidateRange(0, 200);

        Assert.NotEmpty(grid.Host.Paint().TextsEqual("Row 0"));
        Assert.Equal(new[] { 0, 100 }, virtualSource.Starts);
        virtualSource.Ranges[0].Return();
        Assert.NotEmpty(grid.Host.Paint().TextsEqual("New 0"));

        // The selected row is still selected, with its new item
        Assert.Equal("New 2", ((VirtualRow)Assert.Single(grid.Engine.Selection.SelectedItems)).Name);
        Assert.Equal(new[] { 2 }, grid.Engine.Selection.SelectedRows);
    }

    [Fact]
    public void FewerRowsThanAskedFor_ReadTheCountAgain()
    {
        var virtualSource = new FakeVirtualSource(1000);
        var grid = Create(virtualSource);
        virtualSource.Count = 520;
        grid.ShowRow(515);
        grid.Host.Paint();
        Assert.Equal(520, grid.Source.RowCount);
        Assert.Equal(2, virtualSource.Counts.Count);
        Assert.True(grid.Source.IsRowLoaded(519));
        grid.Settle();
        Assert.Equal(2, virtualSource.Counts.Count);
    }

    [Fact]
    public void ANullItem_KeepsItsPlaceholder_WithoutLoadingForever()
    {
        var virtualSource = new FakeVirtualSource(50) { Item = static i => i == 4 ? null : new VirtualRow(i, "Row " + i) };
        var grid = Create(virtualSource);
        grid.Host.Paint();
        grid.Settle();
        Assert.False(grid.Source.IsRowLoaded(4));
        Assert.True(grid.Source.IsRowLoaded(5));
        Assert.Single(virtualSource.Ranges);
    }

    [Fact]
    public void Refresh_ReadsTheCountAndTheShownRows()
    {
        var virtualSource = new FakeVirtualSource(1000);
        var grid = Create(virtualSource);
        grid.Engine.Selection.CurrentCell = new CellPosition(5, 1);
        virtualSource.Count = 1001;
        virtualSource.Ranges.Clear();
        grid.Source.Refresh();
        grid.Host.Paint();
        Assert.Equal(1001, grid.Source.RowCount);
        Assert.Equal(new CellPosition(5, 1), grid.Engine.Selection.CurrentCell);
        Assert.Contains(0, virtualSource.Starts);
    }

    // ── Placeholder rows ──

    [Fact]
    public void AnUnloadedRow_HasNoValues_AndCanNeitherBeEditedNorSelected()
    {
        var virtualSource = new FakeVirtualSource(1000);
        var grid = Create(virtualSource);
        virtualSource.Immediate = false;
        bool resolved = false;
        grid.Engine.Style.RowStyleResolver = item =>
        {
            resolved |= ReferenceEquals(item, KumikoSource.PlaceholderItem);
            return null;
        };
        var frame = grid.ShowRow(500);
        var source = grid.Source;
        var column = source.Columns[1];
        var selection = grid.Engine.Selection;

        Assert.False(source.IsRowLoaded(500));
        Assert.True(source.IsNonDataRow(500));
        Assert.Same(KumikoSource.PlaceholderItem, source.GetItem(500));
        Assert.Null(source.GetCellValue(500, column));
        Assert.Equal("", source.GetCellDisplayText(500, column));
        Assert.Equal("Loading", KumikoAnnouncements.CellText(source, 500, column));
        Assert.Equal("Row 0", KumikoAnnouncements.CellText(source, 0, column));
        Assert.False(source.SetCellValue(500, column, "x"));
        Assert.False(resolved);
        Assert.NotEmpty(frame.Fills.Where(c => c.Color == grid.Engine.Style.PlaceholderRowColor));
        Assert.False(grid.Engine.EditSession.BeginEdit(500, 1, column, source, default));

        selection.SelectRange(500, 505);
        Assert.Empty(selection.SelectedItems);

        // A tap makes the cell current and raises no row event
        int taps = 0;
        grid.Engine.InputController.RowTapped += (_, _) => taps++;
        grid.Host.Pointer(InputAction.Pressed, 150, 60, device: KumikoPointerDeviceType.Mouse);
        grid.Host.Pointer(InputAction.Released, 150, 60, 10, KumikoPointerDeviceType.Mouse);
        Assert.Equal(new CellPosition(500, 1), selection.CurrentCell);
        Assert.Null(selection.CurrentItem);
        Assert.Empty(selection.SelectedItems);
        Assert.Equal(0, taps);

        virtualSource.Ranges.Single(r => r.Start == 500).Return();
        Assert.Equal(new CellPosition(500, 1), selection.CurrentCell);
        Assert.Equal(500, ((VirtualRow)selection.CurrentItem!).Id);
    }

    [Fact]
    public void Tab_WalksAcrossRowsThatAreNotLoaded()
    {
        var virtualSource = new FakeVirtualSource(1000);
        var grid = Create(virtualSource);
        virtualSource.Immediate = false;
        grid.ShowRow(500);
        var selection = grid.Engine.Selection;
        selection.CurrentCell = new CellPosition(500, 1);
        grid.Host.Key(KumikoKey.Tab);
        Assert.Equal(new CellPosition(501, 0), selection.CurrentCell);
        grid.Host.Key(KumikoKey.Down);
        Assert.Equal(new CellPosition(502, 0), selection.CurrentCell);
    }

    [Fact]
    public void SelectAll_SelectsTheLoadedRows_AndDroppedRowsComeBackSelected()
    {
        var virtualSource = new FakeVirtualSource(Million2);
        var grid = Create(virtualSource, s => s.Virtualization.MaxCachedPages = 2);
        var selection = grid.Engine.Selection;
        selection.SelectAll();
        Assert.Equal(200, selection.SelectedItems.Count);
        Assert.Null(selection.CheckAllState);

        grid.ShowRow(50_000);
        grid.Settle();
        Assert.False(grid.Source.IsRowLoaded(0));
        Assert.Equal(200, selection.SelectedItems.Count);
        grid.ShowRow(0);
        Assert.True(selection.IsSelected(grid.Source.GetItem(0)));
        Assert.Equal(200, selection.SelectedItems.Count);
    }

    [Fact]
    public void TheLoadedRows_AreWhatAnExportAndAFilterListGet()
    {
        var grid = Create(new FakeVirtualSource(Million2));
        Assert.Equal(200, grid.Source.GetUniqueColumnValues(grid.Source.Columns[1]).Count);
        Assert.Equal(Million2, grid.Source.ItemCount);
        Assert.Null(grid.Source.CaptureExportView(Core.Export.KumikoExportRows.Visible, default, out var items));
        Assert.Equal(200, items!.Count);
    }

    // ── Other modes ──

    [Fact]
    public void TheOtherWaysToLoadRows_ExcludeIt()
    {
        SynchronizationContext.SetSynchronizationContext(null);
        var virtualSource = new FakeVirtualSource(10);
        var incremental = new KumikoIncrementalCollection<object>((_, _, _) => Task.FromResult<IReadOnlyList<object>>(Array.Empty<object>()));
        var remote = new FakeRemoteSource(KumikoRemoteCapabilities.TotalCount);

        var source = new KumikoSource { VirtualSource = virtualSource };
        Assert.Throws<InvalidOperationException>(() => source.Paging.PageSize = 10);
        Assert.Throws<InvalidOperationException>(() => source.IncrementalSource = incremental);
        Assert.Throws<InvalidOperationException>(() => source.RemoteSource = remote);
        Assert.Throws<InvalidOperationException>(() => source.SetFilter(_ => true));
        Assert.Throws<InvalidOperationException>(() => source.SetFilterExpression(KumikoFilterExpression.Where(nameof(VirtualRow.Name), new FilterCondition())));
        source.VirtualSource = null;
        source.Paging.PageSize = 10;
        Assert.Throws<InvalidOperationException>(() => source.VirtualSource = virtualSource);
        source.Paging.PageSize = 0;
        source.IncrementalSource = incremental;
        Assert.Throws<InvalidOperationException>(() => source.VirtualSource = virtualSource);
        source.IncrementalSource = null;
        source.RemoteSource = remote;
        Assert.Throws<InvalidOperationException>(() => source.VirtualSource = virtualSource);
        source.RemoteSource = null;
        source.SetFilter(_ => true);
        Assert.Throws<InvalidOperationException>(() => source.VirtualSource = virtualSource);
        source.SetFilter(null);
        source.VirtualSource = virtualSource;
        Assert.Equal(10, source.RowCount);
    }

    [Fact]
    public void TheBoundItems_AreKeptAside()
    {
        var items = new List<object> { new VirtualRow(1, "local") };
        var grid = Create(new FakeVirtualSource(1000), s => s.SetItems(items));
        Assert.Equal(1000, grid.Source.RowCount);
        Assert.Equal(KumikoRemoveResult.NotSupportedSource, grid.Source.RemoveItems(new[] { grid.Source.GetItem(0) }));
        grid.Source.VirtualSource = null;
        Assert.Equal(1, grid.Source.RowCount);
        Assert.Same(items[0], grid.Source.GetItem(0));
        Assert.True(grid.Source.IsRowLoaded(0));
    }

    [Fact]
    public void ADetachedSource_CancelsItsRequests_AndLoadsOnWhenAttached()
    {
        var virtualSource = new FakeVirtualSource(1000);
        var grid = Create(virtualSource);
        virtualSource.Immediate = false;
        grid.ShowRow(500);
        var pending = virtualSource.Ranges[^1];
        grid.Source.Detach();
        Assert.True(pending.Token.IsCancellationRequested);
        grid.Source.Attach();
        Assert.True(grid.Source.IsRowLoaded(0));
        virtualSource.Immediate = true;
        grid.Host.Paint();
        Assert.True(grid.Source.IsRowLoaded(500));

        virtualSource.Immediate = false;
        grid.Settle();
        grid.ShowRow(800);
        grid.Source.Dispose();
        Assert.True(virtualSource.Ranges[^1].Token.IsCancellationRequested);
        Assert.Equal(0, grid.Source.RowCount);
        virtualSource.Ranges[^1].Return();
    }

    [Fact]
    public void AutomaticRowHeights_AreUniform()
    {
        var grid = Create(new FakeVirtualSource(Million2));
        grid.Engine.Style.RowHeightMode = KumikoRowHeightMode.Auto;
        grid.Host.Paint();
        Assert.Equal(grid.Engine.Style.RowHeight, grid.Source.RowLayout.GetRowHeight(0, grid.Engine.Style));
    }

    [Fact]
    public void ANewPageSize_LoadsTheRowsAgain()
    {
        var virtualSource = new FakeVirtualSource(1000);
        var grid = Create(virtualSource);
        virtualSource.Ranges.Clear();
        grid.Source.Virtualization.PageSize = 20;
        grid.Host.Paint();
        Assert.Equal(new[] { 0, 20 }, virtualSource.Starts);
        Assert.Equal(20, virtualSource.Ranges[0].Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.Source.Virtualization.PageSize = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.Source.Virtualization.MaxCachedPages = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.Source.Virtualization.PrefetchPages = -1);
        Assert.Throws<ArgumentOutOfRangeException>(() => grid.Source.Virtualization.ScrollDebounce = TimeSpan.FromTicks(-1));
    }

    // ── ViewChanged ──

    [Fact]
    public void ViewChanged_MapsRowsByPosition_UntilTheQueryChanges()
    {
        var virtualSource = new FakeVirtualSource(1000);
        var grid = Create(virtualSource);
        var changes = new List<KumikoViewChangedEventArgs>();
        grid.Source.ViewChanged += (_, e) => changes.Add(e);

        virtualSource.Count = 600;
        grid.Source.Refresh();
        var recount = changes.Last(e => e.IsStructural);
        Assert.Equal((1000, 600), (recount.OldRowCount, recount.NewRowCount));
        Assert.Equal((599, -1), (recount.MapRow(599), recount.MapRow(600)));

        changes.Clear();
        grid.Source.ToggleSort(grid.Source.Columns[0]);
        Assert.Contains(changes, e => e.IsStructural && e.MapRow(0) == -1);

        changes.Clear();
        grid.Source.VirtualSource = null;
        var left = changes.Last(e => e.IsStructural);
        Assert.Equal((600, 0, -1), (left.OldRowCount, left.NewRowCount, left.MapRow(0)));
    }

    // ── The remote adapter ──

    [Fact]
    public void ARemoteSource_AnswersTheCountTheSummariesAndTheFirstRowsInOneRequest()
    {
        var remote = new FakeRemoteSource(KumikoRemoteCapabilities.Sort | KumikoRemoteCapabilities.TotalCount |
                                          KumikoRemoteCapabilities.Summaries);
        var grid = Create(new KumikoRemoteVirtualSource(remote), s => s.AddTableSummaryRow(
            new TableSummaryRow("t") { Columns = { new SummaryColumnDescription(nameof(VirtualRow.Id), SummaryType.Sum) } }));
        var call = Assert.Single(remote.Calls);
        Assert.Equal((0, 100, true, KumikoRemoteRequestReason.Load),
            (call.Request.Skip, call.Request.Take, call.Request.IncludeTotalCount, call.Request.Reason));
        Assert.Single(call.Request.Summaries);

        call.Return(Rows(0, 100), Million2, new Dictionary<string, object?>
        {
            [KumikoRemoteResult.SummaryKey(nameof(VirtualRow.Id), SummaryType.Sum)] = 42,
        });
        Assert.Equal(Million2, grid.Source.RowCount);
        Assert.True(grid.Source.IsRowLoaded(99));
        Assert.Contains("42", Assert.Single(Assert.Single(grid.Source.ComputedBottomSummaries).Values).Value);

        grid.Host.Paint();
        Assert.Equal((100, 100, false), (remote.Last.Request.Skip, remote.Last.Request.Take, remote.Last.Request.IncludeTotalCount));

        grid.ShowRow(1_000_000);
        grid.Source.ToggleSort(grid.Source.Columns[0]);
        Assert.Equal((1_000_000, KumikoRemoteRequestReason.QueryChanged), (remote.Last.Request.Skip, remote.Last.Request.Reason));
    }

    [Fact]
    public async Task TheRemoteAdapter_WorksAsAPlainVirtualSource()
    {
        Assert.Throws<ArgumentException>(() => new KumikoRemoteVirtualSource(new FakeRemoteSource(KumikoRemoteCapabilities.Sort)));
        var remote = new FakeRemoteSource(KumikoRemoteCapabilities.TotalCount);
        var adapter = new KumikoRemoteVirtualSource(remote);
        Assert.Same(remote, adapter.Source);
        var count = adapter.GetCountAsync(KumikoQuery.Empty, default);
        remote.Last.Return(Rows(0, 1), 77);
        Assert.Equal(77, await count);
        var range = adapter.GetRangeAsync(20, 5, KumikoQuery.Empty, default);
        Assert.Equal((20, 5), (remote.Last.Request.Skip, remote.Last.Request.Take));
        remote.Last.Return(Rows(20, 5));
        Assert.Equal(5, (await range).Count);
        count = adapter.GetCountAsync(KumikoQuery.Empty, default);
        remote.Last.Return(Rows(0, 1));
        await Assert.ThrowsAsync<InvalidOperationException>(() => count);
    }

    private static List<object> Rows(int from, int count) =>
        Enumerable.Range(from, count).Select(i => (object)new VirtualRow(i, "Row " + i)).ToList();

    private sealed class ObservableRow : INotifyPropertyChanged
    {
        private string _name = "";
        public int Id { get; init; }
        public string Name
        {
            get => _name;
            set
            {
                _name = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
            }
        }
        public bool IsObserved => PropertyChanged != null;
        public event PropertyChangedEventHandler? PropertyChanged;
    }
}
