using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Editing;
using KumikoUI.Core.Hierarchy;
using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.Accessibility;
using KumikoUI.Core.Tests.Tree;
using KumikoUI.Core.Tests.Virtualization;

namespace KumikoUI.Core.Tests.Combined;

/// <summary>
/// The accessibility tree (#456) over the features made beside it: bands above and below the rows, zoom, pinned rows, cell
/// ranges, read-only cells, hierarchies, virtual rows, links and the keyboard focus in the headers.
/// </summary>
public class AccessibilityOfNewerPartsTests
{
    private const string Band = "b";

    /// <summary>Every band there is, with pinned and frozen rows, sticky groups and open details.</summary>
    internal static SemanticGrid WithEverything(float zoom, bool grouped = true, KumikoNewRowPosition newRow = KumikoNewRowPosition.Top,
        bool pinnedSummary = true, float scrollY = 0, float textScale = 1) => new(40, g =>
    {
        g.Source.SetColumnBands([new KumikoColumnBand { Key = Band, Header = "Band" }]);
        g.Source.Columns[0].BandKey = g.Source.Columns[1].BandKey = Band;
        g.Source.Columns[0].FreezeMode = ColumnFreezeMode.Left;
        var style = g.Engine.Style;
        style.ShowGroupPanel = style.ShowFilterRow = true;
        style.FilterPanelVisibility = KumikoFilterPanelVisibility.Always;
        style.PinBottomSummaryRows = pinnedSummary;
        g.Source.NewRowPosition = newRow;
        g.Source.AddTableSummaryRow(new TableSummaryRow
        {
            Position = SummaryPosition.Top, Columns = { new SummaryColumnDescription { PropertyName = "Age", SummaryType = SummaryType.Sum } },
        });
        g.Source.AddTableSummaryRow(new TableSummaryRow
        {
            Position = SummaryPosition.Bottom, Columns = { new SummaryColumnDescription { PropertyName = "Age", SummaryType = SummaryType.Max } },
        });
        g.Source.Pin(g.People[3], KumikoPinPosition.Top);
        g.Source.Pin(g.People[5], KumikoPinPosition.Bottom);
        g.Source.RowDetails.Renderer = new KumikoFieldListRowDetails();
        g.Source.RowDetails.SetExpanded(g.People[0], true);
        g.Source.Paging.PageSize = 25;
        if (grouped) g.Source.AddGroupDescription(new GroupDescription("City"));
        if (textScale != 1) g.Engine.SetTextScale(textScale, 1);
        g.Engine.InputController.ZoomFactor = zoom;
        g.Engine.Scroll.OffsetY = scrollY;
    }, width: 600 * zoom, height: 760 * zoom);

