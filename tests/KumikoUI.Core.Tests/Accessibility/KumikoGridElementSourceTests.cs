using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Tests.Accessibility;

/// <summary>The grid as elements (#456, #338): shape, identity, geometry, names and states.</summary>
public class KumikoGridElementSourceTests
{
    private static GroupDescription ByCity() => new(nameof(SemanticGrid.Person.City)) { Header = "City" };

    private static TableSummaryRow Totals(SummaryPosition position) => new("Totals")
    {
        Title = "Total",
        Position = position,
        Columns = { new SummaryColumnDescription(nameof(SemanticGrid.Person.Age), SummaryType.Sum) },
    };

    // ── Shape ─────────────────────────────────────────────────────

    [Fact]
    public void PlainGrid_HasAHeaderRowAndTheRowsOnScreen()
    {
        var grid = new SemanticGrid(rows: 2);
        Assert.Equal("""
            Grid 'Data grid'
              HeaderRow r0
                ColumnHeader r0 c0 'Name'
                ColumnHeader r0 c1 'Age'
                ColumnHeader r0 c2 'City'
                ColumnHeader r0 c3 'Active'
              Row r1 'P00'
                Cell r1 c0 = 'P00'
                Cell r1 c1 = '20'
                Cell r1 c2 = 'Oslo'
                Cell r1 c3
              Row r2 'P01'
                Cell r2 c0 = 'P01'
                Cell r2 c1 = '21'
                Cell r2 c2 = 'Rome'
                Cell r2 c3

            """.ReplaceLineEndings("\n"), grid.Dump());
    }

    [Fact]
    public void GroupedGrid_IsATreeGrid_WithLevelsAndPositions()
    {
        var grid = new SemanticGrid(rows: 4, g => g.Source.AddGroupDescription(ByCity()));
        grid.Source.ToggleGroupExpansion(0);
        grid.Draw();
        Assert.Equal("""
            TreeGrid 'Data grid'
              Toolbar 'Grouped columns'
                Button 1/1 'City'
              HeaderRow r0
                ColumnHeader r0 c0 'Name'
                ColumnHeader r0 c1 'Age'
                ColumnHeader r0 c2 'City'
                ColumnHeader r0 c3 'Active'
              Row r1 L1 1/2 'City: Oslo, 2 items'
              Row r2 L1 2/2 'City: Rome, 2 items'
              Row r3 L2 'P01'
              Row r4 L2 'P03'

            """.ReplaceLineEndings("\n"), grid.Dump(cells: false));

        var closed = grid.Node(grid.At(0, -1));
        Assert.True(closed.States.HasFlag(KumikoSemanticStates.Collapsed));
        Assert.Equal(2, closed.ItemCount);
        Assert.True(closed.Actions.HasFlag(KumikoSemanticActions.Expand));
        var cell = grid.Node(Assert.Single(grid.Children(grid.At(0, -1))));
        Assert.Equal((0, 4), (cell.ColumnIndex, cell.ColumnSpan));
    }

    [Fact]
    public void NestedGroups_ArePositionedAmongTheirSiblings()
    {
        var grid = new SemanticGrid(rows: 20, g =>
        {
            g.Source.AddGroupDescription(ByCity());
            g.Source.AddGroupDescription(new GroupDescription(nameof(SemanticGrid.Person.Age)));
        });
        var headers = Enumerable.Range(0, grid.Source.RowCount).Where(grid.Source.IsGroupHeaderRow)
            .Select(r => grid.Node(grid.At(r, -1))).Select(n => (n.Level, n.PositionInSet, n.SetSize)).ToList();
        Assert.Equal((1, 1, 2), headers[0]);
        Assert.Equal((2, 1, 5), headers[1]);
        Assert.Equal((2, 5, 5), headers[5]);
        Assert.Equal((1, 2, 2), headers[6]);
    }

