using KumikoUI.Core.Editing;
using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.Input;
using KumikoUI.Core.Tests.TestHelpers;
using KumikoUI.Core.Tests.Tree;
using static KumikoUI.Core.Tests.Tree.TreeInput;

namespace KumikoUI.Core.Tests.Combined;

/// <summary>A hierarchy (#463) with the other features of the grid: each works over tree rows or is refused clearly.</summary>
public class TreeWithNewerFeaturesTests
{
    private static Node NodeAt(InputGrid g, int row) => (Node)g.Source.GetItem(row);

    // ── Refused: what would need rows without a hierarchy ──

    [Fact]
    public void Grouping_IsRefused_AndNothingOffersIt()
    {
        var g = Create(configure: g =>
        {
            g.Style.ShowGroupPanel = true;
            g.Source.ShowGroupedColumns = false;
            g.Input.IsColumnMenuEnabled = true;
        });
        Assert.Throws<InvalidOperationException>(() => g.Source.AddGroupDescription(new GroupDescription("Name")));
        Assert.Equal(0f, KumikoGridGeometry.Compute(g.Style, g.Source).GroupPanelHeight);
        Assert.All(g.Source.Columns, c => Assert.True(c.IsShown));
        g.Press(100, 10);
        g.Move(110, 2);
        g.Release(110, 2);
        Assert.Empty(g.Source.GroupDescriptions);
    }

    [Fact]
    public void PagingAndAVirtualSource_AreRefused()
    {
        var g = Create();
        Assert.ThrowsAny<Exception>(() => g.Source.Paging.PageSize = 2);
        Assert.ThrowsAny<Exception>(() => g.Source.VirtualSource = new Virtualization.FakeVirtualSource(10) { Item = i => new Node("v" + i) });
        Assert.Equal("0:a+ 1:a1+ 2:a11 2:a12 1:a2 0:b+ 1:b1 0:c", g.Rows());
    }

    [Fact]
    public void TheNewItemRow_IsNotShown()
    {
        var g = Create(configure: g => g.Source.NewRowPosition = KumikoNewRowPosition.Top);
        Assert.False(g.Source.IsNewRowShown);
        Assert.Equal(0f, KumikoGridGeometry.NewRowHeight(g.Style, g.Source, KumikoNewRowPosition.Top));
        Assert.False(g.Edit.BeginAddNew(g.Source));
    }

    [Fact]
    public void PinnedItems_KeepTheirPlaceInTheTree()
    {
        var g = Create();
        g.Source.Pin(NodeAt(g, 5), KumikoPinPosition.Top);
        g.Render();
        Assert.Equal((0, 0), (g.Source.FixedTopRowCount, g.Source.FixedBottomRowCount));
        Assert.Equal("0:a+ 1:a1+ 2:a11 2:a12 1:a2 0:b+ 1:b1 0:c", g.Rows());
    }

    [Fact]
    public void Rows_HaveNoDragHandles_AndAreNotReordered()
    {
        var g = Create(configure: g => { g.Style.ShowRowDragHandle = true; g.Style.AllowRowDragDrop = true; });
        g.Icons().Calls.Clear();
        g.RenderRecorded();
        Assert.DoesNotContain(g.Icons().Calls, c => c.Icon == KumikoIcon.DragHandle);
        Assert.Equal(KumikoReorderResult.NotSupportedSource, g.Source.ReorderRow(0, 5));
    }

    // ── Works over tree rows ──

    [Fact]
    public void AnEdit_IsUndone_AlsoOfAChildInACollapsedNode()
    {
        var g = Create();
        g.Edit.UndoStack.IsEnabled = true;
        var child = NodeAt(g, 2);
        g.Select(2, 0);
        g.Key(KumikoKey.F2);
        g.Type('x');
        g.Key(KumikoKey.Enter);
        string changed = child.Name;
        Assert.NotEqual("a11", changed);
        g.TapChevron(0);
        Assert.True(g.Edit.UndoStack.Undo());
        Assert.Equal("a11", child.Name);
        Assert.True(g.Edit.UndoStack.Redo());
        Assert.Equal(changed, child.Name);
    }