    [Theory]
    [InlineData(1f, true, KumikoNewRowPosition.Top, true, 0)]
    [InlineData(2f, true, KumikoNewRowPosition.Top, true, 0)]
    [InlineData(2f, true, KumikoNewRowPosition.Top, true, 170)]
    [InlineData(1f, false, KumikoNewRowPosition.Bottom, false, 5000)]
    [InlineData(2f, false, KumikoNewRowPosition.Bottom, false, 5000)]
    [InlineData(0.5f, true, KumikoNewRowPosition.Top, false, 100)]
    [InlineData(2f, false, KumikoNewRowPosition.Top, true, 100, 1.5f)]
    [InlineData(1f, true, KumikoNewRowPosition.Bottom, false, 5000, 1.3f)]
    public void EveryElement_IsWhereItsPointIs(float zoom, bool grouped, KumikoNewRowPosition newRow, bool pinnedSummary, float scrollY,
        float textScale = 1)
    {
        var g = WithEverything(zoom, grouped, newRow, pinnedSummary, scrollY, textScale);
        g.Draw();
        var realized = g.Realized();
        Assert.Equal(realized.Count, realized.Distinct().Count());
        var surface = new KumikoRect(0, 0, g.Width + 0.01f, g.Height + 0.01f);
        int checkedOnes = 0;
        foreach (var id in realized)
        {
            var node = g.Node(id);
            if ((node.States & KumikoSemanticStates.Offscreen) != 0 || node.Bounds.Height <= 0) continue;
            Assert.True(surface.Contains(node.Bounds.X, node.Bounds.Y) && node.Bounds.Right <= surface.Right && node.Bounds.Bottom <= surface.Bottom,
                $"{node.Role} {node.Name ?? node.Value} at {node.Bounds}");
            if (g.Children(id).Count > 0 || node.Role is KumikoSemanticRole.Row) continue;
            var hit = g.Tree.HitTest(node.Bounds.X + node.Bounds.Width / 2, node.Bounds.Y + node.Bounds.Height / 2);
            if (node.Role == KumikoSemanticRole.Text && hit.Role == KumikoSemanticRole.Toolbar) continue; // a label of the pager
            Assert.True(id == hit, $"{node.Role} {node.Name ?? node.Value} at {node.Bounds} is {hit}");
            checkedOnes++;
        }
        Assert.True(checkedOnes >= 30, $"{checkedOnes} elements");
    }

    [Theory]
    [InlineData(1f, 1f)]
    [InlineData(2f, 1f)]
    [InlineData(2f, 1.5f)]
    public void TheCells_AreWhereTheFrameDrawsThem(float zoom, float textScale)
    {
        var g = WithEverything(zoom, grouped: false, textScale: textScale);
        var frame = new TestHelpers.RecordingDrawingContext();
        g.Engine.Render(frame, g.Width, g.Height);
        int compared = 0;
        for (int row = 0; row < 4; row++)
        {
            var node = g.Node(g.Tree.GetItem(g.Tree.Root, row + 2, 0));
            if ((node.States & KumikoSemanticStates.Offscreen) != 0) break;
            var drawn = frame.SingleText(node.Value!).Rect;
            float y = (drawn.Y + drawn.Height / 2) * zoom;
            Assert.InRange(y, node.Bounds.Y, node.Bounds.Bottom);
            Assert.Equal(30 * zoom * textScale, node.Bounds.Height, 1); // without the open details
            compared++;
        }
        Assert.InRange(compared, 2, 4);
    }

    [Fact]
    public void TheBands_AreElements_InTheirOrder()
    {
        var g = WithEverything(1f);
        var children = g.Children(g.Tree.Root);
        var kinds = children.Select(id => g.Node(id)).Select(n => n.Role == KumikoSemanticRole.Row ? "row" : n.Role.ToString()).Distinct();
        Assert.Equal(["Toolbar", "HeaderRow", "Group", "row"], kinds);
        Assert.Equal(["Filter", "Pagination"], children.TakeLast(2).Select(id => g.Node(id).Name));
        int newRow = children.FindIndex(id => g.Node(id).Name == "New row");
        Assert.Equal(4, newRow); // group panel, headers, filter row, top summary
    }

    // ── Filter row and panel ──

    [Fact]
    public void TheFilterRow_ReadsAndSetsFilters()
    {
        var g = new SemanticGrid(configure: g =>
        {
            g.Engine.Style.ShowFilterRow = true;
            g.Engine.Style.FilterPanelVisibility = KumikoFilterPanelVisibility.WhenFiltered;
            g.Engine.InputController.FilterRowDelay = TimeSpan.Zero;
        });
        var row = g.Children(g.Tree.Root)[1];
        var cells = g.Children(row);
        Assert.Equal(["Name", "Age", "City", "Active"], cells.Select(c => g.Node(c).Name));
        Assert.Equal(KumikoSemanticRole.CheckBox, g.Node(cells[3]).Role);

        Assert.True(g.Do(cells[0], KumikoSemanticActions.SetValue, "P01"));
        Assert.Equal(1, g.Source.RowCount);
        Assert.Equal("P01", g.Node(cells[0]).Value);
        Assert.Equal(cells[0], g.Tree.Focused);
        g.Draw();

        var panel = g.Children(g.Tree.Root)[^1];
        var parts = g.Children(panel);
        Assert.Contains("P01", g.Node(parts[0]).Name);
        Assert.True(g.Do(parts[1], KumikoSemanticActions.Activate));
        Assert.Equal(20, g.Source.RowCount);
        Assert.False(g.Tree.TryGetNode(panel, out _));
        Assert.False(g.Do(cells[1], KumikoSemanticActions.SetValue, "abc"));
        Assert.NotEqual(KumikoSemanticStates.None, g.Node(cells[1]).States & KumikoSemanticStates.Invalid);
    }