    [Fact]
    public void Summaries_AreRowsAroundTheBody()
    {
        var grid = new SemanticGrid(rows: 3, g =>
        {
            g.Source.AddTableSummaryRow(Totals(SummaryPosition.Top));
            g.Source.AddTableSummaryRow(Totals(SummaryPosition.Bottom));
        });
        Assert.True(grid.Tree.TryGetCollection(grid.Tree.Root, out var size));
        Assert.Equal((6, 4, 1), (size.RowCount, size.ColumnCount, size.HeaderRowCount));

        foreach (int row in new[] { 1, 5 })
        {
            var summary = grid.Node(grid.Tree.GetItem(grid.Tree.Root, row, -1));
            Assert.Equal((row, "Total", "summary row"), (summary.RowIndex, summary.Name, summary.RoleDescription));
            var cell = grid.Node(grid.Tree.GetItem(grid.Tree.Root, row, 1));
            Assert.Contains("63", cell.Value);
            Assert.False(cell.Bounds.Width <= 0);
            Assert.True(grid.Tree.IdComparer.Equals(cell.Id, Center(grid, cell)));
        }
        Assert.Equal("P00", grid.Node(grid.Tree.GetItem(grid.Tree.Root, 2, 0)).Value);
    }

    [Fact]
    public void EmptyGrid_HasOnlyItsHeader()
    {
        var grid = new SemanticGrid(rows: 0);
        Assert.Equal(KumikoSemanticRole.HeaderRow, Assert.Single(grid.Children(grid.Tree.Root)).Role);
        Assert.True(grid.Tree.Focused.IsEmpty);
        Assert.True(grid.Tree.GetItem(grid.Tree.Root, 1, 0).IsEmpty);
    }

    [Fact]
    public void Items_AreAnsweredOffScreen_AndOutOfRangeIsEmpty()
    {
        var grid = new SemanticGrid(rows: 1000);
        var far = grid.Node(grid.At(900, 0));
        Assert.Equal(("P900", 901), (far.Value, far.RowIndex));
        Assert.True(far.States.HasFlag(KumikoSemanticStates.Offscreen));
        Assert.InRange(grid.Children(grid.Tree.Root).Count, 9, 12);
        Assert.True(grid.Tree.GetItem(grid.Tree.Root, 1001, 0).IsEmpty);
        Assert.True(grid.Tree.GetItem(grid.Tree.Root, 1, 4).IsEmpty);
        Assert.True(grid.Tree.GetItem(grid.Tree.Root, -1, 0).IsEmpty);
    }

    [Fact]
    public void TheCurrentCell_IsRealized_WhenItIsScrolledAway()
    {
        var grid = new SemanticGrid(rows: 100);
        grid.Engine.Selection.SetCurrentCell(2, 1);
        grid.Engine.Scroll.ScrollTo(0, 1500);
        grid.Draw();
        var focused = grid.Tree.Focused;
        Assert.Contains(grid.Realized(), id => grid.Tree.IdComparer.Equals(id, focused));
        Assert.True(grid.Node(focused).States.HasFlag(KumikoSemanticStates.Offscreen | KumikoSemanticStates.Current));

        // Reading order holds: the row above comes first
        var rows = grid.Children(grid.Tree.Root).Where(id => id.Role == KumikoSemanticRole.Row).Select(id => grid.Node(id).RowIndex).ToList();
        Assert.Equal(rows.Order(), rows);
        Assert.Equal(rows.Distinct().Count(), rows.Count);
    }

    // ── Identity ──────────────────────────────────────────────────

