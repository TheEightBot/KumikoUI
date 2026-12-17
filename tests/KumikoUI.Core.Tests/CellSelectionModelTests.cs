using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.Input;

namespace KumikoUI.Core.Tests;

/// <summary>The cell selection model (#336): units and modes, ranges, the rows they cover, and the events.</summary>
public class CellSelectionModelTests
{
    // Columns: Name 0, Age 1, City 2, Dept 3, Score 4
    private static InputGrid Grid(int rows = 10, KumikoSelectionMode mode = KumikoSelectionMode.Extended,
        KumikoSelectionUnit unit = KumikoSelectionUnit.Cell) =>
        new(rows, configure: g =>
        {
            g.Selection.Mode = mode;
            g.Selection.Unit = unit;
        });

    private static string Cells(KumikoSelectionModel s) =>
        string.Join(" ", s.CellSelection.EnumerateCells().Select(c => $"{((InputGrid.Item)c.DataItem).Name}.{c.Column.Header}"));

    // ── Unit and mode ──

    [Fact]
    public void Row_IsTheDefault_AndReportsNoCells()
    {
        var g = new InputGrid(5);
        g.Selection.Select(g.Items[1]);

        Assert.Equal(KumikoSelectionUnit.Row, g.Selection.Unit);
        Assert.True(g.Selection.CellSelection.IsEmpty);
        Assert.Empty(g.Selection.SelectedRanges);
        Assert.True(g.Selection.IsCellSelected(1, 2));
        Assert.False(g.Selection.IsCellSelected(2, 2));
    }

    [Theory]
    [InlineData(KumikoSelectionUnit.Row)]
    [InlineData(KumikoSelectionUnit.Cell)]
    public void SelectionChanged_TellsWhy(KumikoSelectionUnit unit)
    {
        var g = new InputGrid(5);
        g.Selection.Unit = unit;
        var reasons = new List<KumikoSelectionChangeReason>();
        g.Selection.SelectionChanged += (_, e) => reasons.Add(e.Reason);

        g.Tap(20, g.RowY(1));
        g.Key(KumikoKey.Down);
        g.Selection.SelectRows(0, 1);
        g.Selection.SelectAll();
        g.Source.SetItems(g.Items.Take(2).ToList()); // the other rows are gone

        Assert.Equal(new[]
        {
            KumikoSelectionChangeReason.Pointer, KumikoSelectionChangeReason.Keyboard, KumikoSelectionChangeReason.Programmatic,
            KumikoSelectionChangeReason.SelectAll, KumikoSelectionChangeReason.ViewChanged,
        }, reasons);
    }

    [Fact]
    public void SelectColumns_TakesColumns_InDisplayOrder()
    {
        var g = new InputGrid(5);
        g.Selection.Unit = KumikoSelectionUnit.Cell;
        var columns = g.Source.DisplayColumns.ToArray();

        g.Selection.SelectColumns(columns[1], columns[0]);
        var range = Assert.Single(g.Selection.SelectedRanges);
        Assert.True(range is { SpansAllRows: true, FirstDisplayColumn: 0, LastDisplayColumn: 1 });

        g.Selection.SelectColumns(columns[2], columns[2], KumikoSelectionOperation.Add);
        Assert.Equal(2, g.Selection.SelectedRanges.Count);

        g.Selection.SelectColumns(columns[2], new KumikoColumn { PropertyName = "Other" });
        Assert.Equal(2, g.Selection.SelectedRanges.Count);
        Assert.Throws<ArgumentNullException>(() => g.Selection.SelectColumns(null!, columns[0]));
    }

    [Fact]
    public void ChangingTheUnit_ClearsTheSelection_AndKeepsTheCurrentCellAsAnchor()
    {
        var g = new InputGrid(5);
        g.Selection.SelectRange(1, 3);
        g.Select(2, 1);
        var changes = new List<KumikoSelectionChangedEventArgs>();
        g.Selection.SelectionChanged += (_, e) => changes.Add(e);

        g.Selection.Unit = KumikoSelectionUnit.Cell;

        Assert.Equal(3, Assert.Single(changes).RemovedItems.Count);
        Assert.Empty(g.Selection.SelectedItems);
        Assert.Equal(new CellPosition(2, 1), g.Selection.CurrentCell);
        Assert.Equal(new CellPosition(2, 1), g.Selection.Anchor);

        g.Selection.SelectAll();
        g.Selection.Unit = KumikoSelectionUnit.Row;
        Assert.Equal(3, changes.Count);
        Assert.Equal(5, changes[^1].RemovedItems.Count);
        Assert.Empty(g.Selection.SelectedItems);
    }