    // ── New-item row ──

    [Fact]
    public void TheNewItemRow_StartsFillsAndAddsAnItem()
    {
        var g = new SemanticGrid(3, g =>
        {
            g.Source.SetItems(new System.Collections.ObjectModel.ObservableCollection<SemanticGrid.Person>(g.People));
            g.Source.NewRowPosition = KumikoNewRowPosition.Top;
        }).Listen();
        var row = g.Children(g.Tree.Root)[1];
        var start = Assert.Single(g.Children(row));
        Assert.Equal((KumikoSemanticRole.Button, "Tap here to add a new row"), (g.Node(start).Role, g.Node(start).Name));
        Assert.True(g.Do(start, KumikoSemanticActions.Activate));
        Assert.NotEmpty(g.Frame());
        Assert.False(g.Tree.TryGetNode(start, out _));

        var cells = g.Children(row);
        Assert.Equal(4, cells.Count);
        var editor = Assert.Single(g.Children(cells[0]));
        Assert.Equal(KumikoSemanticRole.TextBox, g.Node(editor).Role);
        Assert.Equal(editor, g.Tree.Focused);
        Assert.True(g.Do(editor, KumikoSemanticActions.SetValue, "New"));
        Assert.Equal("New", g.Node(cells[0]).Value);
        Assert.True(g.Do(cells[2], KumikoSemanticActions.SetValue, "Bergen"));
        Assert.True(g.Do(row, KumikoSemanticActions.CommitEdit));
        Assert.Equal(4, g.Source.RowCount);
        var added = (SemanticGrid.Person)g.Source.GetItem(3);
        Assert.Equal(("New", "Bergen"), (added.Name, added.City));
    }

    // ── Cells ──

    [Fact]
    public void CellRanges_AreReportedCellByCell()
    {
        var g = new SemanticGrid(configure: g => g.Engine.Selection.Unit = KumikoSelectionUnit.Cell).Listen();
        g.Engine.Selection.CurrentCell = new CellPosition(1, 1);
        g.Engine.Selection.SetSelectedRanges([new KumikoCellRange(1, 2, 1, 2)]);
        Assert.Contains(g.Frame(), c => (c.Kind & KumikoSemanticsChangeKind.Selection) != 0);
        Assert.NotEqual(KumikoSemanticStates.None, g.Node(g.At(2, 2)).States & KumikoSemanticStates.Selected);
        Assert.Equal(KumikoSemanticStates.None, g.Node(g.At(2, 0)).States & KumikoSemanticStates.Selected);
        var selected = new List<KumikoSemanticId>();
        g.Tree.GetSelection(g.Tree.Root, 10, selected);
        Assert.Equal([g.At(1, 1), g.At(1, 2), g.At(2, 1), g.At(2, 2)], selected);
        Assert.True(g.Tree.TryGetCollection(g.Tree.Root, out var info));
        Assert.Equal(4, info.SelectedCount);
    }