    [Fact]
    public void Ids_AndHandles_SurviveSortFilterAndRegroup()
    {
        var grid = new SemanticGrid(rows: 6).Listen();
        var id = grid.At(1, 2); // P01, Rome
        var header = grid.Header(2);
        int handle = grid.Tree.GetHandle(id);
        Assert.Equal("Rome", grid.Node(id).Value);

        void Same(string step)
        {
            grid.Frame();
            Assert.Equal("Rome", grid.Node(id).Value);
            int row = grid.Source.IndexOfRowKey(grid.People[1]);
            Assert.True(grid.Tree.IdComparer.Equals(id, grid.At(row, 2)), step);
            Assert.Equal(row + 1, grid.Node(id).RowIndex);
            Assert.True(handle == grid.Tree.GetHandle(id), step);
            Assert.True(grid.Tree.IdComparer.Equals(header, grid.Header(2)), step);
        }

        grid.Source.SetSort(grid.Column("Name"), KumikoSortDirection.Descending);
        Same("sort");
        grid.Source.SetFilter(r => ((SemanticGrid.Person)r).City == "Rome");
        Same("filter");
        grid.Source.AddGroupDescription(ByCity());
        Same("group");
        grid.Source.ClearGroupDescriptions();
        Same("ungroup");
    }

    [Fact]
    public void Ids_SurviveScrolling_AndAGroupKeepsItsIdWhenCollapsed()
    {
        var grid = new SemanticGrid(rows: 100, g => g.Source.AddGroupDescription(ByCity()));
        var group = grid.At(0, -1);
        var row = grid.At(3, -1);
        grid.Engine.Scroll.ScrollTo(0, 60);
        grid.Draw();
        Assert.True(grid.Tree.IdComparer.Equals(row, grid.At(3, -1)));
        grid.Source.ToggleGroupExpansion(0);
        grid.Draw();
        Assert.True(grid.Tree.IdComparer.Equals(group, grid.At(0, -1)));
        Assert.Equal(1, grid.Node(group).RowIndex);
        Assert.False(grid.Tree.TryGetNode(row, out _)); // its row is in the closed group
    }

    [Fact]
    public void RemovedRows_LoseTheirHandle_AndAnswerNothing()
    {
        var items = new System.Collections.ObjectModel.ObservableCollection<SemanticGrid.Person>(new SemanticGrid(rows: 4).People);
        var grid = new SemanticGrid(rows: 0, g => g.Source.SetItems(items)).Listen();
        var gone = grid.At(0, 0);
        int handle = grid.Tree.GetHandle(gone);
        items.RemoveAt(0);
        var published = grid.Frame();
        Assert.False(grid.Tree.TryGetNode(gone, out _));
        Assert.False(grid.Tree.TryGetId(handle, out _));
        Assert.Contains(published, c => c.Kind.HasFlag(KumikoSemanticsChangeKind.Structure));
    }

    [Fact]
    public void TheSameItemTwice_IsTwoElements()
    {
        var person = new SemanticGrid.Person { Name = "Twin" };
        var grid = new SemanticGrid(rows: 0, g => g.Source.SetItems(new[] { person, person }));
        Assert.False(grid.Tree.IdComparer.Equals(grid.At(0, 0), grid.At(1, 0)));
        Assert.Equal(1, grid.Node(grid.At(0, 0)).RowIndex);
        Assert.Equal(2, grid.Node(grid.At(1, 0)).RowIndex);
    }

    // ── Columns ───────────────────────────────────────────────────

    [Fact]
    public void Columns_AreNumberedOnScreen_HiddenOnesSkipped_FrozenOnesFirst()
    {
        var grid = new SemanticGrid(rows: 3, g =>
        {
            g.Column("Age").IsVisible = false;
            g.Column("City").FreezeMode = ColumnFreezeMode.Left;
        });
        Assert.Equal(["City", "Name", "Active"], Enumerable.Range(0, 3).Select(c => grid.Node(grid.Header(c)).Name!));
        Assert.Equal("Oslo", grid.Node(grid.At(0, 0)).Value);
        Assert.True(grid.Node(grid.At(0, 0)).States.HasFlag(KumikoSemanticStates.Frozen));

        grid.Engine.Selection.SetCurrentCell(0, 0); // Name, by its place in Columns
        Assert.Equal(1, grid.Node(grid.Tree.Focused).ColumnIndex);
        Assert.Contains("column 2", grid.Node(grid.Tree.Root).Description);

        var headers = new List<KumikoSemanticId>();
        grid.Tree.GetHeaders(grid.At(0, 1), KumikoHeaderAxis.Column, headers);
        Assert.True(grid.Tree.IdComparer.Equals(grid.Header(1), Assert.Single(headers)));
    }

