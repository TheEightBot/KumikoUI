using System.Collections.ObjectModel;
using System.ComponentModel;
using KumikoUI.Core.Data;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Paging;

/// <summary>An item of the paging tests.</summary>
internal sealed class PageItem(int id, string region = "East") : INotifyPropertyChanged
{
    private int _amount = id * 10;

    public int Id { get; } = id;
    public string Region { get; set; } = region;
    public int Amount
    {
        get => _amount;
        set
        {
            _amount = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Amount)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>Client paging (#345): the page is the last stage of the view, after the filter and the sort.</summary>
public class ClientPagingTests
{
    private static (KumikoSource Source, ObservableCollection<PageItem> Items) Create(int count, int pageSize)
    {
        var source = new KumikoSource();
        source.SetColumns(new[]
        {
            new KumikoColumn { Header = "Id", PropertyName = nameof(PageItem.Id), ColumnType = KumikoColumnType.Numeric },
            new KumikoColumn { Header = "Region", PropertyName = nameof(PageItem.Region) },
            new KumikoColumn { Header = "Amount", PropertyName = nameof(PageItem.Amount), ColumnType = KumikoColumnType.Numeric },
        });
        var items = new ObservableCollection<PageItem>(
            Enumerable.Range(1, count).Select(i => new PageItem(i, i % 2 == 0 ? "East" : "West")));
        source.Paging.PageSize = pageSize;
        source.SetItems(items);
        return (source, items);
    }

    private static int[] Ids(KumikoSource source) => Enumerable.Range(0, source.RowCount)
        .Where(r => !source.IsNonDataRow(r)).Select(r => ((PageItem)source.GetItem(r)).Id).ToArray();

    private static int[] Range(int from, int to) => Enumerable.Range(from, to - from + 1).ToArray();

    [Fact]
    public void PagingIsOff_ByDefault()
    {
        var (source, _) = Create(120, 0);

        Assert.Equal(KumikoPagingMode.None, source.Paging.Mode);
        Assert.Equal(120, source.RowCount);
        Assert.False(source.Paging.CanGoNext);
        Assert.False(source.Paging.GoToNext());
    }

    [Fact]
    public void TheRowsAreOnePage_AndThePagerCountsTheRest()
    {
        var (source, _) = Create(120, 50);
        var pager = source.Paging;

        Assert.Equal(KumikoPagingMode.Client, pager.Mode);
        Assert.Equal(Range(1, 50), Ids(source));
        Assert.Equal((0, 3, 120), (pager.PageIndex, pager.PageCount, pager.TotalItemCount));
        Assert.Equal((1, 50), (pager.FirstRowNumber, pager.LastRowNumber));
        Assert.False(pager.CanGoPrevious);

        Assert.True(pager.GoToLast());

        Assert.Equal(Range(101, 120), Ids(source));
        Assert.Equal((101, 120), (pager.FirstRowNumber, pager.LastRowNumber));
        Assert.False(pager.CanGoNext);
        Assert.False(pager.GoToNext());
        Assert.True(pager.GoToPrevious());
        Assert.Equal(1, pager.PageIndex);
        Assert.True(pager.GoToFirst());
        Assert.False(pager.GoToFirst());
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(50, 1)]
    [InlineData(51, 2)]
    public void PageCount_RoundsUp(int items, int pages)
    {
        var (source, _) = Create(items, 50);
        Assert.Equal(pages, source.Paging.PageCount);
        Assert.Equal(items == 0 ? 0 : 1, source.Paging.FirstRowNumber);
    }

    [Fact]
    public void GoToPage_ClampsToTheLastPage()
    {
        var (source, _) = Create(120, 50);

        Assert.True(source.Paging.GoToPage(99));
        Assert.Equal(2, source.Paging.PageIndex);
        Assert.True(source.Paging.GoToPage(-5));
        Assert.Equal(0, source.Paging.PageIndex);
    }

    [Fact]
    public void AChangedPage_IsReportedOnce_WithTheRowsInPlace()
    {
        var (source, _) = Create(120, 50);
        var log = new List<string>();
        source.Paging.PageChanging += (_, e) => log.Add($"changing {e.OldPageIndex}>{e.NewPageIndex} {e.Reason}");
        source.Paging.PageChanged += (_, e) => log.Add($"changed {e.PageIndex}/{e.PageCount} {e.RowsOnPage} first {Ids(source)[0]}");

        source.Paging.GoToPage(2);

        Assert.Equal(new[] { "changing 0>2 Programmatic", "changed 2/3 20 first 101" }, log);
    }

    [Fact]
    public void PageChanged_TellsTheOldPage_AndWhy()
    {
        var (source, items) = Create(120, 50);
        var log = new List<string>();
        source.Paging.PageChanged += (_, e) => log.Add($"{e.OldPageIndex}>{e.PageIndex} {e.Reason}");

        source.Paging.GoToPage(2);
        source.SetSort(source.Columns[0], KumikoSortDirection.Descending, 1);
        source.Paging.GoTo(2, KumikoPageChangeReason.User);
        source.Paging.PageSize = 25;
        source.SetItems(items.Take(30).ToList());

        Assert.Equal(new[]
        {
            "0>2 Programmatic", "2>0 QueryChanged", "0>2 User", "2>4 PageSizeChanged", "4>0 RowsChanged",
        }, log);
    }

    [Fact]
    public void PageChanging_CanKeepThePage()
    {
        var (source, _) = Create(120, 50);
        source.Paging.PageChanging += (_, e) => e.Cancel = true;
        int changed = 0;
        source.Paging.PageChanged += (_, _) => changed++;

        Assert.False(source.Paging.GoToNext());

        Assert.Equal(0, source.Paging.PageIndex);
        Assert.Equal(Range(1, 50), Ids(source));
        Assert.Equal(0, changed);
    }

    [Fact]
    public void SortAndFilter_RunOverAllItems_AndGoBackToTheFirstPage()
    {
        var (source, _) = Create(120, 50);
        source.Paging.GoToPage(1);
        var reasons = new List<KumikoPageChangeReason>();
        source.Paging.PageChanging += (_, e) => reasons.Add(e.Reason);

        source.SetSort(source.Columns[0], KumikoSortDirection.Descending, 1);

        Assert.Equal(0, source.Paging.PageIndex);
        Assert.Equal(Range(71, 120).Reverse(), Ids(source));

        source.Paging.GoToPage(1);
        source.SetColumnFilter(source.Columns[1],
            new FilterDescription(source.Columns[1]) { SelectedValues = new HashSet<string> { "East" } });

        Assert.Equal((0, 2, 60), (source.Paging.PageIndex, source.Paging.PageCount, source.Paging.TotalItemCount));
        Assert.Equal(new[]
        {
            KumikoPageChangeReason.QueryChanged, KumikoPageChangeReason.Programmatic, KumikoPageChangeReason.QueryChanged,
        }, reasons);
    }

    [Fact]
    public void WithoutReset_TheIndexIsKept_AndClampedWhenTheFilterLeavesFewerPages()
    {
        var (source, _) = Create(120, 50);
        source.Paging.ResetPageOnQueryChange = false;
        source.Paging.GoToPage(2);

        source.SetSort(source.Columns[0], KumikoSortDirection.Descending, 1);
        Assert.Equal(2, source.Paging.PageIndex);

        source.SetColumnFilter(source.Columns[1],
            new FilterDescription(source.Columns[1]) { SelectedValues = new HashSet<string> { "East" } });

        Assert.Equal(1, source.Paging.PageIndex);
        Assert.Equal(10, source.RowCount);
    }

    [Fact]
    public void PageSize_KeepsTheFirstShownItemOnScreen()
    {
        var (source, _) = Create(120, 10);
        source.Paging.GoToPage(7); // 71-80

        source.Paging.PageSize = 25;

        Assert.Equal(2, source.Paging.PageIndex); // 51-75
        Assert.Contains(71, Ids(source));

        source.Paging.PageSize = 0;
        Assert.Equal(120, source.RowCount);
        Assert.Equal(KumikoPagingMode.None, source.Paging.Mode);
    }

    [Fact]
    public void APageIndexSetBeforeTheItems_IsUsedWhenTheyArrive()
    {
        var source = new KumikoSource();
        source.Paging.PageSize = 50;
        source.Paging.PageIndex = 2;

        source.SetItems(Enumerable.Range(1, 120).Select(i => new PageItem(i)).ToList());

        Assert.Equal(2, source.Paging.PageIndex);
        Assert.Equal(101, ((PageItem)source.GetItem(0)).Id);

        source.SetItems(Enumerable.Range(1, 120).Select(i => new PageItem(i)).ToList());
        Assert.Equal(0, source.Paging.PageIndex); // other items start at their first page
    }

    [Fact]
    public void CollectionChanges_MoveRowsAcrossPages()
    {
        var (source, items) = Create(12, 5);
        source.Paging.GoToPage(1);
        Assert.Equal(Range(6, 10), Ids(source));

        items.RemoveAt(0);
        Assert.Equal(Range(7, 11), Ids(source));

        items.Insert(0, new PageItem(100));
        Assert.Equal(Range(6, 10), Ids(source));
        Assert.Equal(12, source.Paging.TotalItemCount);

        items.Add(new PageItem(101)); // another page: the total changes, the rows do not
        Assert.Equal((13, 3), (source.Paging.TotalItemCount, source.Paging.PageCount));
        Assert.Equal(Range(6, 10), Ids(source));
        Assert.Equal(items.Count, source.Paging.TotalItemCount);
    }

    [Fact]
    public void RemovingTheLastPagesRows_ShowsThePageBefore()
    {
        var (source, items) = Create(11, 5);
        source.Paging.GoToLast();
        Assert.Equal(new[] { 11 }, Ids(source));

        items.RemoveAt(10);

        Assert.Equal(1, source.Paging.PageIndex);
        Assert.Equal(Range(6, 10), Ids(source));

        items.Clear();
        Assert.Equal((0, 0, 0), (source.Paging.PageIndex, source.Paging.PageCount, source.RowCount));
        Assert.Equal(items.Count, source.Paging.TotalItemCount);
    }

    [Fact]
    public void ABatch_PublishesOnePage()
    {
        var (source, items) = Create(20, 5);
        int changes = 0;
        source.ViewChanged += (_, _) => changes++;

        source.BeginUpdate();
        source.Paging.GoToPage(2);
        items.RemoveAt(0);
        source.Paging.PageSize = 4;
        source.EndUpdate();

        Assert.Equal(1, changes);
        Assert.Equal(4, source.RowCount);
        Assert.Equal(source.Paging.FirstRowNumber + 1, Ids(source)[0]);
        Assert.Equal(items.Count, source.Paging.TotalItemCount);
    }

    [Fact]
    public void AStaleView_ShowsItsPageOnTheNextRead()
    {
        var (source, _) = Create(20, 5);
        source.Paging.GoToPage(1);

        source.Refresh();

        Assert.Equal(1, source.Paging.PageIndex);
        Assert.Equal(Range(6, 10), Ids(source));
    }

    [Fact]
    public void Summaries_CoverEveryPage_UnlessTheRowIsPageScoped()
    {
        var (source, items) = Create(12, 5);
        source.AddTableSummaryRow(new TableSummaryRow
        {
            Name = "Total", Position = SummaryPosition.Bottom,
            Columns = { new SummaryColumnDescription(nameof(PageItem.Amount), SummaryType.Sum) },
        });
        source.AddTableSummaryRow(new TableSummaryRow
        {
            Name = "Page", Position = SummaryPosition.Bottom, Scope = KumikoSummaryScope.Page,
            Columns = { new SummaryColumnDescription(nameof(PageItem.Amount), SummaryType.Sum) },
        });

        decimal Sum(int row) => Convert.ToDecimal(source.ComputedBottomSummaries[row].RawValues[nameof(PageItem.Amount)]);

        Assert.Equal((780m, 150m), (Sum(0), Sum(1)));
        source.Paging.GoToPage(2);
        Assert.Equal((780m, 230m), (Sum(0), Sum(1)));

        items[10].Amount += 1; // on the page
        Assert.Equal((781m, 231m), (Sum(0), Sum(1)));
        items[0].Amount += 1;  // on another page
        Assert.Equal((782m, 231m), (Sum(0), Sum(1)));
    }

    [Fact]
    public void Groups_AreMadeOfThePagesRows()
    {
        var (source, _) = Create(12, 5);
        source.AddGroupDescription(new GroupDescription(nameof(PageItem.Region)));

        Assert.Equal(5, Ids(source).Length);
        Assert.Equal(Range(1, 5), Ids(source).Order());
        source.CollapseAllGroups();
        Assert.Equal(2, source.RowCount);
        Assert.Equal((3, 12), (source.Paging.PageCount, source.Paging.TotalItemCount));

        source.ExpandAllGroups();
        source.Paging.GoToLast();
        Assert.Equal(new[] { 11, 12 }, Ids(source).Order());
    }

    [Fact]
    public void PageOf_And_ExpandToItem_FindItemsOnOtherPages()
    {
        var (source, items) = Create(12, 5);

        Assert.Equal(2, source.Paging.PageOf(items[11]));
        Assert.Equal(-1, source.Paging.PageOf(new PageItem(1)));

        int row = source.ExpandToItem(items[7]);

        Assert.Equal(1, source.Paging.PageIndex);
        Assert.Equal(2, row);
    }

    [Fact]
    public void ReorderRow_IsRefused()
    {
        var (source, _) = Create(12, 5);
        Assert.Equal(KumikoReorderResult.NotSupportedPaged, source.ReorderRow(0, 2));
        Assert.Equal(Range(1, 5), Ids(source));
    }

    [Fact]
    public void Settings_AreValidated()
    {
        var pager = new KumikoSource().Paging;

        Assert.Throws<ArgumentOutOfRangeException>(() => pager.PageSize = -1);
        Assert.Throws<ArgumentNullException>(() => pager.PageSizeOptions = null!);
        Assert.Throws<ArgumentException>(() => pager.PageSizeOptions = new[] { 10, 0 });
    }

    [Fact]
    public void PagingAndIncrementalLoading_AreExclusive_BothWays()
    {
        var items = new ObservableCollection<IncrementalLoading.LoadItem>();
        var incremental = new IncrementalLoading.FakeIncrementalSource(items);

        var first = new KumikoSource { IncrementalSource = incremental };
        var error = Assert.Throws<InvalidOperationException>(() => first.Paging.PageSize = 50);
        Assert.Contains("exclusive", error.Message);
        Assert.Equal(0, first.Paging.PageSize);
        first.IncrementalSource = null;
        first.Paging.PageSize = 50;

        var second = new KumikoSource();
        second.Paging.PageSize = 50;
        Assert.Throws<InvalidOperationException>(() => second.IncrementalSource = incremental);
        second.Paging.PageSize = 0;
        second.IncrementalSource = incremental;
    }

    [Fact]
    public async Task ABackgroundRebuild_PublishesThePage_AskedForMeanwhile()
    {
        var timeout = TimeSpan.FromSeconds(30);
        using var ui = new TestUiThread();
        var source = ui.Invoke(() =>
        {
            var grid = new KumikoSource { BackgroundRebuildThreshold = 10 };
            grid.SetColumns(new[] { new KumikoColumn { Header = "Id", PropertyName = nameof(PageItem.Id), ColumnType = KumikoColumnType.Numeric } });
            grid.Paging.PageSize = 50;
            grid.SetItems(Enumerable.Range(1, 1000).Select(i => new PageItem(i)).ToList());
            return grid;
        });
        await ui.Invoke(source.WhenViewUpdatedAsync).WaitAsync(timeout);

        var pages = new List<int>();
        ui.Invoke(() =>
        {
            source.Paging.PageChanged += (_, e) => pages.Add(e.PageIndex);
            source.Paging.GoToPage(3);
            source.SetSort(source.Columns[0], KumikoSortDirection.Descending, 1); // back to page 0
            source.Paging.GoToPage(2); // while the sort is still to come
            return true;
        });
        await ui.Invoke(source.WhenViewUpdatedAsync).WaitAsync(timeout);

        ui.Invoke(() =>
        {
            Assert.Equal(2, source.Paging.PageIndex);
            Assert.Equal(900, ((PageItem)source.GetItem(0)).Id);
            Assert.Equal((50, 20), (source.RowCount, source.Paging.PageCount));
            Assert.Equal(new[] { 3, 2 }, pages);
            return true;
        });
    }

    [Fact]
    public void StateChanged_FollowsTheNumbers()
    {
        var (source, items) = Create(12, 5);
        int changes = 0;
        source.Paging.StateChanged += (_, _) => changes++;

        items.Add(new PageItem(13));
        Assert.Equal(1, changes);
        source.Paging.GoToNext();
        Assert.Equal(2, changes);
        source.Refresh();
        Assert.Equal(2, changes);
        Assert.Equal(items.Count, source.Paging.TotalItemCount);
    }
}