    [Theory]
    [InlineData(KumikoSelectionUnit.Cell)]
    [InlineData(KumikoSelectionUnit.RowOrCell)]
    public void Click_PerMode(KumikoSelectionUnit unit)
    {
        var none = Grid(5, KumikoSelectionMode.None, unit);
        none.Selection.HandleCellSelection(1, 1, false, false);
        Assert.True(none.Selection.CellSelection.IsEmpty);
        Assert.Equal(new CellPosition(1, 1), none.Selection.CurrentCell);

        var single = Grid(5, KumikoSelectionMode.Single, unit);
        single.Selection.HandleCellSelection(1, 1, false, false);
        single.Selection.HandleCellSelection(3, 2, shift: true, command: false);
        Assert.Equal("N03.City", Cells(single.Selection));
        single.Selection.HandleCellSelection(4, 2, shift: false, command: true);
        Assert.Equal("N04.City", Cells(single.Selection));

        var multiple = Grid(5, KumikoSelectionMode.Multiple, unit);
        multiple.Selection.HandleCellSelection(1, 1, false, false);
        multiple.Selection.HandleCellSelection(3, 2, shift: true, command: false);
        Assert.Equal("N01.Age N03.City", Cells(multiple.Selection));
        multiple.Selection.HandleCellSelection(1, 1, false, false);
        Assert.Equal("N03.City", Cells(multiple.Selection));
    }

    [Fact]
    public void Extended_ShiftReplacesTheActiveRange_AndKeepsTheOthers()
    {
        var g = Grid();
        g.Selection.HandleCellSelection(0, 0, false, false);
        g.Selection.HandleCellSelection(3, 1, false, command: true);
        g.Selection.HandleCellSelection(5, 2, shift: true, false);
        g.Selection.HandleCellSelection(4, 1, shift: true, false);

        Assert.Equal(new[] { new KumikoCellRange(0, 0, 0, 0), new KumikoCellRange(3, 4, 1, 1) }, g.Selection.SelectedRanges);
        Assert.Equal(new CellPosition(3, 1), g.Selection.Anchor);
        Assert.Equal(new CellPosition(4, 1), g.Selection.CurrentCell);

        g.Selection.HandleCellSelection(8, 3, shift: true, command: true);
        Assert.Equal(3, g.Selection.SelectedRanges.Count);
        Assert.Equal(new KumikoCellRange(3, 8, 1, 3), g.Selection.CellSelection.ActiveRange);
    }

    [Fact]
    public void ControlClick_OnASelectedCell_CutsItOut_AndALaterShiftAddsARange()
    {
        var g = Grid();
        g.Selection.SelectRange(new CellPosition(1, 0), new CellPosition(3, 2));
        g.Selection.HandleCellSelection(2, 1, false, command: true);

        Assert.Equal(8, g.Selection.CellSelection.CellCount);
        Assert.False(g.Selection.IsCellSelected(2, 1));
        Assert.Equal(4, g.Selection.SelectedRanges.Count);

        g.Selection.HandleCellSelection(2, 4, shift: true, false);
        Assert.Equal(8 + 3, g.Selection.CellSelection.CellCount); // (2,1) again, plus (2,3) and (2,4)
    }

    // ── Programmatic ──

    [Fact]
    public void SelectRange_TakesCornersInAnyOrder_InDisplayOrder()
    {
        var g = Grid();
        g.Score.FreezeMode = ColumnFreezeMode.Left; // display: Score Name Age City Dept
        g.Selection.SelectRange(new CellPosition(4, 1), new CellPosition(2, 4));

        Assert.Equal(new KumikoCellRange(2, 4, 0, 2), Assert.Single(g.Selection.SelectedRanges));
        Assert.Equal(new CellPosition(2, 4), g.Selection.CurrentCell);
        Assert.Equal(new CellPosition(4, 1), g.Selection.Anchor);
    }