    [Fact]
    public void ColumnNames_PreferTheAccessibleName()
    {
        var grid = new SemanticGrid(rows: 1, g =>
        {
            g.Column("Age").AccessibleName = "Age in years";
            g.Source.Columns[2].Header = "";
        });
        Assert.Equal("Age in years", grid.Node(grid.Header(1)).Name);
        Assert.False(string.IsNullOrEmpty(grid.Node(grid.Header(2)).Name));
    }

    // ── Geometry ──────────────────────────────────────────────────

    public static TheoryData<string> Layouts() => ["plain", "frozen", "grouped", "handle-left", "handle-right", "summaries"];

    [Theory]
    [MemberData(nameof(Layouts))]
    public void TheCenterOfEveryRealizedElement_IsThatElement(string layout)
    {
        var grid = new SemanticGrid(rows: 60, g =>
        {
            switch (layout)
            {
                case "frozen":
                    g.Column("City").FreezeMode = ColumnFreezeMode.Left;
                    g.Column("Active").FreezeMode = ColumnFreezeMode.Right;
                    g.Source.FrozenRowCount = 2;
                    break;
                case "grouped":
                    g.Source.AddGroupDescription(ByCity());
                    break;
                case "handle-left" or "handle-right":
                    g.Engine.Style.ShowRowDragHandle = true;
                    g.Engine.Style.RowDragHandlePosition = layout == "handle-left" ? DragHandlePosition.Left : DragHandlePosition.Right;
                    break;
                case "summaries":
                    g.Source.AddTableSummaryRow(Totals(SummaryPosition.Top));
                    g.Source.AddTableSummaryRow(Totals(SummaryPosition.Bottom));
                    break;
            }
        }, width: 250);

        foreach (var (x, y) in new[] { (0f, 0f), (35f, 47f), (500f, 5000f) })
        {
            grid.Engine.Scroll.ScrollTo(x, y);
            grid.Draw();
            int cells = 0;
            foreach (var id in grid.Realized())
            {
                if (id.Role is not (KumikoSemanticRole.Cell or KumikoSemanticRole.ColumnHeader or KumikoSemanticRole.Button)) continue;
                var node = grid.Node(id);
                if (node.Bounds.Width < 1 || node.Bounds.Height < 1) continue;
                cells++;
                Assert.True(node.Bounds.Right <= 250.01f && node.Bounds.Bottom <= 300.01f, $"{node.Name ?? node.Value} at {node.Bounds}");
                var hit = Center(grid, node);
                Assert.True(grid.Tree.IdComparer.Equals(id, hit),
                    $"{layout} at {x},{y}: the center of {id} {node.Bounds} is {hit}");
            }
            Assert.True(cells > 8);
        }
    }

    private static KumikoSemanticId Center(SemanticGrid grid, in KumikoSemanticNode node) =>
        grid.Tree.HitTest(node.Bounds.X + node.Bounds.Width / 2, node.Bounds.Y + node.Bounds.Height / 2);

    [Fact]
    public void HitTest_OutsideTheGrid_IsEmpty_AndBelowTheRowsIsTheGrid()
    {
        var grid = new SemanticGrid(rows: 1);
        Assert.True(grid.Tree.HitTest(-1, 10).IsEmpty);
        Assert.True(grid.Tree.HitTest(10, 300).IsEmpty);
        Assert.Equal(KumikoSemanticRole.Grid, grid.Tree.HitTest(10, 250).Role);
    }

    // ── States ────────────────────────────────────────────────────

