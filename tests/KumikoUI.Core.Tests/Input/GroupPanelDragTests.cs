using KumikoUI.Core.Components;
using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Input;

/// <summary>The always-visible grouping panel, and grouping by dragging headers and chips (#347).</summary>
public class GroupPanelDragTests
{
    private const float PanelY = 20, HeaderY = 60;

    private static InputGrid NewGrid(params string[] groups) => NewGrid(null, groups);

    private static InputGrid NewGrid(Action<InputGrid>? configure, params string[] groups)
    {
        var grid = new InputGrid(viewportWidth: 600, configure: g =>
        {
            g.Style.ShowGroupPanel = true;
            foreach (string name in groups) g.Source.AddGroupDescription(new GroupDescription(name));
            configure?.Invoke(g);
        });
        grid.Render();
        return grid;
    }

    private static string[] Groups(InputGrid grid) => grid.Source.GroupDescriptions.Select(g => g.PropertyName).ToArray();

    private static KumikoUI.Core.Rendering.KumikoRect Chip(InputGrid grid, int level) =>
        grid.Input.HitTester.RenderedRegions!.Chips[level].Bounds;

    /// <summary>Drags from one point to another and lets go there (or cancels).</summary>
    private static void Drag(InputGrid grid, float x, float y, float toX, float toY, bool release = true,
        KumikoPointerDeviceType device = KumikoPointerDeviceType.Mouse)
    {
        grid.Pointer(InputAction.Pressed, x, y, deviceType: device);
        if (device == KumikoPointerDeviceType.Touch) grid.Pointer(InputAction.LongPress, x, y, deviceType: device);
        grid.Pointer(InputAction.Moved, x + (toX - x) / 2, y + (toY - y) / 2, deviceType: device);
        grid.Pointer(InputAction.Moved, toX, toY, deviceType: device);
        grid.Render();
        if (release) grid.Pointer(InputAction.Released, toX, toY, deviceType: device);
    }

    [Fact]
    public void Off_ThePanelIsShownOnlyWhileGrouped_AsBefore()
    {
        var grid = new InputGrid(viewportWidth: 600);
        Assert.Equal(0, KumikoGridGeometry.Compute(grid.Style, grid.Source).GroupPanelHeight);
        Assert.DoesNotContain(grid.RenderRecorded().Texts, t => t.Text == grid.Source.Strings.GroupPanelHint);
        grid.Source.AddGroupDescription(new GroupDescription("City"));
        Assert.Equal(40, KumikoGridGeometry.Compute(grid.Style, grid.Source).GroupPanelHeight);
    }

    [Fact]
    public void Off_AHeaderDraggedUp_AndAChipDraggedOut_ChangeNoGrouping()
    {
        var grid = NewGrid(g => g.Style.ShowGroupPanel = false, "City", "Dept");
        Drag(grid, 40, HeaderY, 300, PanelY);
        var chip = Chip(grid, 0);
        Drag(grid, chip.X + 8, PanelY, chip.X + 8, 200);
        Assert.Equal(["City", "Dept"], Groups(grid));
    }

    [Fact]
    public void Empty_ItIsShownWithAHint_AndTheGridMovesDown()
    {
        var grid = NewGrid();
        var frame = grid.RenderRecorded();
        Assert.Single(frame.Texts, t => t.Text == grid.Source.Strings.GroupPanelHint);
        Assert.Equal(40, KumikoGridGeometry.Compute(grid.Style, grid.Source).GroupPanelHeight);
        Assert.Equal(HitRegion.EmptyArea, grid.Hit(300, PanelY).Region);
        Assert.Equal(HitRegion.HeaderCell, grid.Hit(40, HeaderY).Region);
        Assert.Equal((HitRegion.Cell, 0), (grid.Hit(40, 90).Region, grid.Hit(40, 90).RowIndex));
    }

    [Fact]
    public void Empty_WithoutDragging_ItHasNoHint()
    {
        var grid = NewGrid(g => g.Input.AllowGroupingByDrag = false);
        Assert.DoesNotContain(grid.RenderRecorded().Texts, t => t.Text == grid.Source.Strings.GroupPanelHint);
        Drag(grid, 40, HeaderY, 300, PanelY);
        Assert.Empty(Groups(grid));
    }

