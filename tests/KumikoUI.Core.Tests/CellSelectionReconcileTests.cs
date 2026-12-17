using System.Collections.ObjectModel;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests;

/// <summary>Selected ranges follow their items and columns through every kind of view change (#336).</summary>
public class CellSelectionReconcileTests
{
    private sealed record Row(int Id, string Group);

    private static readonly string[] Names = { "A", "B", "C", "D" };

    private static (KumikoSource Source, KumikoSelectionModel Selection, ObservableCollection<Row> Items, KumikoColumn[] Columns) Grid(int rows = 10)
    {
        var items = new ObservableCollection<Row>(Enumerable.Range(0, rows).Select(i => new Row(i, i % 2 == 0 ? "x" : "y")));
        var columns = Names.Select((n, i) => new KumikoColumn { Header = n, PropertyName = i == 1 ? "Group" : "Id" }).ToArray();
        var source = new KumikoSource();
        source.SetColumns(columns);
        source.SetItems(items);
        return (source, new KumikoSelectionModel(source) { Unit = KumikoSelectionUnit.Cell }, items, columns);
    }

    private static IEnumerable<string> Cells(KumikoSelectionModel s) =>
        s.CellSelection.EnumerateCells().Select(c => $"{((Row)c.DataItem).Id}{c.Column.Header}").Order();

    [Fact]
    public void Sort_KeepsTheSameCells_AndSortingBackJoinsTheRange()
    {
        var (source, s, _, columns) = Grid();
        s.SelectRange(new CellPosition(2, 0), new CellPosition(5, 1));
        var before = Cells(s).ToArray();
        int changes = 0;
        s.SelectionChanged += (_, e) =>
        {
            changes++;
            Assert.Empty(e.AddedItems);
            Assert.Empty(e.RemovedItems);
        };

        source.SetSort(columns[1], KumikoSortDirection.Ascending); // 0 2 4 6 8 1 3 5 7 9
        Assert.Equal(before, Cells(s));
        Assert.Equal(2, s.SelectedRanges.Count);
        Assert.Equal(1, changes);
        Assert.Equal(new CellPosition(1, 0), s.Anchor);
        Assert.Equal(new KumikoCellRange(1, 2, 0, 1), s.CellSelection.ActiveRange); // the part with the anchor

        source.SetSort(columns[1], KumikoSortDirection.None);
        Assert.Equal(before, Cells(s));
        Assert.Equal(new KumikoCellRange(2, 5, 0, 1), Assert.Single(s.SelectedRanges));
    }

    [Fact]
    public void Filter_DropsHiddenRows_AndDoesNotBringThemBack()
    {
        var (source, s, _, _) = Grid();
        s.SelectRange(new CellPosition(2, 0), new CellPosition(5, 0));
        var snapshot = s.CellSelection;

        source.SetFilter(item => ((Row)item).Id != 3);
        Assert.Equal(new[] { "2A", "4A", "5A" }, Cells(s));
        Assert.Single(s.SelectedRanges); // rows 2, 3 and 4 of the filtered view
        Assert.False(snapshot.IsCurrent);
        Assert.True(s.CellSelection.IsCurrent);
        Assert.Equal(4, snapshot.EnumerateCells().Count()); // what was selected then

        source.SetFilter(null);
        Assert.Equal(new[] { "2A", "4A", "5A" }, Cells(s));
        Assert.Equal(2, s.SelectedRanges.Count);
    }

    [Fact]
    public void Group_SpansTheHeaders_AndCollapseDropsTheRowsInside()
    {
        var (source, s, _, _) = Grid(6);
        s.SelectDisplayColumns(0, 0);
        s.SetSelectedRanges(new[] { new KumikoCellRange(0, 5, 0, 0) });

        source.AddGroupDescription(new GroupDescription("Group")); // x: 0 2 4, y: 1 3 5
        Assert.Equal(6, s.CellSelection.CellCount);
        Assert.Equal(new KumikoCellRange(1, 7, 0, 0), Assert.Single(s.SelectedRanges)); // across the second header

        source.ToggleGroupExpansion(0);
        Assert.Equal(new[] { "1A", "3A", "5A" }, Cells(s));
        source.ToggleGroupExpansion(0);
        Assert.Equal(new[] { "1A", "3A", "5A" }, Cells(s));
    }