    [Fact]
    public void Header_TellsSortAndFilter()
    {
        var grid = new SemanticGrid(rows: 5);
        var header = grid.Header(0);
        Assert.True(grid.Node(header).States.HasFlag(KumikoSemanticStates.Sortable | KumikoSemanticStates.Filterable));
        grid.Source.SetSort(grid.Column("Name"), KumikoSortDirection.Descending);
        Assert.Equal(KumikoSortDirection.Descending, grid.Node(header).SortDirection);
        grid.Column("Name").AllowSorting = false;
        Assert.False(grid.Node(header).States.HasFlag(KumikoSemanticStates.Sortable));
    }

    [Theory]
    [InlineData(KumikoSelectionMode.None, false, false)]
    [InlineData(KumikoSelectionMode.Single, true, false)]
    [InlineData(KumikoSelectionMode.Extended, true, true)]
    public void Rows_AreSelectable_AsTheModeSays(KumikoSelectionMode mode, bool selectable, bool many)
    {
        var grid = new SemanticGrid(rows: 5, g => g.Engine.Selection.Mode = mode);
        var row = grid.Node(grid.At(1, -1));
        Assert.Equal(selectable, row.States.HasFlag(KumikoSemanticStates.Selectable));
        Assert.Equal(many, row.Actions.HasFlag(KumikoSemanticActions.AddToSelection));
        Assert.Equal(many, grid.Node(grid.Tree.Root).States.HasFlag(KumikoSemanticStates.MultiSelectable));
    }

    [Fact]
    public void GetSelection_ListsTheSelectedRowsInOrder_OffScreenOnesToo()
    {
        var grid = new SemanticGrid(100, g => g.Engine.Selection.Mode = KumikoSelectionMode.Extended);
        grid.Engine.Selection.SetSelectedItems([grid.People[90], grid.People[3], grid.People[40]]);

        var found = new List<KumikoSemanticId>();
        grid.Tree.GetSelection(grid.Tree.Root, 1000, found);
        Assert.Equal(["P03", "P40", "P90"], found.Select(id => grid.Tree.TryGetNode(id, out var node) ? ((SemanticGrid.Person)node.Id.Key!).Name : ""));

        found.Clear();
        grid.Tree.GetSelection(grid.Tree.Root, 2, found);
        Assert.Equal(2, found.Count);

        found.Clear();
        grid.Tree.GetSelection(grid.At(3, 0), 2, found);
        Assert.Empty(found);
    }

    [Fact]
    public void BooleanCells_SayTheirStateNotText()
    {
        var grid = new SemanticGrid(rows: 3);
        grid.People[2].Active = null;
        grid.Source.Refresh();
        grid.Draw();
        Assert.True(grid.Node(grid.At(0, 3)).States.HasFlag(KumikoSemanticStates.Checked));
        Assert.True(grid.Node(grid.At(1, 3)).States.HasFlag(KumikoSemanticStates.Unchecked));
        Assert.True(grid.Node(grid.At(2, 3)).States.HasFlag(KumikoSemanticStates.Indeterminate));
        Assert.Null(grid.Node(grid.At(0, 3)).Value);
    }

    [Fact]
    public void ReadOnlyAndEditable_FollowTheColumnAndTheGrid()
    {
        var grid = new SemanticGrid(rows: 1, g => g.Column("Age").IsReadOnly = true);
        Assert.True(grid.Node(grid.At(0, 0)).States.HasFlag(KumikoSemanticStates.Editable));
        Assert.True(grid.Node(grid.At(0, 1)).States.HasFlag(KumikoSemanticStates.ReadOnly));
        Assert.False(grid.Node(grid.At(0, 1)).Actions.HasFlag(KumikoSemanticActions.BeginEdit));
        grid.Engine.EditSession.IsReadOnly = true;
        Assert.True(grid.Node(grid.At(0, 0)).States.HasFlag(KumikoSemanticStates.ReadOnly));
        Assert.False(grid.Node(grid.At(0, 3)).Actions.HasFlag(KumikoSemanticActions.Toggle));
    }