    [Fact]
    public void ACellTheResolverLocks_IsReadOnly()
    {
        var g = new SemanticGrid(configure: g =>
            g.Engine.EditSession.CellReadOnlyResolver = (item, column) => ((SemanticGrid.Person)item).Name == "P01" && column.PropertyName is "Age" or "Active");
        Assert.NotEqual(KumikoSemanticStates.None, g.Node(g.At(1, 1)).States & KumikoSemanticStates.ReadOnly);
        Assert.NotEqual(KumikoSemanticStates.None, g.Node(g.At(1, 3)).States & KumikoSemanticStates.ReadOnly);
        Assert.NotEqual(KumikoSemanticStates.None, g.Node(g.At(2, 1)).States & KumikoSemanticStates.Editable);
        Assert.False(g.Do(g.At(1, 1), KumikoSemanticActions.SetValue, "5"));
    }

    private sealed class Launcher : IKumikoUriLauncher
    {
        public readonly List<Uri> Opened = [];
        public Task<bool> LaunchAsync(Uri uri) { Opened.Add(uri); return Task.FromResult(true); }
    }

    [Fact]
    public void AHyperlink_IsALink_ThatOpens()
    {
        var launcher = new Launcher();
        var g = new SemanticGrid(configure: g =>
        {
            g.People[0].City = "https://example.com/a";
            g.Column("City").ColumnType = KumikoColumnType.Hyperlink;
            g.Engine.InputController.UriLauncher = launcher;
        });
        var link = Assert.Single(g.Children(g.At(0, 2)));
        Assert.Equal((KumikoSemanticRole.Link, "https://example.com/a"), (g.Node(link).Role, g.Node(link).Name));
        Assert.True(g.Do(link, KumikoSemanticActions.Activate));
        Assert.Equal("https://example.com/a", Assert.Single(launcher.Opened).ToString());
    }

    private sealed class Series { public double[] Values { get; set; } = [1, 5, 3]; }

    [Fact]
    public void ASparkline_IsReadAsItsText()
    {
        var g = new SemanticGrid(configure: g =>
        {
            g.Source.SetColumns([new KumikoColumn { Header = "Trend", PropertyName = "Values", ColumnType = KumikoColumnType.Sparkline, Width = 100 }]);
            g.Source.SetItems(new[] { new Series() });
        });
        string text = g.Node(g.At(0, 0)).Value!;
        Assert.Equal(g.Source.GetCellDisplayText(0, g.Source.Columns[0]), text);
        Assert.Contains("5", text);
    }

    // ── Headers, pager ──

    [Fact]
    public void TheFocusedHeader_IsTheFocusedElement()
    {
        var g = new SemanticGrid(configure: g => g.Engine.InputController.AllowHeaderKeyboardNavigation = true).Listen();
        Assert.True(g.Do(g.Header(1), KumikoSemanticActions.Focus));
        Assert.Contains(g.Frame(), c => (c.Kind & KumikoSemanticsChangeKind.Focus) != 0 && c.Node == g.Header(1));
        Assert.Equal(g.Header(1), g.Tree.Focused);
        Assert.NotEqual(KumikoSemanticStates.None, g.Node(g.Header(1)).States & KumikoSemanticStates.Current);
    }

    [Fact]
    public void SortingAHeader_Sorts_AlsoWhenATapSelectsTheColumn()
    {
        var g = new SemanticGrid(configure: g =>
        {
            g.Engine.Selection.Unit = KumikoSelectionUnit.Cell;
            g.Engine.Selection.HeaderClickAction = KumikoHeaderClickAction.SelectColumn;
        });
        Assert.True(g.Do(g.Header(1), KumikoSemanticActions.Activate));
        Assert.Equal(KumikoSortDirection.None, g.Source.Columns[1].SortDirection);
        Assert.True(g.Engine.Selection.IsCellSelected(7, 1));
        Assert.True(g.Do(g.Header(1), KumikoSemanticActions.Sort));
        Assert.Equal(KumikoSortDirection.Ascending, g.Source.Columns[1].SortDirection);
    }