    [Fact]
    public void InsertAndRemove_MoveSplitAndCutRanges()
    {
        var (source, s, items, _) = Grid();
        s.SelectRange(new CellPosition(3, 1), new CellPosition(6, 1));

        items.Insert(0, new Row(100, "x"));
        Assert.Equal(new KumikoCellRange(4, 7, 1, 1), Assert.Single(s.SelectedRanges));

        items.Insert(6, new Row(101, "x")); // inside: not selected
        Assert.Equal(new[] { "3B", "4B", "5B", "6B" }, Cells(s));
        Assert.Equal(2, s.SelectedRanges.Count);
        Assert.Equal(new KumikoCellRange(4, 5, 1, 1), s.CellSelection.ActiveRange); // with the anchor

        items.RemoveAt(0);
        items.RemoveAt(3);
        Assert.Equal(new[] { "4B", "5B", "6B" }, Cells(s));
        items.Add(new Row(102, "y"));
        Assert.Equal(new[] { "4B", "5B", "6B" }, Cells(s));
        items.Clear();
        Assert.Empty(Cells(s));
        Assert.Equal(items.Count, source.RowCount);
    }

    [Fact]
    public void WholeAxes_FollowTheView()
    {
        var (source, s, items, columns) = Grid(3);
        s.SelectDisplayColumns(1, 1);
        items.Add(new Row(50, "x"));
        Assert.Equal(4, s.CellSelection.CellCount);
        Assert.True(s.IsCellSelected(items[3], columns[1]));
        source.SetFilter(item => ((Row)item).Id != 1);
        Assert.Equal(3, s.CellSelection.CellCount);
        source.SetFilter(null);
        Assert.Equal(4, s.CellSelection.CellCount);

        s.SelectRows(1, 1);
        columns[3].IsVisible = false;
        Assert.Equal(3, s.CellSelection.CellCount);
        columns[3].IsVisible = true;
        Assert.Equal(4, s.CellSelection.CellCount);
        Assert.True(s.IsRowSelected(1));
    }

    [Fact]
    public void SelectAll_ReportsRowsThatComeAndGo()
    {
        var (source, s, items, _) = Grid(4);
        s.SelectAll();
        var changes = new List<KumikoSelectionChangedEventArgs>();
        s.SelectionChanged += (_, e) => changes.Add(e);

        items.Insert(1, new Row(50, "x"));
        Assert.Equal(new object[] { items[1] }, changes[^1].AddedItems);
        Assert.Empty(changes[^1].RemovedItems);

        var removed = items[2];
        items.RemoveAt(2);
        Assert.Equal(new object[] { removed }, changes[^1].RemovedItems);
        Assert.Empty(changes[^1].AddedItems);

        source.SetFilter(item => ((Row)item).Id != 50);
        Assert.Equal(50, ((Row)Assert.Single(changes[^1].RemovedItems)).Id);
        Assert.Equal(3, changes.Count);
        Assert.Equal(3, s.SelectedItems.Count);
    }

    [Fact]
    public void Columns_ReorderSplits_AndHidingDrops()
    {
        var (source, s, _, columns) = Grid(3);
        s.SelectRange(new CellPosition(0, 0), new CellPosition(1, 1)); // A B

        source.ReorderColumn(1, 3); // A C D B
        Assert.Equal(new[] { "0A", "0B", "1A", "1B" }, Cells(s));
        Assert.Equal(2, s.SelectedRanges.Count);

        source.ReorderColumn(3, 1);
        Assert.Equal(new KumikoCellRange(0, 1, 0, 1), Assert.Single(s.SelectedRanges));

        int changes = 0;
        s.SelectionChanged += (_, _) => changes++;
        columns[0].IsVisible = false; // raises no view change
        Assert.Equal(new[] { "0B", "1B" }, Cells(s));
        Assert.False(s.Anchor.Column == 0);
        s.SyncColumnLayout(); // what the next frame does
        Assert.Equal(1, changes);

        columns[0].IsVisible = true;
        Assert.Equal(new[] { "0B", "1B" }, Cells(s));
        s.SelectCell(0, 2);
        Assert.Equal(3, changes); // the moved range, then the new one
    }