    [Fact]
    public void ADisabledGrid_OffersNothing()
    {
        var grid = new SemanticGrid(rows: 2);
        grid.Engine.IsEnabled = false;
        foreach (var id in grid.Realized()) Assert.Equal(KumikoSemanticActions.None, grid.Node(id).Actions);
        Assert.True(grid.Node(grid.At(0, 0)).States.HasFlag(KumikoSemanticStates.Disabled));
        Assert.False(grid.Elements.Perform(grid.At(0, 0), KumikoSemanticActions.Activate, default));
    }

    private sealed class Stars : ICellRenderer
    {
        public void Render(IDrawingContext ctx, in CellRenderContext cell)
        {
        }

        public string? GetAccessibleText(object? value, KumikoColumn column) => value is 20 ? "two stars" : null;
    }

    [Fact]
    public void ACustomRenderer_MaySayWhatItDraws_AndProgressIsAPercentage()
    {
        var grid = new SemanticGrid(rows: 2, g =>
        {
            g.Column("Age").CustomCellRenderer = new Stars();
            g.AddColumn(new KumikoColumn
            {
                Header = "Done", PropertyName = "Age", Width = 50, ColumnType = KumikoColumnType.ProgressBar,
                ProgressMinimum = 0, ProgressMaximum = 40,
            });
        });
        Assert.Equal("two stars", grid.Node(grid.At(0, 1)).Value);
        Assert.Equal("21", grid.Node(grid.At(1, 1)).Value);
        Assert.Equal("50%", grid.Node(grid.At(0, 4)).Value);
    }

    private sealed class Spoken : IHeaderCellRenderer, IGroupHeaderRenderer, ISummaryCellRenderer
    {
        public void Render(IDrawingContext ctx, in HeaderCellRenderContext context)
        {
        }

        public void Render(IDrawingContext ctx, in GroupHeaderRenderContext context)
        {
        }

        public void Render(IDrawingContext ctx, in SummaryCellRenderContext cell)
        {
        }

        public string? GetAccessibleText(in HeaderCellRenderContext context) =>
            context.Column.Header == "Age" ? "Age, years" : null;

        public string? GetAccessibleText(in GroupHeaderRenderContext context) => $"{context.Group.DisplayText} office";

        public string? GetAccessibleText(in SummaryCellRenderContext context) => $"{context.Kind} {context.RawValue}";
    }

    [Fact]
    public void CustomHeaderGroupAndSummaryRenderers_SayTheirOwnText()
    {
        var grid = new SemanticGrid(rows: 2, g =>
        {
            var spoken = new Spoken();
            g.Engine.Renderer.HeaderCellRenderer = spoken;
            g.Engine.Renderer.GroupHeaderRenderer = spoken;
            g.Engine.Renderer.SummaryCellRenderer = spoken;
            g.Source.AddGroupDescription(ByCity());
            g.Source.AddTableSummaryRow(Totals(SummaryPosition.Top));
        });
        Assert.Equal("Name", grid.Node(grid.Header(0)).Name);
        Assert.Equal("Age, years", grid.Node(grid.Header(1)).Name);
        Assert.Equal("Oslo office", grid.Node(grid.At(0, -1)).Name);
        Assert.Equal("Table 41", grid.Node(grid.Tree.GetItem(grid.Tree.Root, 1, 1)).Value);
    }

    [Fact]
    public void HostNameAndDescription_ReplaceTheDefaults_AndAreReported()
    {
        var grid = new SemanticGrid(rows: 1).Listen();
        grid.Elements.Name = "Orders";
        grid.Elements.Description = "All open orders";
        var root = grid.Node(grid.Tree.Root);
        Assert.Equal(("Orders", "All open orders"), (root.Name, root.Description));
        Assert.Contains(grid.Frame(), c => c.Kind.HasFlag(KumikoSemanticsChangeKind.Name));
    }

