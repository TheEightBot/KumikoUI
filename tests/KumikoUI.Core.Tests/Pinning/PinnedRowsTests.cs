using System.Collections.ObjectModel;
using System.ComponentModel;
using KumikoUI.Core.Data;
using KumikoUI.Core.Export;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Pinning;

/// <summary>Pinned rows in the source (#356): which items are pinned, in which order, and how the view is built around them.</summary>
public class PinnedRowsTests
{
    public sealed class Item : INotifyPropertyChanged
    {
        private bool _favorite;
        private int _value;

        public string Name { get; set; } = "";
        public string Group { get; set; } = "";

        public int Value
        {
            get => _value;
            set { _value = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value))); }
        }

        public bool Favorite
        {
            get => _favorite;
            set { _favorite = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Favorite))); }
        }

        public event PropertyChangedEventHandler? PropertyChanged;
        public override string ToString() => Name;
    }

    private static (KumikoSource Source, ObservableCollection<Item> Items) Create(int count = 6)
    {
        var items = new ObservableCollection<Item>(Enumerable.Range(0, count)
            .Select(i => new Item { Name = $"{(char)('A' + i)}", Group = i % 2 == 0 ? "even" : "odd", Value = count - i }));
        var source = new KumikoSource();
        source.SetColumns(new[]
        {
            new KumikoColumn { Header = "Name", PropertyName = "Name" },
            new KumikoColumn { Header = "Value", PropertyName = "Value", ColumnType = KumikoColumnType.Numeric },
            new KumikoColumn { Header = "Group", PropertyName = "Group" },
        });
        source.SetItems(items);
        return (source, items);
    }

    /// <summary>The view as text: an item's name, "[key]" for a group header.</summary>
    private static string Rows(KumikoSource source) => string.Join(' ', Enumerable.Range(0, source.RowCount).Select(r =>
        source.IsGroupHeaderRow(r) ? $"[{source.GetGroupHeaderInfo(r)!.Key}]"
        : source.IsGroupSummaryRow(r) ? "(sum)" : source.GetItem(r).ToString()));

    [Fact]
    public void NothingIsPinned_ByDefault()
    {
        var (source, items) = Create();

        Assert.Empty(source.PinnedTopItems);
        Assert.Empty(source.PinnedBottomItems);
        Assert.Equal((0, 0, 0, 0), (source.PinnedTopRowCount, source.PinnedBottomRowCount, source.FixedTopRowCount, source.FixedBottomRowCount));
        Assert.Equal(KumikoPinPosition.None, source.GetPinPosition(items[0]));
    }

    [Fact]
    public void Pin_MovesTheRowsToTheEnds_InPinOrder()
    {
        var (source, items) = Create();

        source.Pin(items[4], KumikoPinPosition.Top);
        source.Pin(items[2], KumikoPinPosition.Top);
        source.Pin(items[0], KumikoPinPosition.Bottom);
        source.Pin(items[5], KumikoPinPosition.Top, index: 0);

        Assert.Equal("F E C B D A", Rows(source));
        Assert.Equal((3, 1), (source.PinnedTopRowCount, source.PinnedBottomRowCount));
        Assert.Equal(KumikoPinPosition.Top, source.GetRowPinPosition(2));
        Assert.Equal(KumikoPinPosition.None, source.GetRowPinPosition(3));
        Assert.Equal(KumikoPinPosition.Bottom, source.GetRowPinPosition(5));
        Assert.Equal(KumikoPinPosition.None, source.GetRowPinPosition(6));
        Assert.Equal(KumikoPinPosition.None, source.GetRowPinPosition(-1));
        Assert.Equal(2, source.IndexOfRowKey(items[2]));
    }

    [Fact]
    public void Unpin_PutsTheRowBackInItsPlace()
    {
        var (source, items) = Create();
        source.Pin(items[4], KumikoPinPosition.Top);

        source.Unpin(items[4]);
        source.Unpin(items[3]); // not pinned: nothing happens

        Assert.Equal("A B C D E F", Rows(source));
    }

    [Fact]
    public void Pin_MovesAnItemBetweenTheEnds()
    {
        var (source, items) = Create();
        source.Pin(items[1], KumikoPinPosition.Top);

        source.Pin(items[1], KumikoPinPosition.Bottom);

        Assert.Empty(source.PinnedTopItems);
        Assert.Equal(new object[] { items[1] }, source.PinnedBottomItems);
        Assert.Equal("A C D E F B", Rows(source));
    }

    [Fact]
    public void Arguments_AreChecked()
    {
        var (source, items) = Create();

        Assert.Throws<ArgumentNullException>(() => source.Pin(null!, KumikoPinPosition.Top));
        Assert.Throws<ArgumentNullException>(() => source.Unpin(null!));
        Assert.Throws<ArgumentNullException>(() => source.GetPinPosition(null!));
        Assert.Throws<ArgumentNullException>(() => source.MovePinnedItem(null!, 0));
        Assert.Throws<ArgumentNullException>(() => source.SetPinnedItems(new object[] { null! }, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.Pin(items[0], (KumikoPinPosition)7));
        Assert.Empty(source.PinnedTopItems);
    }

    [Fact]
    public void SortAndFilter_DoNotMoveOrHidePinnedRows()
    {
        var (source, items) = Create();
        source.Pin(items[3], KumikoPinPosition.Top);
        source.Pin(items[1], KumikoPinPosition.Top);
        source.Pin(items[2], KumikoPinPosition.Bottom);

        source.SetSort(source.Columns[1], KumikoSortDirection.Ascending); // the values descend by name
        Assert.Equal("D B F E A C", Rows(source));

        source.SetFilter(o => ((Item)o).Name == "E");
        Assert.Equal("D B E C", Rows(source));
    }

    [Fact]
    public void FilterPinnedItems_HidesThem_AndKeepsThemListed()
    {
        var (source, items) = Create();
        source.Pin(items[3], KumikoPinPosition.Top);
        source.Pin(items[1], KumikoPinPosition.Top);
        source.SetFilter(o => ((Item)o).Name != "D");

        source.FilterPinnedItems = true;

        Assert.Equal("B A C E F", Rows(source));
        Assert.Equal(1, source.PinnedTopRowCount);
        Assert.Equal(2, source.PinnedTopItems.Count);

        source.SetFilter(null);
        Assert.Equal("D B A C E F", Rows(source));
    }

    [Fact]
    public void Selector_PinsAfterTheListedItems_InSortOrder_AndTheListWins()
    {
        var (source, items) = Create();
        source.Pin(items[5], KumikoPinPosition.Top);
        source.Pin(items[0], KumikoPinPosition.Bottom);

        source.PinnedItemSelector = o => ((Item)o).Group == "even" ? KumikoPinPosition.Top : KumikoPinPosition.None;

        Assert.Equal("F C E B D A", Rows(source)); // A is even, but listed at the bottom
        Assert.Equal((3, 1), (source.PinnedTopRowCount, source.PinnedBottomRowCount));
        Assert.Equal(KumikoPinPosition.Top, source.GetPinPosition(items[2]));
        Assert.Equal(KumikoPinPosition.Bottom, source.GetPinPosition(items[0]));

        source.SetSort(source.Columns[1], KumikoSortDirection.Ascending);
        Assert.Equal("F E C D B A", Rows(source));
    }

    [Fact]
    public void Selector_IsAskedAgain_WhenAnItemChanges_AndOnlyAChangedAnswerRebuilds()
    {
        var (source, items) = Create();
        source.PinnedItemSelector = o => ((Item)o).Favorite ? KumikoPinPosition.Top : KumikoPinPosition.None;
        int structural = 0;
        source.ViewChanged += (_, e) => structural += e.IsStructural ? 1 : 0;

        items[3].Favorite = true;
        Assert.Equal("D A B C E F", Rows(source));
        Assert.Equal(1, structural);

        items[3].Value = 100; // the answer is the same
        Assert.Equal(1, structural);

        items[3].Favorite = false;
        Assert.Equal("A B C D E F", Rows(source));
    }

    [Fact]
    public void SetPinnedItems_ReplacesBothLists_OnceAndDistinct()
    {
        var (source, items) = Create();
        var events = new List<KumikoPinnedItemsChangedEventArgs>();
        int views = 0;
        source.PinnedItemsChanged += (_, e) => events.Add(e);
        source.ViewChanged += (_, _) => views++;

        source.SetPinnedItems(new object[] { items[2], items[1], items[2] }, new object[] { items[1], items[0] });

        Assert.Equal("C B D E F A", Rows(source));
        var e = Assert.Single(events);
        Assert.Equal(new object[] { items[2], items[1] }, e.PinnedTop);
        Assert.Equal(new object[] { items[0] }, e.PinnedBottom);
        Assert.Equal(3, e.Added.Count);
        Assert.Empty(e.Removed);
        Assert.Equal(1, views);

        source.SetPinnedItems(new object[] { items[2], items[1] }, new object[] { items[0] }); // the same
        Assert.Single(events);
        Assert.Equal(1, views);

        source.SetPinnedItems(null, null);
        Assert.Equal(3, events[1].Removed.Count);
        Assert.Equal("A B C D E F", Rows(source));
    }

    [Fact]
    public void PinningAgainInPlace_ChangesNothing()
    {
        var (source, items) = Create();
        source.Pin(items[2], KumikoPinPosition.Top);
        int events = 0;
        source.PinnedItemsChanged += (_, _) => events++;

        source.Pin(items[2], KumikoPinPosition.Top);
        source.Pin(items[2], KumikoPinPosition.Top, 5);
        source.MovePinnedItem(items[2], 0);
        source.MovePinnedItem(items[3], 0); // not pinned

        Assert.Equal(0, events);
    }

    [Fact]
    public void ABatch_RaisesOneViewChange()
    {
        var (source, items) = Create();
        int views = 0;
        source.ViewChanged += (_, _) => views++;

        using (source.BeginUpdate())
        {
            source.Pin(items[2], KumikoPinPosition.Top);
            source.Pin(items[3], KumikoPinPosition.Bottom);
        }

        Assert.Equal(1, views);
        Assert.Equal("C A B E F D", Rows(source));
    }

    [Fact]
    public void AnItemThatIsNotThere_HasNoRow_UntilItIsAdded()
    {
        var (source, items) = Create();
        var late = new Item { Name = "Z" };

        source.Pin(late, KumikoPinPosition.Top);
        Assert.Equal((0, 6), (source.PinnedTopRowCount, source.RowCount));
        Assert.Equal(KumikoPinPosition.Top, source.GetPinPosition(late));

        items.Add(late);
        Assert.Equal("Z A B C D E F", Rows(source));
        Assert.Equal(items.Count, source.RowCount);
    }

    [Fact]
    public void RemovingAnItem_UnpinsIt_AndResetKeepsThoseStillThere()
    {
        var (source, items) = Create();
        source.Pin(items[1], KumikoPinPosition.Top);
        source.Pin(items[2], KumikoPinPosition.Top);
        source.Pin(items[3], KumikoPinPosition.Bottom);
        var removed = new List<object>();
        source.PinnedItemsChanged += (_, e) => removed.AddRange(e.Removed);
        var b = items[1];

        items.RemoveAt(1);
        Assert.Equal(new object[] { b }, removed);
        Assert.Equal("C A E F D", Rows(source));

        items.Clear();
        Assert.Equal(3, removed.Count);
        Assert.Empty(source.PinnedTopItems);
        Assert.Equal(0, source.RowCount);
    }

    [Fact]
    public void RemoveItems_UnpinsThem()
    {
        var (source, items) = Create();
        source.Pin(items[1], KumikoPinPosition.Top);

        source.RemoveItems(new object[] { items[1], items[2] });

        Assert.Empty(source.PinnedTopItems);
        Assert.Equal("A D E F", Rows(source));
    }

    [Fact]
    public void AddingAndRemovingOtherItems_KeepsTheRowsInPlace()
    {
        // The incremental path: the pinned rows' source indices do not ascend with the others.
        var (source, items) = Create();
        source.Pin(items[4], KumikoPinPosition.Top);
        source.Pin(items[0], KumikoPinPosition.Bottom);

        items.Insert(0, new Item { Name = "x" });
        Assert.Equal("E x B C D F A", Rows(source));
        items.Insert(3, new Item { Name = "y" });
        Assert.Equal("E x B y C D F A", Rows(source));
        items.Add(new Item { Name = "z" });
        Assert.Equal("E x B y C D F z A", Rows(source));
        items.RemoveAt(2);
        Assert.Equal("E x y C D F z A", Rows(source));
        items.Insert(2, new Item { Name = "w" });
        Assert.Equal("E x w y C D F z A", Rows(source));
        Assert.Equal(1, source.PinnedTopRowCount);
        Assert.Equal(1, source.PinnedBottomRowCount);
        Assert.All(Enumerable.Range(0, source.RowCount), r => Assert.Equal(r, source.IndexOfRowKey(source.GetItem(r))));
    }

    [Fact]
    public void AddingToAGridWhereEveryRowIsPinned_PutsTheRowBetweenTheBands()
    {
        var (source, items) = Create(2);
        source.SetPinnedItems(new object[] { items[1] }, new object[] { items[0] });

        items.Add(new Item { Name = "z" });

        Assert.Equal("B z A", Rows(source));
    }

    [Fact]
    public void AnAddedItemTheSelectorPins_GoesToItsBand()
    {
        var (source, items) = Create();
        source.PinnedItemSelector = o => ((Item)o).Favorite ? KumikoPinPosition.Bottom : KumikoPinPosition.None;

        items.Insert(0, new Item { Name = "z", Favorite = true });

        Assert.Equal("A B C D E F z", Rows(source));
        Assert.Equal(items.Count, source.RowCount);
    }

    [Fact]
    public void Grouping_KeepsPinnedRowsOutsideEveryGroup()
    {
        var (source, items) = Create();
        source.Pin(items[2], KumikoPinPosition.Top);
        source.Pin(items[1], KumikoPinPosition.Bottom);

        source.SetGroupDescriptions(new[] { new GroupDescription("Group") });

        Assert.Equal("C [even] A E [odd] D F B", Rows(source));
        Assert.Equal(2, source.GetGroupHeaderInfo(1)!.ItemCount);
        Assert.Equal(2, source.GetGroupHeaderInfo(4)!.ItemCount);
        Assert.Equal((1, 1), (source.PinnedTopRowCount, source.PinnedBottomRowCount));

        source.ToggleGroupExpansion(1);
        Assert.Equal("C [even] [odd] D F B", Rows(source));
    }

    [Fact]
    public void Export_WritesTheRowsInViewOrder()
    {
        var (source, items) = Create();
        source.Pin(items[2], KumikoPinPosition.Top);
        source.Pin(items[1], KumikoPinPosition.Bottom);
        source.SetGroupDescriptions(new[] { new GroupDescription("Group") });

        string[] lines = source.ExportToCsvString(new KumikoExportOptions { Columns = new[] { source.Columns[0] } })
            .Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal("C", lines[1]);
        Assert.Equal("B", lines[^1]);
        Assert.Equal(6, lines.Count(l => l.Trim().Length == 1));
    }

    [Fact]
    public void ARemoteView_PinsTheLoadedRows()
    {
        var source = new KumikoSource();
        source.Remote.Scheduler = static (callback, state) => callback(state);
        source.SetColumns(new[] { new KumikoColumn { PropertyName = "Id" } });
        var server = new Remote.FakeRemoteSource(KumikoRemoteCapabilities.Sort | KumikoRemoteCapabilities.Filter);
        source.RemoteSource = server;
        var orders = Enumerable.Range(1, 5).Select(i => (object)new Remote.Order(i, "East", i)).ToList();
        server.Last.Return(orders);

        source.Pin(orders[3], KumikoPinPosition.Top);
        source.Pin(orders[0], KumikoPinPosition.Bottom);

        Assert.Equal("#4 #2 #3 #5 #1", Rows(source));
        Assert.Equal((1, 1), (source.PinnedTopRowCount, source.PinnedBottomRowCount));
    }

    [Fact]
    public void FrozenRows_ComeAfterThePinnedRows_AndNeverCountThem()
    {
        var (source, items) = Create();
        source.FrozenRowCount = 2;
        source.Pin(items[5], KumikoPinPosition.Top);
        source.Pin(items[0], KumikoPinPosition.Bottom);

        Assert.Equal((2, 3, 1), (source.EffectiveFrozenRowCount, source.FixedTopRowCount, source.FixedBottomRowCount));

        source.FrozenRowCount = 100;
        Assert.Equal((4, 5, 1), (source.EffectiveFrozenRowCount, source.FixedTopRowCount, source.FixedBottomRowCount));
    }

    [Fact]
    public void FrozenBottomRows_AreClampedToTheRowsTheTopLeaves_AndOffWhileGrouping()
    {
        var (source, items) = Create();
        source.FrozenBottomRowCount = 2;
        Assert.Equal((2, 2), (source.FrozenBottomRowCount, source.FixedBottomRowCount));
        Assert.Equal("A B C D E F", Rows(source));

        source.Pin(items[0], KumikoPinPosition.Bottom);
        Assert.Equal(3, source.FixedBottomRowCount);

        source.FrozenRowCount = 4;
        Assert.Equal((4, 2), (source.FixedTopRowCount, source.FixedBottomRowCount));

        source.SetGroupDescriptions(new[] { new GroupDescription("Group") });
        Assert.Equal((0, 0, 1), (source.FrozenBottomRowCount, source.FixedTopRowCount, source.FixedBottomRowCount));

        source.SetGroupDescriptions(Array.Empty<GroupDescription>());
        Assert.Equal(2, source.FrozenBottomRowCount);
        source.FrozenBottomRowCount = -3;
        Assert.Equal(0, source.FrozenBottomRowCount);
    }

    [Fact]
    public void TableSummaries_CoverTheItemsThatPassTheFilters()
    {
        var (source, items) = Create(); // values 6 5 4 3 2 1
        source.AddTableSummaryRow(new TableSummaryRow { Columns = { new SummaryColumnDescription("Value", SummaryType.Sum) } });
        source.Pin(items[0], KumikoPinPosition.Top);
        Assert.Equal(21m, Sum());

        source.SetFilter(o => ((Item)o).Value <= 2); // the pinned row shows, but does not count
        Assert.Equal(3, source.RowCount);
        Assert.Equal(3m, Sum());

        decimal Sum() => Convert.ToDecimal(source.ComputedBottomSummaries[0].GetRawValue("Value", SummaryType.Sum));
    }

    [Fact]
    public void ReorderRow_InsideTheListedRows_MovesThePin_NotTheItem()
    {
        var (source, items) = Create();
        source.SetPinnedItems(new object[] { items[5], items[4], items[3] }, new object[] { items[0], items[1] });
        source.SetSort(source.Columns[1], KumikoSortDirection.Ascending);
        var before = items.ToArray();

        Assert.Equal(KumikoReorderResult.Moved, source.ReorderRow(0, 2));
        Assert.Equal(new object[] { items[4], items[3], items[5] }, source.PinnedTopItems);
        Assert.Equal(KumikoReorderResult.Moved, source.ReorderRow(5, 4));
        Assert.Equal(new object[] { items[1], items[0] }, source.PinnedBottomItems);
        Assert.Equal("E D F C B A", Rows(source));
        Assert.Equal(before, items);
    }

    [Fact]
    public void ReorderRow_AcrossTheBands_IsRefused()
    {
        var (source, items) = Create();
        source.SetPinnedItems(new object[] { items[5] }, new object[] { items[0] });

        Assert.Equal(KumikoReorderResult.NotSupportedAcrossPinnedRows, source.ReorderRow(0, 2));
        Assert.Equal(KumikoReorderResult.NotSupportedAcrossPinnedRows, source.ReorderRow(2, 5));
        Assert.Equal(KumikoReorderResult.NotSupportedAcrossPinnedRows, source.ReorderRow(0, 5));

        Assert.Equal(KumikoReorderResult.Moved, source.ReorderRow(1, 2)); // B and C, not pinned
        Assert.Equal("F C B D E A", Rows(source));
    }

    [Fact]
    public void AListedAndASelectorRow_DoNotTradePlaces()
    {
        var (source, items) = Create();
        source.Pin(items[5], KumikoPinPosition.Top);
        source.PinnedItemSelector = o => ((Item)o).Name is "B" or "C" ? KumikoPinPosition.Top : KumikoPinPosition.None;
        Assert.Equal("F B C A D E", Rows(source));

        Assert.Equal(KumikoReorderResult.NotSupportedAcrossPinnedRows, source.ReorderRow(0, 1));
        Assert.Equal(KumikoReorderResult.Moved, source.ReorderRow(1, 2)); // the items move in the collection
        Assert.Equal("F C B A D E", Rows(source));
    }

    [Fact]
    public void SelectionAndCurrentCell_FollowTheItem()
    {
        var (source, items) = Create();
        var selection = new KumikoSelectionModel(source);
        selection.Select(items[3]);
        selection.CurrentCell = new CellPosition(3, 1);

        source.Pin(items[3], KumikoPinPosition.Top);
        Assert.Equal(new CellPosition(0, 1), selection.CurrentCell);
        Assert.True(selection.IsRowSelected(0));
        Assert.False(selection.IsRowSelected(3));

        source.Unpin(items[3]);
        Assert.Equal(new CellPosition(3, 1), selection.CurrentCell);
    }

    [Fact]
    public async Task ABackgroundRebuild_BuildsTheSameView()
    {
        using var ui = new TestUiThread();
        var items = Enumerable.Range(0, 500).Select(i => new Item { Name = $"N{i:D3}", Value = i }).ToList();
        var source = ui.Invoke(() =>
        {
            var s = new KumikoSource { BackgroundRebuildThreshold = 100 };
            s.SetColumns(new[] { new KumikoColumn { Header = "Value", PropertyName = "Value", ColumnType = KumikoColumnType.Numeric } });
            s.SetItems(items);
            s.PinnedItemSelector = o => ((Item)o).Value % 100 == 0 ? KumikoPinPosition.Bottom : KumikoPinPosition.None;
            s.Pin(items[250], KumikoPinPosition.Top);
            s.SetSort(s.Columns[0], KumikoSortDirection.Descending);
            Assert.True(s.IsViewUpdatePending);
            return s;
        });

        await ui.Invoke(source.WhenViewUpdatedAsync).WaitAsync(TimeSpan.FromSeconds(60));

        ui.Invoke(() =>
        {
            Assert.Same(items[250], source.GetItem(0));
            Assert.Same(items[499], source.GetItem(1));
            Assert.Equal(5, source.PinnedBottomRowCount);
            Assert.Same(items[0], source.GetItem(499));
        });
    }

    [Fact]
    public void AMillionRows_PinWithoutExtraWorkPerRow()
    {
        var items = new object[1_000_000];
        for (int i = 0; i < items.Length; i++) items[i] = new object();
        var source = new KumikoSource { BackgroundRebuildThreshold = int.MaxValue };
        source.SetColumns(new[] { new KumikoColumn { Header = "Value", PropertyName = "Value" } });
        source.SetItems(items);

        source.Pin(items[^1], KumikoPinPosition.Top);
        source.Pin(items[0], KumikoPinPosition.Bottom);
        source.FrozenBottomRowCount = 1;

        Assert.Equal(1_000_000, source.RowCount);
        Assert.Same(items[^1], source.GetItem(0));
        Assert.Same(items[1], source.GetItem(1));
        Assert.Same(items[0], source.GetItem(999_999));
        Assert.Equal(2, source.FixedBottomRowCount);

        _ = source.PinnedTopItems; // creates the one wrapper
        long before = GC.GetAllocatedBytesForCurrentThread();
        int fixedRows = 0;
        for (int r = 0; r < 1_000_000; r += 997) fixedRows += source.GetRowPinPosition(r) == KumikoPinPosition.None ? 0 : 1;
        fixedRows += source.FixedTopRowCount + source.PinnedTopItems.Count;
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.Equal(3, fixedRows);
    }

    [Fact]
    public void Dispose_ReleasesThePins()
    {
        var (source, items) = Create();
        source.Pin(items[0], KumikoPinPosition.Top);
        source.PinnedItemSelector = _ => KumikoPinPosition.Top;

        source.Dispose();

        Assert.Empty(source.PinnedTopItems);
        Assert.Null(source.PinnedItemSelector);
        Assert.Equal((0, 0), (source.RowCount, source.FixedTopRowCount));
    }

    // ── The lists a view model binds ──

    [Fact]
    public void Binder_FollowsTheLists_AndWritesPinsBack()
    {
        var (source, items) = Create();
        var binder = new KumikoPinnedItemsBinder(source);
        var top = new ObservableCollection<Item> { items[3] };
        var bottom = new ObservableCollection<Item>();

        binder.SetTop(top);
        binder.SetBottom(bottom);
        Assert.Equal("D A B C E F", Rows(source));

        top.Add(items[4]);
        bottom.Add(items[0]);
        Assert.Equal("D E B C F A", Rows(source));

        source.Pin(items[1], KumikoPinPosition.Top, 0);
        Assert.Equal(new[] { items[1], items[3], items[4] }, top);
        source.Pin(items[3], KumikoPinPosition.Bottom);
        Assert.Equal(new[] { items[1], items[4] }, top);
        Assert.Equal(new[] { items[0], items[3] }, bottom);
        source.MovePinnedItem(items[4], 0);
        Assert.Equal(new[] { items[4], items[1] }, top);
    }

    [Fact]
    public void Binder_KeepsItemsTheCollectionLost_InTheViewModelsList()
    {
        var (source, items) = Create();
        var binder = new KumikoPinnedItemsBinder(source);
        var top = new ObservableCollection<Item> { items[3] };
        binder.SetTop(top);
        var d = items[3];

        items.Remove(d);
        Assert.Equal(new[] { d }, top);
        Assert.Equal((0, 5), (source.PinnedTopRowCount, source.RowCount));

        items.Add(d);
        Assert.Equal("D A B C E F", Rows(source));
    }

    [Fact]
    public void Binder_Detached_IgnoresTheList_UntilItAttaches()
    {
        var (source, items) = Create();
        var binder = new KumikoPinnedItemsBinder(source);
        var top = new ObservableCollection<Item> { items[3] };
        binder.SetTop(top);

        binder.Detach();
        top.Add(items[5]);
        Assert.Single(source.PinnedTopItems);

        binder.Attach();
        Assert.Equal(2, source.PinnedTopItems.Count);

        binder.SetTop(null);
        Assert.Empty(source.PinnedTopItems);
        top.Add(items[1]); // no longer bound
        Assert.Empty(source.PinnedTopItems);
    }

    [Fact]
    public void Binder_LeavesAReadOnlyListAlone()
    {
        var (source, items) = Create();
        var binder = new KumikoPinnedItemsBinder(source);
        var fixedList = new[] { items[3] };
        binder.SetBottom(fixedList);

        source.Pin(items[1], KumikoPinPosition.Bottom);

        Assert.Equal(new[] { items[3] }, fixedList);
        Assert.Equal(2, source.PinnedBottomItems.Count);
    }

    [Fact]
    public void Announcements_AreLocalized()
    {
        var strings = new KumikoStrings();
        Assert.Equal("Row pinned to top", KumikoAnnouncements.RowPinned(strings, KumikoPinPosition.Top));
        Assert.Equal("Row pinned to bottom", KumikoAnnouncements.RowPinned(strings, KumikoPinPosition.Bottom));
        Assert.Equal("Row unpinned", KumikoAnnouncements.RowPinned(strings, KumikoPinPosition.None));
    }
}
