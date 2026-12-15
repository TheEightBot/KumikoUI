using System.Collections.ObjectModel;
using System.ComponentModel;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Tests.RowDetails;

/// <summary>Which rows show details (#341): opening, closing, events, triggers, and what the data does to the set.</summary>
public class RowDetailsModelTests
{
    private sealed class Item(string name)
    {
        public string Name { get; } = name;
    }

    private static (KumikoSource Source, ObservableCollection<Item> Items) Create(int count = 5)
    {
        var items = new ObservableCollection<Item>(Enumerable.Range(0, count).Select(i => new Item($"N{i}")));
        var source = new KumikoSource();
        source.SetColumns(new[] { new KumikoColumn { Header = "Name", PropertyName = nameof(Item.Name) } });
        source.SetItems(items);
        source.RowDetails.Renderer = new KumikoFieldListRowDetails();
        return (source, items);
    }

    [Fact]
    public void Defaults_AreOff()
    {
        var details = new KumikoSource().RowDetails;

        Assert.False(details.IsEnabled);
        Assert.Equal(KumikoRowDetailsTriggers.Toggle, details.Triggers);
        Assert.Equal(KumikoRowDetailsHeightMode.Fixed, details.HeightMode);
        Assert.Equal(120, details.Height);
        Assert.True(details.AllowMultipleExpanded);
        Assert.True(details.ScrollIntoViewOnExpand);
        Assert.Empty(details.ExpandedItems);
    }

    [Fact]
    public void SetExpanded_RaisesBothEvents_AndOnlyOnChange()
    {
        var (source, items) = Create();
        var log = new List<string>();
        source.RowDetails.Expanding += (_, e) => log.Add($"ing {((Item)e.DataItem).Name} {e.RowIndex} {e.IsExpanding}");
        source.RowDetails.ExpandedChanged += (_, e) => log.Add($"ed {((Item)e.DataItem).Name} {e.IsExpanded}");

        Assert.True(source.RowDetails.SetExpanded(items[2], true));
        Assert.True(source.RowDetails.SetExpanded(items[2], true));
        Assert.True(source.RowDetails.SetExpanded(items[2], false));

        Assert.Equal(new[] { "ing N2 2 True", "ed N2 True", "ing N2 2 False", "ed N2 False" }, log);
    }

    [Fact]
    public void ACanceledChange_ChangesNothing()
    {
        var (source, items) = Create();
        source.RowDetails.Expanding += (_, e) => e.Cancel = true;

        Assert.False(source.RowDetails.SetExpanded(items[0], true));
        Assert.False(source.RowDetails.Toggle(0));
        Assert.Equal(0, source.RowDetails.ExpandedCount);
    }

    [Fact]
    public void HasDetails_KeepsItemsClosed()
    {
        var (source, items) = Create();
        source.RowDetails.HasDetails = o => ((Item)o).Name != "N1";

        Assert.False(source.RowDetails.SetExpanded(items[1], true));
        source.RowDetails.ExpandAll();

        Assert.Equal(4, source.RowDetails.ExpandedCount);
        Assert.False(source.RowDetails.IsExpanded(items[1]));
    }

    [Fact]
    public void OneAtATime_ClosesTheOther_AndExpandAllDoesNothing()
    {
        var (source, items) = Create();
        source.RowDetails.AllowMultipleExpanded = false;
        var closed = new List<object>();
        source.RowDetails.ExpandedChanged += (_, e) => { if (!e.IsExpanded) closed.Add(e.DataItem); };

        source.RowDetails.SetExpanded(items[0], true);
        source.RowDetails.SetExpanded(items[3], true);
        source.RowDetails.ExpandAll();

        Assert.Equal(new object[] { items[3] }, source.RowDetails.ExpandedItems);
        Assert.Equal(new object[] { items[0] }, closed);
    }

    [Fact]
    public void Toggle_IgnoresRowsWithoutAnItem()
    {
        var (source, _) = Create();
        source.AddGroupDescription(new GroupDescription(nameof(Item.Name)));

        Assert.False(source.RowDetails.Toggle(0)); // a group header
        Assert.False(source.RowDetails.Toggle(-1));
        Assert.False(source.RowDetails.Toggle(999));
        Assert.True(source.RowDetails.Toggle(1));
    }