    // ── Changes ───────────────────────────────────────────────────

    [Fact]
    public void AnArrowKey_MovesTheFocus_WithTheKeyboardAsOrigin()
    {
        var grid = new SemanticGrid(rows: 5).Listen();
        grid.Engine.Selection.SetCurrentCell(0, 0);
        Assert.Equal(KumikoChangeOrigin.Programmatic, Focus(grid.Frame()).Origin);

        grid.Engine.HandleKey(new KumikoKeyEventArgs { Key = KumikoKey.Down });
        var focus = Focus(grid.Frame());
        Assert.Equal(KumikoChangeOrigin.Keyboard, focus.Origin);
        Assert.True(grid.Tree.IdComparer.Equals(grid.At(1, 0), focus.Node));
        Assert.Empty(grid.Frame());

        static KumikoSemanticsChange Focus(List<KumikoSemanticsChange> changes) =>
            Assert.Single(changes, c => c.Kind.HasFlag(KumikoSemanticsChangeKind.Focus));
    }

    [Fact]
    public void ASort_ThatMovesTheCurrentRow_IsNoFocusChange()
    {
        var grid = new SemanticGrid(rows: 5).Listen();
        grid.Engine.Selection.SetCurrentCell(0, 0);
        grid.Frame();
        grid.Source.SetSort(grid.Column("Name"), KumikoSortDirection.Descending);
        var published = grid.Frame();
        Assert.DoesNotContain(published, c => c.Kind.HasFlag(KumikoSemanticsChangeKind.Focus));
        Assert.Contains(published, c => c.Kind.HasFlag(KumikoSemanticsChangeKind.Structure));
        Assert.Equal(4, grid.Engine.Selection.CurrentCell.Row);
    }

    [Fact]
    public void Scrolling_IsAViewportChange_WithStructureOnlyWhenOtherRowsShow()
    {
        var grid = new SemanticGrid(rows: 100).Listen();
        grid.Engine.Scroll.ScrollTo(0, 1);
        grid.Frame(); // the first scroll also shows the row below
        Thread.Sleep(120);
        grid.Engine.Scroll.ScrollTo(0, 2);
        var small = Assert.Single(grid.Frame());
        Assert.Equal((KumikoSemanticsChangeKind.Bounds, KumikoChangeOrigin.Viewport), (small.Kind, small.Origin));
        Thread.Sleep(120);
        grid.Engine.Scroll.ScrollTo(0, 900);
        Assert.True(Assert.Single(grid.Frame()).Kind.HasFlag(KumikoSemanticsChangeKind.Structure));
    }

    [Fact]
    public void Selection_IsReportedPerRow_AndForTheGridWhenManyChange()
    {
        var grid = new SemanticGrid(rows: 50, g => g.Engine.Selection.Mode = KumikoSelectionMode.Extended).Listen();
        grid.Engine.Selection.Select(grid.People[3]);
        var one = Assert.Single(grid.Frame(), c => c.Kind.HasFlag(KumikoSemanticsChangeKind.Selection));
        Assert.True(grid.Tree.IdComparer.Equals(grid.At(3, -1), one.Node));
        grid.Engine.Selection.SelectAll();
        var all = Assert.Single(grid.Frame(), c => c.Kind.HasFlag(KumikoSemanticsChangeKind.Selection));
        Assert.Equal(KumikoSemanticRole.Grid, all.Node.Role);
    }

    [Fact]
    public void Dispose_LeavesNoSubscription()
    {
        var grid = new SemanticGrid(rows: 5).Listen();
        grid.Tree.Dispose();
        grid.Source.SetSort(grid.Column("Name"), KumikoSortDirection.Descending);
        grid.Engine.Selection.SetCurrentCell(2, 0);
        Assert.Empty(grid.Frame());
        using var again = new KumikoSemanticTree(grid.Elements); // the source can be attached again
        Assert.True(again.TryGetNode(again.Root, out _));
    }
}