    [Fact]
    public void Freezing_MovesARangeToTheOtherPane()
    {
        var (_, s, _, columns) = Grid(3);
        s.SelectRange(new CellPosition(0, 1), new CellPosition(0, 3)); // B C D
        columns[3].FreezeMode = ColumnFreezeMode.Left; // D A B C

        Assert.Equal(new[] { "0B", "0C", "0D" }, Cells(s));
        Assert.Equal(new[] { new KumikoCellRange(0, 0, 0, 0), new KumikoCellRange(0, 0, 2, 3) }, s.SelectedRanges);
    }

    [Fact]
    public void ABatch_MovesTheRangesOnce()
    {
        var (source, s, items, columns) = Grid();
        s.SelectRange(new CellPosition(2, 0), new CellPosition(3, 0));
        int changes = 0;
        s.SelectionChanged += (_, _) => changes++;

        source.BeginUpdate();
        items.Insert(0, new Row(100, "x"));
        items.RemoveAt(3);
        source.SetSort(columns[0], KumikoSortDirection.Descending);
        source.EndUpdate();

        Assert.Equal(new[] { "3A" }, Cells(s));
        Assert.Equal(1, changes);
        Assert.Equal(items.Count, source.RowCount);
    }

    /// <summary>Random changes of rows and columns against a set of (item, column) pairs.</summary>
    [Fact]
    public void RandomChanges_KeepTheCellsOnTheirItemsAndColumns()
    {
        var random = new Random(108);
        for (int round = 0; round < 40; round++)
        {
            var (source, s, items, columns) = Grid(14);
            int id = 1000;
            var expected = new HashSet<(Row, KumikoColumn)>();
            void Select()
            {
                s.SetSelectedRanges(Enumerable.Range(0, 3).Select(_ =>
                    new KumikoCellRange(random.Next(source.RowCount), random.Next(source.RowCount), random.Next(4), random.Next(4))));
                expected = s.CellSelection.EnumerateCells().Select(c => ((Row)c.DataItem, c.Column)).ToHashSet();
            }
            Select();

            for (int step = 0; step < 20; step++)
            {
                switch (random.Next(9))
                {
                    case 0: items.Insert(random.Next(items.Count + 1), new Row(id++, "x")); break;
                    case 1 when items.Count > 3: items.RemoveAt(random.Next(items.Count)); break;
                    case 2: source.SetSort(columns[random.Next(4)], (KumikoSortDirection)random.Next(3)); break;
                    case 3: int cut = random.Next(5); source.SetFilter(item => ((Row)item).Id % 5 != cut); break;
                    case 4: source.SetFilter(null); break;
                    case 5: source.ReorderColumn(random.Next(4), random.Next(4)); break;
                    case 6: columns[random.Next(4)].IsVisible ^= true; break;
                    case 7 when source.GroupDescriptions.Count == 0: source.AddGroupDescription(new GroupDescription("Group")); break;
                    case 7: source.ClearGroupDescriptions(); break;
                    case 8 when source.GroupDescriptions.Count > 0: source.ToggleGroupExpansion(0); break;
                }

                var rows = Enumerable.Range(0, source.RowCount).Where(r => !source.IsNonDataRow(r)).Select(r => (Row)source.GetItem(r)).ToHashSet();
                expected.RemoveWhere(cell => !rows.Contains(cell.Item1) || !cell.Item2.IsVisible);
                Assert.Equal(expected.Select(c => (c.Item1.Id, c.Item2.Header)).Order(),
                    s.CellSelection.EnumerateCells().Select(c => (((Row)c.DataItem).Id, c.Column.Header)).Order());
                Assert.Equal(expected.Count, s.CellSelection.CellCount);
            }
        }
    }
}