    [Fact]
    public void TheFilterRow_KeepsTheAncestorsOfAMatch()
    {
        var g = Create(configure: g => { g.Style.ShowFilterRow = true; g.Style.FilterPanelVisibility = KumikoFilterPanelVisibility.WhenFiltered; });
        g.Source.SetColumnFilter(g.Source.Columns[0], new FilterDescription(g.Source.Columns[0]) { SelectedValues = new HashSet<string> { "a12" } });
        g.Render();
        Assert.Equal("0:a+? 1:a1+? 2:a12", g.Rows());
        Assert.True(KumikoGridGeometry.FilterPanelHeight(g.Style, g.Source) > 0);
        g.Tap(g.ChevronX(1), g.RowY(1) + g.Style.FilterRowHeight);
        Assert.Equal("0:a+? 1:a1-?", g.Rows());
    }

    [Fact]
    public void RowDetails_FollowTheirNode_ThroughCollapseAndExpand()
    {
        var g = Create(configure: g => g.Source.RowDetails.Renderer = new KumikoFieldListRowDetails());
        var child = NodeAt(g, 2);
        g.Source.RowDetails.SetExpanded(child, true);
        g.Render();
        float open = g.Source.RowLayout.GetRowHeight(2, g.Style);
        Assert.True(open > g.Style.RowHeight);
        g.TapChevron(0);
        Assert.Equal("0:a- 0:b+ 1:b1 0:c", g.Rows());
        g.Render();
        for (int row = 0; row < g.Source.RowCount; row++) Assert.Equal(g.Style.RowHeight, g.Source.RowLayout.GetRowHeight(row, g.Style));
        g.TapChevron(0);
        g.Render();
        Assert.Equal(open, g.Source.RowLayout.GetRowHeight(2, g.Style));
        Assert.Equal(g.Style.RowHeight, g.Source.RowLayout.GetRowHeight(3, g.Style));
    }

    [Fact]
    public void ASetRowHeight_FollowsItsNode()
    {
        var g = Create();
        g.Source.SetRowHeight(NodeAt(g, 5), 70);
        g.Render();
        Assert.Equal(70f, g.Source.RowLayout.GetRowHeight(5, g.Style));
        g.TapChevron(0);
        g.Render();
        Assert.Equal(70f, g.Source.RowLayout.GetRowHeight(1, g.Style));
    }

    [Fact]
    public void FreezingTheTreeColumn_FromTheMenu_KeepsTheChevrons()
    {
        var g = Create(configure: g => { g.Input.IsColumnMenuEnabled = true; g.Input.AllowColumnFreezing = true; });
        g.Source.SetColumnFreezeMode(g.Source.Columns[0], ColumnFreezeMode.Left);
        g.Render();
        g.TapChevron(0);
        Assert.Equal("0:a- 0:b+ 1:b1 0:c", g.Rows());
    }

    [Fact]
    public void ACellRange_FollowsItsNodes_WhenAnotherNodeCollapses()
    {
        var g = Create(configure: g => g.Selection.Unit = KumikoSelectionUnit.Cell);
        g.Selection.SetSelectedRanges(new[] { new KumikoCellRange(5, 6, 0, 1) });
        g.TapChevron(0);
        g.Render();
        Assert.Equal("0:a- 0:b+ 1:b1 0:c", g.Rows());
    }

    [Fact]
    public void HeaderBandsAndZoom_KeepTheChevronUnderThePointer()
    {
        var g = Create(configure: g =>
        {
            g.Source.SetColumnBands([new KumikoColumnBand { Key = "b", Header = "Band" }]);
            foreach (var c in g.Source.Columns) c.BandKey = "b";
        });
        g.Render();
        float top = KumikoGridGeometry.Compute(g.Style, g.Source).ViewportDataAreaTop;
        Assert.True(top > g.Style.HeaderHeight);
        g.Tap(g.ChevronX(0), top + g.Style.RowHeight / 2);
        Assert.Equal("0:a- 0:b+ 1:b1 0:c", g.Rows());
    }
}