    [Fact]
    public void ThePagersButtons_ChangeThePage()
    {
        var g = new SemanticGrid(configure: g => g.Source.Paging.PageSize = 5, width: 800);
        var pager = g.Children(g.Tree.Root)[^1];
        var buttons = g.Children(pager).Select(id => (Id: id, Node: g.Node(id))).Where(b => b.Node.Role == KumikoSemanticRole.Button).ToList();
        Assert.Contains("Next page", buttons.Select(b => b.Node.Name));
        Assert.NotEqual(KumikoSemanticStates.None, buttons.Single(b => b.Node.Name == "First page").Node.States & KumikoSemanticStates.Disabled);
        Assert.True(g.Do(buttons.Single(b => b.Node.Name == "Next page").Id, KumikoSemanticActions.Activate));
        Assert.Equal(1, g.Source.Paging.PageIndex);
        Assert.Equal("P05", g.Node(g.At(0, 0)).Value);
    }

    // ── Hierarchies ──

    [Fact]
    public void TreeRows_ReportTheirPlace_AndExpand()
    {
        var g = new SemanticGrid(configure: g =>
        {
            g.Source.SetColumns([new KumikoColumn { Header = "Name", PropertyName = "Name", Width = 200 }]);
            g.Source.TreeExpandedByDefault = true;
            g.Source.HierarchyBinding = KumikoHierarchyBinding.FromChildrenProperty("Children");
            g.Source.SetItems(TreeTestSource.Roots());
        }).Listen();
        Assert.Equal(KumikoSemanticRole.TreeGrid, g.Node(g.Tree.Root).Role);
        var places = Enumerable.Range(0, 8).Select(r => g.Node(g.At(r, -1))).Select(n => $"{n.Name} {n.Level} {n.PositionInSet}/{n.SetSize}");
        Assert.Equal(["a 1 1/3", "a1 2 1/2", "a11 3 1/2", "a12 3 2/2", "a2 2 2/2", "b 1 2/3", "b1 2 1/1", "c 1 3/3"], places);

        var row = g.At(0, -1);
        Assert.NotEqual(KumikoSemanticStates.None, g.Node(row).States & KumikoSemanticStates.Expanded);
        Assert.Equal(KumikoSemanticStates.None, g.Node(g.At(7, -1)).States & (KumikoSemanticStates.Expanded | KumikoSemanticStates.Collapsed));
        Assert.True(g.Do(g.At(0, 0), KumikoSemanticActions.Collapse));
        Assert.Contains(g.Frame(), c => c.Node == row && (c.Kind & KumikoSemanticsChangeKind.State) != 0);
        Assert.NotEqual(KumikoSemanticStates.None, g.Node(row).States & KumikoSemanticStates.Collapsed);
        Assert.Equal(4, g.Source.RowCount);
    }

    // ── Virtual rows ──

    [Fact]
    public void VirtualRows_AreCounted_AndReadWithoutLoadingThem()
    {
        SynchronizationContext.SetSynchronizationContext(null);
        var rows = new FakeVirtualSource(1_000_000) { Item = i => new SemanticGrid.Person { Name = "V" + i } };
        var g = new SemanticGrid(configure: g => g.Source.VirtualSource = rows);
        g.Draw();
        int asked = rows.Ranges.Count;
        Assert.True(g.Tree.TryGetCollection(g.Tree.Root, out var info));
        Assert.Equal(1_000_001, info.RowCount);
        Assert.Equal("V0", g.Node(g.At(0, -1)).Name);

        var far = g.At(700_000, -1);
        Assert.Equal("Loading", g.Node(far).Name);
        Assert.NotEqual(KumikoSemanticStates.None, g.Node(far).States & KumikoSemanticStates.Busy);
        Assert.Equal("Loading", g.Node(g.At(700_000, 1)).Value);
        _ = g.Dump();
        Assert.Equal(asked, rows.Ranges.Count);
    }
}