    [Fact]
    public void OpenRows_SurviveSortFilterAndGrouping()
    {
        var (source, items) = Create();
        source.RowDetails.SetExpanded(items[1], true);
        var name = source.Columns[0];

        source.ToggleSort(name);
        source.ToggleSort(name);
        Assert.True(source.RowDetails.IsExpanded(items[1]));
        source.SetColumnFilter(name, new FilterDescription(name) { SelectedValues = new HashSet<string> { "N4" } });
        Assert.Equal(1, source.RowCount);
        Assert.True(source.RowDetails.IsExpanded(items[1]));
        source.SetColumnFilter(name, null);
        source.AddGroupDescription(new GroupDescription(nameof(Item.Name)));
        Assert.True(source.RowDetails.IsExpanded(items[1]));
    }

    [Fact]
    public void ItemsThatLeaveTheSource_AreForgotten()
    {
        var (source, items) = Create();
        source.RowDetails.ExpandAll();
        var (removed, replaced, kept) = (items[0], items[1], items[2]);

        items.Remove(removed);
        items[0] = new Item("new");
        Assert.False(source.RowDetails.IsExpanded(removed));
        Assert.False(source.RowDetails.IsExpanded(replaced));
        items.Move(1, 0);
        Assert.True(source.RowDetails.IsExpanded(kept));
        source.SetItems(new List<Item> { kept, new("x") });
        Assert.Equal(new object[] { kept }, source.RowDetails.ExpandedItems);
        items.Clear();
        source.SetItems(items);
        Assert.Empty(source.RowDetails.ExpandedItems);
    }

    [Fact]
    public void ClearingTheCollection_ForgetsTheItems()
    {
        var (source, items) = Create();
        source.RowDetails.ExpandAll();

        items.Clear();

        Assert.Equal(0, source.RowDetails.ExpandedCount);
        Assert.Equal(items.Count, source.RowCount);
    }

    [Fact]
    public void RemoveRows_ForgetsTheItems()
    {
        var items = Enumerable.Range(0, 4).Select(i => new Item($"N{i}")).ToList(); // not observable
        var source = new KumikoSource();
        source.SetItems(items);
        source.RowDetails.Renderer = new KumikoFieldListRowDetails();
        source.RowDetails.ExpandAll();
        object first = items[0];

        source.RemoveItems(new[] { first });

        Assert.Equal(3, source.RowDetails.ExpandedCount);
        Assert.False(source.RowDetails.IsExpanded(first));
    }

    [Fact]
    public void SelectionTrigger_FollowsTheSelection()
    {
        var (source, items) = Create();
        source.RowDetails.Triggers = KumikoRowDetailsTriggers.Selection;
        var selection = new KumikoSelectionModel(source) { Mode = KumikoSelectionMode.Extended };

        selection.HandleRowSelection(1, false, false);
        Assert.Equal(new object[] { items[1] }, source.RowDetails.ExpandedItems);
        selection.HandleRowSelection(3, false, true);
        Assert.Equal(2, source.RowDetails.ExpandedCount);
        selection.HandleRowSelection(4, false, false);
        Assert.Equal(new object[] { items[4] }, source.RowDetails.ExpandedItems);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-5f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Height_RejectsWhatIsNoHeight(float height) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new KumikoSource().RowDetails.Height = height);

    [Fact]
    public void RedrawRequested_RedrawsTheGrid_UntilTheRendererIsReplaced()
    {
        var (source, _) = Create();
        var renderer = new RowDetailsGridTests.ButtonPanel();
        source.RowDetails.Renderer = renderer;
        int changes = 0;
        source.ViewChanged += (_, _) => changes++;

        renderer.RequestRedraw();
        Assert.Equal(1, changes);
        source.RowDetails.Renderer = null;
        changes = 0;
        renderer.RequestRedraw();
        Assert.Equal(0, changes);
    }

    [Fact]
    public void TheToggleColumn_IsLeftOutOfTextAndMenus()
    {
        var column = new KumikoRowDetailsColumn();

        Assert.Equal(KumikoColumnType.RowDetailsToggle, column.ColumnType);
        Assert.Equal(KumikoRowDetailsColumn.DefaultToggleWidth, column.Width);
        Assert.True(column.IsChrome);
        Assert.False(column.AllowSorting);
        Assert.False(column.IsSearchable);
        Assert.Equal(KumikoSummaryTypes.None, column.EffectiveAllowedSummaries);
        Assert.False(KumikoUI.Core.Export.KumikoExportColumns.IsExportable(column));
    }
}