    [Fact]
    public void Overlaps_CountOnce_AndEnumerateOnce()
    {
        var g = Grid(4);
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(0, 2, 0, 1), new KumikoCellRange(1, 3, 1, 2) });

        Assert.Equal(6 + 6 - 2, g.Selection.CellSelection.CellCount);
        Assert.Equal("N00.Name N00.Age N01.Name N01.Age N01.City N02.Name N02.Age N02.City N03.Age N03.City", Cells(g.Selection));
        Assert.Equal(new[] { 0, 1, 2, 3 }, g.Selection.CellSelection.EnumerateRows());
    }

    [Fact]
    public void RangesOutsideTheView_AreCutOff()
    {
        var g = Grid(3);
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(2, 50, 3, 90), new KumikoCellRange(10, 12, 0, 0) });

        Assert.Equal(new KumikoCellRange(2, 2, 3, 4), Assert.Single(g.Selection.SelectedRanges));
        g.Selection.SelectCell(7, 0);
        g.Selection.SelectCell(-1, 0);
        Assert.Equal(2, g.Selection.CellSelection.CellCount);
    }

    [Fact]
    public void SingleMode_HoldsOneCell_WhateverIsAsked()
    {
        var g = Grid(5, KumikoSelectionMode.Single);
        g.Selection.SelectRange(new CellPosition(0, 0), new CellPosition(2, 2));
        Assert.Equal("N02.City", Cells(g.Selection));
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(0, 1, 0, 1), new KumikoCellRange(3, 4, 1, 2) });
        Assert.Equal("N03.Age", Cells(g.Selection));
        g.Selection.AddRange(new KumikoCellRange(4, 4, 0, 4));
        Assert.Equal("N04.Name", Cells(g.Selection));
        g.Selection.SelectAll();
        Assert.Equal(1, g.Selection.CellSelection.CellCount);
    }

    [Fact]
    public void RowUnit_TheRangeMethods_SelectRows()
    {
        var g = new InputGrid(6);
        g.Selection.SelectRange(new CellPosition(1, 0), new CellPosition(2, 3));
        Assert.Equal(new[] { 1, 2 }, g.Selection.SelectedRows.Order());
        g.Selection.AddRange(new KumikoCellRange(4, 4, 0, 0));
        Assert.Equal(new[] { 1, 2, 4 }, g.Selection.SelectedRows.Order());
        g.Selection.DeselectRange(new KumikoCellRange(2, 4, 1, 1));
        Assert.Equal(new[] { 1 }, g.Selection.SelectedRows);
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(0, 0, 0, 0), new KumikoCellRange(5, 5, 0, 0) });
        Assert.Equal(new[] { 0, 5 }, g.Selection.SelectedRows.Order());
        g.Selection.SelectCell(3, 2);
        Assert.Equal(new[] { 3 }, g.Selection.SelectedRows);
        Assert.Equal(new CellPosition(3, 2), g.Selection.CurrentCell);
    }

    // ── Rows ──

    [Fact]
    public void FullySelectedRows_AreTheSelectedItems()
    {
        var g = Grid(6);
        g.Selection.SetSelectedRanges(new[]
        {
            new KumikoCellRange(0, 3, 0, 2), new KumikoCellRange(2, 4, 2, 4), KumikoCellRange.EntireRows(5, 5),
        });

        Assert.Equal(new[] { 2, 3, 5 }, g.Selection.SelectedRows);
        Assert.Equal(new object[] { g.Items[2], g.Items[3], g.Items[5] }, g.Selection.SelectedItems);
        Assert.Equal(3, g.Selection.SelectedItems.Count);
        Assert.Contains(g.Items[2], g.Selection.SelectedItems);
        Assert.DoesNotContain(g.Items[0], g.Selection.SelectedItems);
        Assert.True(g.Selection.IsRowSelected(3));
        Assert.False(g.Selection.IsRowSelected(4));
        Assert.True(g.Selection.SelectedRows.SetEquals(new[] { 5, 3, 2 }));
    }

    [Fact]
    public void RowMethods_SelectWholeRows()
    {
        var g = Grid(6);
        g.Selection.Select(g.Items[1]);
        g.Selection.Select(g.Items[3]);
        Assert.Equal(new[] { 1, 3 }, g.Selection.SelectedRows);
        Assert.All(g.Selection.SelectedRanges, r => Assert.True(r.SpansAllColumns));

        g.Selection.Deselect(g.Items[1]);
        Assert.Equal(new[] { 3 }, g.Selection.SelectedRows);

        g.Selection.SetSelectedItems(new[] { g.Items[4], g.Items[0], g.Items[1] });
        Assert.Equal(new[] { 0, 1, 4 }, g.Selection.SelectedRows);
        Assert.Equal(2, g.Selection.SelectedRanges.Count);

        g.Selection.SelectRange(2, 3);
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, g.Selection.SelectedRows);

        g.Selection.SetRangeSelected(1, 4, false);
        Assert.Equal(new[] { 0 }, g.Selection.SelectedRows);
    }

    [Fact]
    public void SetSelectedItems_WithTheRowsThatAreSelected_KeepsTheCells()
    {
        var g = Grid(6);
        g.Selection.SelectCell(2, 2);

        g.Selection.SetSelectedItems(Array.Empty<object>());
        Assert.Equal(1, g.Selection.CellSelection.CellCount);

        g.Selection.AddRange(KumikoCellRange.EntireRows(4, 4));
        g.Selection.SetSelectedItems(new[] { g.Items[4] });
        Assert.Equal(6, g.Selection.CellSelection.CellCount);

        g.Selection.SetSelectedItems(new[] { g.Items[5] });
        Assert.Equal(5, g.Selection.CellSelection.CellCount);
    }

    [Fact]
    public void SelectAll_IsOneRange_ThatCoversWhatAppearsLater()
    {
        var g = Grid(6);
        g.Selection.SelectAll();

        var range = Assert.Single(g.Selection.SelectedRanges);
        Assert.True(range.SpansAllRows && range.SpansAllColumns);
        Assert.Equal((0, 5, 0, 4), (range.TopRow, range.BottomRow, range.FirstDisplayColumn, range.LastDisplayColumn));
        Assert.Equal(30, g.Selection.CellSelection.CellCount);
        Assert.Equal(6, g.Selection.SelectedItems.Count);
        Assert.True(g.Selection.CheckAllState);
    }

    [Fact]
    public void GroupRows_AndTheSelectionColumn_AreCovered_ButNotSelected()
    {
        var g = Grid(4);
        g.Source.SetColumns(new KumikoColumn[] { new KumikoSelectionColumn(), g.Name, g.Age, g.City });
        g.Source.AddGroupDescription(new GroupDescription("City")); // 2 headers, 4 rows
        g.Selection.SelectAll();

        Assert.Equal(6, g.Selection.SelectedRanges[0].RowCount);
        Assert.Equal(4 * 3, g.Selection.CellSelection.CellCount);
        Assert.Equal(12, g.Selection.CellSelection.EnumerateCells().Count());
        Assert.False(g.Selection.IsCellSelected(0, 1));
        Assert.False(g.Selection.IsCellSelected(1, 0));
        Assert.Equal(4, g.Selection.SelectedRows.Count);

        g.Selection.SelectRange(new CellPosition(1, 1), new CellPosition(2, 3));
        Assert.Equal(new[] { 1, 2 }, g.Selection.SelectedRows); // every column but the check boxes
    }

    [Fact]
    public void CanSelectItem_KeepsTheCellsOfARowOut()
    {
        bool lockRow1 = true;
        var g = Grid(5);
        g.Selection.CanSelectItem = item => !(lockRow1 && item == g.Items[1]);
        g.Selection.SelectRange(new CellPosition(0, 0), new CellPosition(2, 1));

        Assert.Equal("N00.Name N00.Age N02.Name N02.Age", Cells(g.Selection));
        Assert.False(g.Selection.IsCellSelected(1, 0));

        g.Selection.HandleCellSelection(1, 1, false, false); // takes the current cell only
        Assert.Equal(4, g.Selection.CellSelection.CellCount);
        Assert.Equal(new CellPosition(1, 1), g.Selection.CurrentCell);
        g.Selection.HandleCellSelection(3, 1, shift: true, false); // and is where the next range starts
        Assert.Equal("N02.Age N03.Age", Cells(g.Selection));

        int changes = 0;
        g.Selection.SelectionChanged += (_, _) => changes++;
        lockRow1 = false;
        g.Selection.RefreshSelectability();
        Assert.Equal(1, changes);
        Assert.Equal(3, g.Selection.CellSelection.CellCount);
        g.Selection.RefreshSelectability();
        Assert.Equal(1, changes);
    }

    // ── Events ──

    [Fact]
    public void SelectionChanged_IsRaisedForCells_WithTheRowsThatBecameFull()
    {
        var g = Grid(5);
        var changes = new List<KumikoSelectionChangedEventArgs>();
        g.Selection.SelectionChanged += (_, e) => changes.Add(e);

        g.Selection.SelectCell(1, 1);
        g.Selection.SelectCell(1, 1);
        g.Selection.SelectRows(0, 2);
        g.Selection.SelectRows(2, 3);

        Assert.Equal(3, changes.Count);
        Assert.Empty(changes[0].AddedItems);
        Assert.Equal(KumikoSelectionUnit.Cell, changes[0].Unit);
        Assert.Equal(1, changes[0].CellSelection.CellCount);
        Assert.Equal(new CellPosition(1, 1), changes[0].CurrentCell);
        Assert.Equal(new object[] { g.Items[0], g.Items[1], g.Items[2] }, changes[1].AddedItems);
        Assert.Equal(new object[] { g.Items[3] }, changes[2].AddedItems);
        Assert.Equal(new object[] { g.Items[0], g.Items[1] }, changes[2].RemovedItems);
        Assert.Equal(new[] { 2, 3 }, changes[2].SelectedRows);
    }

    [Fact]
    public void SelectionChanging_ShowsTheCells_AndCancelKeepsThem()
    {
        var g = Grid(5);
        g.Selection.SelectCell(0, 0);
        KumikoSelectionChangingEventArgs? args = null;
        int changed = 0;
        g.Selection.SelectionChanging += (_, e) => { args = e; e.Cancel = true; };
        g.Selection.SelectionChanged += (_, _) => changed++;

        g.Selection.HandleCellSelection(2, 2, shift: true, false);

        Assert.Equal(9, args!.CellSelection.CellCount);
        Assert.Equal(KumikoSelectionChangeReason.Pointer, args.Reason);
        Assert.Equal(1, g.Selection.CellSelection.CellCount);
        Assert.Equal(new CellPosition(0, 0), g.Selection.Anchor);
        Assert.Equal(0, changed);
    }

    [Fact]
    public void AChangingHandlerThatSorts_StillSelectsTheSameCells()
    {
        var g = Grid(5);
        g.Selection.SelectionChanging += (_, _) => g.Source.SetSort(g.Score, KumikoSortDirection.Descending);

        g.Selection.SelectRange(new CellPosition(0, 0), new CellPosition(1, 0));

        Assert.Equal("N01.Name N00.Name", Cells(g.Selection));
        Assert.Equal(new KumikoCellRange(3, 4, 0, 0), Assert.Single(g.Selection.SelectedRanges));
    }

    [Fact]
    public void Deselect_OfAWholeColumn_KeepsTheRestWhole()
    {
        var g = Grid(4);
        g.Selection.SelectDisplayColumns(0, 2);
        g.Selection.DeselectRange(KumikoCellRange.EntireDisplayColumns(1, 1));

        Assert.Equal(8, g.Selection.CellSelection.CellCount);
        Assert.All(g.Selection.SelectedRanges, r => Assert.True(r.SpansAllRows));
    }

    /// <summary>The ranges against a plain set of cells, through random adding, removing and toggling.</summary>
    [Fact]
    public void RandomRanges_MatchASetOfCells()
    {
        var random = new Random(336);
        for (int round = 0; round < 60; round++)
        {
            var g = Grid(9);
            var expected = new HashSet<(int Row, int Column)>();
            for (int step = 0; step < 25; step++)
            {
                int top = random.Next(9), bottom = random.Next(top, 9), first = random.Next(5), last = random.Next(first, 5);
                var range = random.Next(8) switch
                {
                    0 => KumikoCellRange.EntireRows(top, bottom),
                    1 => KumikoCellRange.EntireDisplayColumns(first, last),
                    _ => new KumikoCellRange(top, bottom, first, last),
                };
                var cells = from r in Enumerable.Range(0, 9) from c in Enumerable.Range(0, 5) where range.ContainsDisplayCell(r, c) select (r, c);
                if (random.Next(2) == 0)
                {
                    g.Selection.AddRange(range);
                    expected.UnionWith(cells);
                }
                else
                {
                    g.Selection.DeselectRange(range);
                    expected.ExceptWith(cells);
                }

                Assert.Equal(expected.Count, g.Selection.CellSelection.CellCount);
                Assert.Equal(expected.Order(), from r in Enumerable.Range(0, 9)
                                               from c in Enumerable.Range(0, 5)
                                               where g.Selection.IsCellSelected(r, c)
                                               select (r, c));
                Assert.Equal(Enumerable.Range(0, 9).Where(r => Enumerable.Range(0, 5).All(c => expected.Contains((r, c)))),
                    g.Selection.SelectedRows);
            }
        }
    }
}