    [Theory]
    [InlineData(KumikoPointerDeviceType.Mouse)]
    [InlineData(KumikoPointerDeviceType.Pen)]
    [InlineData(KumikoPointerDeviceType.Touch)]
    public void DroppingAHeader_GroupsByItsColumn(KumikoPointerDeviceType device)
    {
        var grid = NewGrid();
        int reordered = 0;
        grid.Input.ColumnReordered += (_, _) => reordered++;
        Drag(grid, 40, HeaderY, 300, PanelY, device: device);
        Assert.Equal(["Name"], Groups(grid));
        Assert.Equal(0, reordered);
        Assert.Equal(-1, grid.Input.DragColumnIndex);
        Assert.Equal(-1, grid.Input.GroupDropSlot);
    }

    [Fact]
    public void AFingerMovingUpFromAHeader_WithoutALongPress_DoesNotGroup()
    {
        var grid = NewGrid();
        grid.Pointer(InputAction.Pressed, 40, HeaderY, deviceType: KumikoPointerDeviceType.Touch);
        grid.Pointer(InputAction.Moved, 42, HeaderY - 20, deviceType: KumikoPointerDeviceType.Touch);
        grid.Pointer(InputAction.Moved, 42, PanelY, deviceType: KumikoPointerDeviceType.Touch);
        grid.Pointer(InputAction.Released, 42, PanelY, deviceType: KumikoPointerDeviceType.Touch);
        Assert.Empty(Groups(grid));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void DroppingAHeaderBetweenChips_InsertsTheLevelThere(int slot)
    {
        var grid = NewGrid("City", "Dept");
        float x = slot < 2 ? Chip(grid, slot).X + 4 : Chip(grid, 1).Right + 20;
        Drag(grid, 40, HeaderY, x, PanelY);
        var expected = new List<string> { "City", "Dept" };
        expected.Insert(slot, "Name");
        Assert.Equal(expected, Groups(grid));
    }

    [Fact]
    public void DroppingTheHeaderOfAGroupedColumn_MovesItsLevel_AndKeepsTheDescription()
    {
        var grid = NewGrid("City", "Dept");
        var dept = grid.Source.GroupDescriptions[1];
        float deptX = 120 + 80 + 100 + 30;
        Drag(grid, deptX, HeaderY, Chip(grid, 0).X + 4, PanelY);
        Assert.Equal(["Dept", "City"], Groups(grid));
        Assert.Same(dept, grid.Source.GroupDescriptions[0]);
    }

    [Fact]
    public void AColumnThatDoesNotAllowGrouping_IsRefused()
    {
        var grid = NewGrid(g => g.Name.AllowGrouping = false);
        Drag(grid, 40, HeaderY, 300, PanelY);
        Assert.Empty(Groups(grid));
    }

    [Fact]
    public void AColumnWithoutAProperty_IsRefused()
    {
        var grid = NewGrid(g => g.Name.PropertyName = "");
        Drag(grid, 40, HeaderY, 300, PanelY);
        Assert.Empty(Groups(grid));
    }

    [Fact]
    public void AColumnThatCannotBeReordered_CanBeGroupedBy_ButNotMoved()
    {
        var grid = NewGrid(g => g.Name.AllowReorder = false);
        int reordered = 0;
        grid.Input.ColumnReordered += (_, _) => reordered++;
        Drag(grid, 40, HeaderY, 260, HeaderY);
        Assert.Equal(0, reordered);
        Drag(grid, 40, HeaderY, 300, PanelY);
        Assert.Equal(["Name"], Groups(grid));
    }

    [Fact]
    public void AHeaderDroppedOnTheHeaderRow_StillReorders()
    {
        var grid = NewGrid();
        int reordered = 0;
        grid.Input.ColumnReordered += (_, _) => reordered++;
        Drag(grid, 40, HeaderY, 260, HeaderY);
        Assert.Equal(1, reordered);
        Assert.Empty(Groups(grid));
    }

    [Fact]
    public void GroupingDrop_SaysWhatAndWhere_AndCanCancel()
    {
        var grid = NewGrid("City");
        KumikoGroupDroppingEventArgs? args = null;
        grid.Input.GroupDropping += (_, e) => (args = e).Cancel = true;
        Drag(grid, 40, HeaderY, 560, PanelY);
        Assert.NotNull(args);
        Assert.Same(grid.Name, args.Column);
        Assert.Equal("Name", args.Group.PropertyName);
        Assert.Equal(1, args.InsertIndex);
        Assert.Equal(["City"], Groups(grid));
    }

    [Fact]
    public void AGroupingDropHandler_CanCompleteTheLevel()
    {
        var grid = NewGrid();
        grid.Input.GroupDropping += (_, e) => e.Group.KeySelector = v => (v as string)?[..1];
        Drag(grid, 40, HeaderY, 300, PanelY);
        Assert.NotNull(grid.Source.GroupDescriptions[0].KeySelector);
    }

    [Fact]
    public void AGroupingDropHandler_ThatGroupsItself_DoesNotGetTheLevelTwice()
    {
        var grid = NewGrid("City");
        grid.Input.GroupDropping += (_, _) => grid.Source.SetGroupDescriptions([new GroupDescription("Name")]);
        Drag(grid, 40, HeaderY, 560, PanelY);
        Assert.Equal(["Name"], Groups(grid));
    }

    [Fact]
    public void DraggingAChip_MovesItsLevel()
    {
        var grid = NewGrid("City", "Dept");
        var first = Chip(grid, 0);
        Drag(grid, first.X + 8, PanelY, Chip(grid, 1).Right + 5, PanelY);
        Assert.Equal(["Dept", "City"], Groups(grid));
    }

    [Fact]
    public void DroppingAChipWhereItWas_ChangesNothing()
    {
        var grid = NewGrid("City", "Dept");
        int changes = 0;
        grid.Source.GroupDescriptionsChanged += (_, _) => changes++;
        var first = Chip(grid, 0);
        Drag(grid, first.X + 8, PanelY, first.X + 30, PanelY);
        Assert.Equal(["City", "Dept"], Groups(grid));
        Assert.Equal(KumikoSortDirection.Ascending, grid.Source.GroupDescriptions[0].GroupSortDirection);
        Assert.Equal(0, changes);
    }

    [Theory]
    [InlineData(KumikoPointerDeviceType.Mouse)]
    [InlineData(KumikoPointerDeviceType.Touch)]
    public void DraggingAChipOutOfThePanel_RemovesItsLevel(KumikoPointerDeviceType device)
    {
        var grid = NewGrid("City", "Dept");
        var first = Chip(grid, 0);
        grid.Pointer(InputAction.Pressed, first.X + 8, PanelY, deviceType: device);
        grid.Pointer(InputAction.Moved, first.X + 10, 80, deviceType: device);
        grid.Pointer(InputAction.Moved, first.X + 10, 140, deviceType: device);
        Assert.NotNull(grid.Input.DragChip);
        grid.Pointer(InputAction.Released, first.X + 10, 140, deviceType: device);
        Assert.Equal(["Dept"], Groups(grid));
        Assert.Null(grid.Input.DragChip);
    }

    [Fact]
    public void ACanceledChipDrag_AndACanceledHeaderDrag_ChangeNothing()
    {
        var grid = NewGrid("City", "Dept");
        var first = Chip(grid, 0);
        Drag(grid, first.X + 8, PanelY, first.X + 8, 160, release: false);
        grid.Pointer(InputAction.Cancelled, 0, 0);
        Drag(grid, 40, HeaderY, 560, PanelY, release: false);
        grid.Pointer(InputAction.Cancelled, 0, 0);
        Assert.Equal(["City", "Dept"], Groups(grid));
        Assert.Null(grid.Input.DragChip);
        Assert.Equal(-1, grid.Input.GroupDropSlot);
    }

    [Fact]
    public void AChipWhoseLevelWentAwayDuringTheDrag_IsDroppedQuietly()
    {
        var grid = NewGrid("City", "Dept");
        var first = Chip(grid, 0);
        Drag(grid, first.X + 8, PanelY, first.X + 8, 160, release: false);
        grid.Source.ClearGroupDescriptions();
        grid.Render();
        grid.Release(first.X + 8, 160);
        Assert.Empty(Groups(grid));
    }

    [Fact]
    public void TappingAChip_StillReversesItsSort()
    {
        var grid = NewGrid("City");
        grid.Tap(Chip(grid, 0).X + 8, PanelY);
        Assert.Equal(KumikoSortDirection.Descending, grid.Source.GroupDescriptions[0].GroupSortDirection);
    }

    [Fact]
    public void ADragOverThePanel_DrawsTheColumnAndAMarker_InsteadOfTheHeaderGhost()
    {
        var grid = NewGrid("City");
        int names = grid.RenderRecorded().Texts.Count(t => t.Text == "Name");
        int fills = grid.RenderRecorded().Fills.Count();
        Drag(grid, 40, HeaderY, 560, PanelY, release: false);
        Assert.Equal(1, grid.Input.GroupDropSlot);
        var over = new RecordingDrawingContext();
        grid.Renderer.Render(over, grid.Source, grid.Scroll, grid.Selection, grid.Style,
            grid.Input.DragColumnIndex, grid.Input.DragColumnScreenX, editSession: grid.Edit);
        Assert.Equal(names + 1, over.Texts.Count(t => t.Text == "Name"));
        Assert.DoesNotContain(over.Texts, t => t.Text == "Name" && MathF.Abs(t.Rect.Y) < 1 && t.Rect.X > 300); // no header ghost
        Assert.True(over.Fills.Count() > fills); // the marker
    }

    [Fact]
    public void ChangesAreAnnounced()
    {
        var grid = NewGrid();
        var said = new List<string>();
        grid.Input.AnnouncementRequested += said.Add;
        Drag(grid, 40, HeaderY, 300, PanelY);
        grid.Render();
        Drag(grid, Chip(grid, 0).X + 8, PanelY, 300, 160);
        Assert.Equal(["Grouped by Name, level 1", "Grouping by Name removed"], said);
    }

    [Fact]
    public void TheColumnMenu_LeavesGroupingOut_ForAColumnThatDoesNotAllowIt()
    {
        var grid = NewGrid();
        List<DrawnMenuItem> Items() => grid.Input.BuildColumnMenuItems(grid.Name, 0, grid.Scroll, grid.Selection, grid.Style, grid.Source);
        Assert.Contains(Items(), i => i.Key == KumikoColumnMenuItems.GroupBy);
        grid.Name.AllowGrouping = false;
        Assert.DoesNotContain(Items(), i => i.Key is KumikoColumnMenuItems.GroupBy);
    }

    [Fact]
    public void FrozenColumns_AndAScrolledGrid_GroupByTheHeaderUnderThePointer()
    {
        var grid = new InputGrid(viewportWidth: 300, configure: g =>
        {
            g.Style.ShowGroupPanel = true;
            g.Name.FreezeMode = ColumnFreezeMode.Left;
        });
        grid.Render();
        grid.Scroll.ScrollTo(80, 0);
        grid.Render();
        Drag(grid, 40, HeaderY, 200, PanelY);
        Drag(grid, 140, HeaderY, 290, PanelY);
        Assert.Equal(["Name", "City"], Groups(grid));
    }

    [Theory]
    [InlineData(0, 2, "B,C,A")]
    [InlineData(2, 0, "C,A,B")]
    [InlineData(1, 1, "A,B,C")]
    public void MoveGroupDescription_Moves(int from, int to, string expected)
    {
        var source = new KumikoSource();
        source.SetGroupDescriptions([new("A"), new("B"), new("C")]);
        int changes = 0;
        source.GroupDescriptionsChanged += (_, _) => changes++;
        source.MoveGroupDescription(from, to);
        Assert.Equal(expected, string.Join(',', source.GroupDescriptions.Select(g => g.PropertyName)));
        Assert.Equal(from == to ? 0 : 1, changes);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void MoveGroupDescription_ChecksItsIndices(int from, int to)
    {
        var source = new KumikoSource();
        source.AddGroupDescription(new GroupDescription("A"));
        Assert.Throws<ArgumentOutOfRangeException>(() => source.MoveGroupDescription(from, to));
    }
}
