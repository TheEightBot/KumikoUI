using KumikoUI.Core.Components;
using KumikoUI.Core.Input;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Input;

/// <summary>
/// Freezing columns by the user (#381): <see cref="KumikoSource.SetColumnFreezeMode"/>, the column menu's items and
/// dragging the line beside the frozen columns. Name (120) is frozen on the left in most tests, so the line is at 120.
/// </summary>
public class ColumnFreezingTests
{
    private const float Row = 100f;

    private static InputGrid Grid(float width = 600f, Action<InputGrid>? configure = null) => new(viewportWidth: width, configure: g =>
    {
        g.Name.FreezeMode = ColumnFreezeMode.Left;
        g.Input.AllowColumnFreezing = true;
        g.Input.IsColumnMenuEnabled = true;
        configure?.Invoke(g);
    });

    private static string Shown(InputGrid g) => string.Join(" ", g.Source.DisplayColumns.Select(c =>
        c.Header + c.FreezeMode switch { ColumnFreezeMode.Left => "<", ColumnFreezeMode.Right => ">", _ => "" }));

    private static void Drag(InputGrid g, float from, float to, KumikoPointerDeviceType device = KumikoPointerDeviceType.Mouse, float y = Row)
    {
        g.Pointer(InputAction.Pressed, from, y, deviceType: device);
        g.Pointer(InputAction.Moved, (from + to) / 2, y, deviceType: device);
        g.Pointer(InputAction.Moved, to, y, deviceType: device);
        g.Pointer(InputAction.Released, to, y, deviceType: device);
        g.Render();
    }

    // ── SetColumnFreezeMode ──

    [Fact]
    public void FreezingLeft_PutsTheColumnAfterTheOthersFrozenThere()
    {
        var g = Grid();
        g.Source.SetColumnFreezeMode(g.Dept, ColumnFreezeMode.Left);
        g.Source.SetColumnFreezeMode(g.Age, ColumnFreezeMode.Left);
        Assert.Equal("Name< Dept< Age< City Score", Shown(g));
    }

    [Fact]
    public void FreezingRight_PutsTheColumnBeforeTheOthersFrozenThere()
    {
        var g = Grid();
        g.Source.SetColumnFreezeMode(g.Age, ColumnFreezeMode.Right);
        g.Source.SetColumnFreezeMode(g.Dept, ColumnFreezeMode.Right);
        Assert.Equal("Name< City Score Dept> Age>", Shown(g));
    }

    [Fact]
    public void Unfreezing_PutsTheColumnBesideThePaneItLeft()
    {
        var g = Grid();
        g.Source.SetColumnFreezeMode(g.City, ColumnFreezeMode.Left);
        g.Source.SetColumnFreezeMode(g.Name, ColumnFreezeMode.None);
        Assert.Equal("City< Name Age Dept Score", Shown(g));

        g.Source.SetColumnFreezeMode(g.Age, ColumnFreezeMode.Right);
        g.Source.SetColumnFreezeMode(g.Dept, ColumnFreezeMode.Right);
        g.Source.SetColumnFreezeMode(g.Age, ColumnFreezeMode.None);
        Assert.Equal("City< Name Score Age Dept>", Shown(g));
    }

    [Fact]
    public void MovingFromOneSideToTheOther_Works()
    {
        var g = Grid();
        g.Source.SetColumnFreezeMode(g.Score, ColumnFreezeMode.Right);
        g.Source.SetColumnFreezeMode(g.Name, ColumnFreezeMode.Right);
        Assert.Equal("Age City Dept Name> Score>", Shown(g));
    }

    [Fact]
    public void SetColumnFreezeMode_IsOneChange()
    {
        var g = Grid();
        int changes = 0, redraws = 0;
        g.Source.ColumnsChanged += (_, _) => changes++;
        g.Source.ViewChanged += (_, _) => redraws++;

        g.Source.SetColumnFreezeMode(g.Score, ColumnFreezeMode.Left);
        Assert.Equal(1, changes);
        Assert.Equal(1, redraws);

        g.Source.SetColumnFreezeMode(g.Score, ColumnFreezeMode.Left);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void SetColumnFreezeMode_ChecksItsColumn()
    {
        var g = Grid();
        Assert.Throws<ArgumentNullException>(() => g.Source.SetColumnFreezeMode(null!, ColumnFreezeMode.Left));
        Assert.Throws<ArgumentException>(() => g.Source.SetColumnFreezeMode(new KumikoColumn(), ColumnFreezeMode.Left));
    }

    // ── Dragging the line ──

    [Theory]
    [InlineData(KumikoPointerDeviceType.Mouse)]
    [InlineData(KumikoPointerDeviceType.Pen)]
    [InlineData(KumikoPointerDeviceType.Touch)]
    public void DraggingTheLeftLine_FreezesUpToTheNearestColumnEdge(KumikoPointerDeviceType device)
    {
        var g = Grid();
        var changes = new List<string>();
        g.Input.ColumnFreezeChanged += (_, e) => changes.Add($"{e.Column.Header} {e.OldMode}>{e.NewMode}");

        Drag(g, 121, 290, device); // City ends at 300

        Assert.Equal("Name< Age< City< Dept Score", Shown(g));
        Assert.Equal(new[] { "Age None>Left", "City None>Left" }, changes);
        Assert.Equal(ColumnFreezeMode.None, g.Input.FrozenDividerDrag);
    }

    [Fact]
    public void DraggingTheLeftLineBack_UnfreezesTheColumnsBesideIt_InPlace()
    {
        var g = Grid(configure: g => { g.Age.FreezeMode = ColumnFreezeMode.Left; g.City.FreezeMode = ColumnFreezeMode.Left; });
        Drag(g, 300, 130);
        Assert.Equal("Name< Age City Dept Score", Shown(g));

        Drag(g, 120, 5);
        Assert.Equal("Name Age City Dept Score", Shown(g));
    }

    [Fact]
    public void DraggingTheRightLine_FreezesAndUnfreezes_InPlace()
    {
        var g = Grid(configure: g => g.Score.FreezeMode = ColumnFreezeMode.Right);
        Assert.Equal(500f, KumikoUI.Core.Layout.FrozenDivider.LineX(g.Source.Columns, ColumnFreezeMode.Right, g.Scroll, g.Style));

        Drag(g, 500, 205); // Dept starts at 300, City at 200
        Assert.Equal("Name< Age City> Dept> Score>", Shown(g));

        Drag(g, 300, 590);
        Assert.Equal("Name< Age City Dept Score", Shown(g));
    }

    [Fact]
    public void ReleasedNearWhereItStarted_ChangesNothing()
    {
        var g = Grid();
        int events = 0;
        g.Input.ColumnFreezeChanged += (_, _) => events++;
        g.Source.ColumnsChanged += (_, _) => events++;
        Drag(g, 120, 150);
        Assert.Equal(0, events);
    }

    [Fact]
    public void TheLandingEdge_IsDrawnWhileDragging_AndFollowsTheScrollPosition()
    {
        var g = Grid(width: 400);
        g.Scroll.ScrollBy(50, 0);
        g.Render();
        g.Press(120, Row);
        g.Move(145, Row); // Age ends at 200 - 50
        Assert.Equal(150f, g.Input.FrozenDividerX);
        Assert.Contains(g.RenderRecorded().Lines, l => l.X1 == 150 && l.X2 == 150 && l.Y2 == g.Scroll.ViewportHeight);

        g.Release(145, Row);
        Assert.Equal("Name< Age< City Dept Score", Shown(g));
    }

    [Fact]
    public void Canceling_LeavesTheColumns()
    {
        var g = Grid();
        g.Press(120, Row);
        g.Move(290, Row);
        Assert.Equal(KumikoCursor.ResizeHorizontal, g.Input.Cursor);
        g.Pointer(InputAction.Cancelled, 290, Row);
        g.Release(290, Row);
        Assert.Equal("Name< Age City Dept Score", Shown(g));
        Assert.Equal(KumikoCursor.Default, g.Input.Cursor);
    }

    [Fact]
    public void AColumnThatDoesNotAllowFreezing_StopsTheLine()
    {
        var g = Grid(configure: g => g.City.AllowFreezing = false);
        Drag(g, 120, 390);
        Assert.Equal("Name< Age< City Dept Score", Shown(g));

        g.Name.AllowFreezing = false;
        Drag(g, 200, 2);
        Assert.Equal("Name< Age City Dept Score", Shown(g));
    }

    [Fact]
    public void ColumnsThatWouldNotFit_AreNotFrozen()
    {
        var g = Grid(width: 400); // two thirds: 266
        Drag(g, 120, 390);
        Assert.Equal("Name< Age< City Dept Score", Shown(g));
        Assert.All(g.Source.DisplayColumns, c => Assert.Equal(c.FreezeMode, c.Pane));
    }

    [Fact]
    public void ATap_SelectsTheCell_AndAVerticalDragScrolls()
    {
        var g = Grid();
        g.Tap(119, Row);
        Assert.Equal(new CellPosition(1, 0), g.Selection.CurrentCell);

        g.Press(120, 200);
        g.Move(122, 150);
        g.Move(122, 100);
        g.Release(122, 100);
        Assert.True(g.Scroll.OffsetY > 0);
        Assert.Equal("Name< Age City Dept Score", Shown(g));
    }

    [Fact]
    public void TheHeaderGripAtTheLine_StillResizes()
    {
        var g = Grid();
        Assert.Equal(HitRegion.HeaderResizeGrip, g.Hit(119, InputGrid.HeaderY).Region);
        Drag(g, 119, 149, y: InputGrid.HeaderY);
        Assert.Equal(150f, g.Name.Width);
        Assert.Equal("Name< Age City Dept Score", Shown(g));
    }

    [Fact]
    public void OverAGroupHeader_ThereIsNoLine()
    {
        var g = Grid(configure: g => g.Source.AddGroupDescription(new GroupDescription("City")));
        g.Hover(120, 98); // panel 40, header 40, then the first group header
        Assert.NotEqual(KumikoCursor.ResizeHorizontal, g.Input.Cursor);
        g.Hover(120, 134);
        Assert.Equal(KumikoCursor.ResizeHorizontal, g.Input.Cursor);
    }

    [Fact]
    public void Hover_ShowsTheResizeCursor_OnlyWhileAllowed()
    {
        var g = Grid();
        g.Hover(120, Row);
        Assert.Equal(KumikoCursor.ResizeHorizontal, g.Input.Cursor);
        g.Hover(160, Row);
        Assert.Equal(KumikoCursor.Default, g.Input.Cursor);
        Assert.Equal(HitRegion.Cell, g.Hit(120, Row).Region); // apps keep getting the cell

        g.Input.AllowColumnFreezing = false;
        g.Hover(120, Row);
        Assert.Equal(KumikoCursor.Default, g.Input.Cursor);
    }

    [Fact]
    public void WithTheRowDragHandle_TheLineIsBesideTheColumns()
    {
        var g = Grid(configure: g => g.Style.ShowRowDragHandle = true);
        float handle = g.Style.RowDragHandleWidth;
        Drag(g, handle + 120, handle + 195);
        Assert.Equal("Name< Age< City Dept Score", Shown(g));
    }

    [Fact]
    public void AnOpenEdit_IsCommittedFirst()
    {
        var g = Grid();
        g.Select(1, 2);
        g.Key(KumikoKey.F2);
        Assert.True(g.Edit.IsEditing);
        Drag(g, 120, 200, y: 200);
        Assert.False(g.Edit.IsEditing);
        Assert.Equal("Name< Age< City Dept Score", Shown(g));
    }

    [Fact]
    public void Off_TheDragPansAndTheFrameIsTheSame()
    {
        var g = Grid(width: 300, configure: g => g.Input.AllowColumnFreezing = false);
        var off = g.RenderRecorded().Ops.Select(op => op.ToString());
        g.Input.AllowColumnFreezing = true;
        Assert.Equal(off, g.RenderRecorded().Ops.Select(op => op.ToString()));
        g.Input.AllowColumnFreezing = false;

        Drag(g, 120, 60);
        Assert.True(g.Scroll.OffsetX > 0);
        Assert.Equal("Name< Age City Dept Score", Shown(g));
    }

    // ── The column menu ──

    private static List<DrawnMenuItem> Menu(InputGrid g, KumikoColumn column)
    {
        Assert.True(g.Input.ShowColumnMenu(column, g.Scroll, g.Selection, g.Style, g.Source));
        return g.Input.ColumnMenu!.Items.Where(i => i.Key is KumikoColumnMenuItems.FreezeLeft or KumikoColumnMenuItems.FreezeRight
            or KumikoColumnMenuItems.Unfreeze).ToList();
    }

    [Fact]
    public void TheMenu_OffersTheOtherPanes()
    {
        var g = Grid();
        Assert.Equal(new[] { "Freeze left", "Freeze right" }, Menu(g, g.Age).Select(i => i.Text));
        Assert.Equal(new[] { "Freeze right", "Unfreeze" }, Menu(g, g.Name).Select(i => i.Text));

        g.Age.AllowFreezing = false;
        Assert.Empty(Menu(g, g.Age));
        g.Input.AllowColumnFreezing = false;
        Assert.Empty(Menu(g, g.Name));
    }

    [Fact]
    public void ChoosingAnItem_FreezesRaisesAndAnnounces()
    {
        var g = Grid();
        var said = new List<string>();
        var changes = new List<KumikoColumnFreezeChangedEventArgs>();
        g.Input.AnnouncementRequested += said.Add;
        g.Input.ColumnFreezeChanged += (_, e) => changes.Add(e);

        Menu(g, g.City)[1].Action!();
        Menu(g, g.City).Single(i => i.Key == KumikoColumnMenuItems.Unfreeze).Action!();
        Menu(g, g.City)[0].Action!();

        Assert.Equal("Name< City< Age Dept Score", Shown(g));
        Assert.Equal(new[] { (ColumnFreezeMode.None, ColumnFreezeMode.Right), (ColumnFreezeMode.Right, ColumnFreezeMode.None),
            (ColumnFreezeMode.None, ColumnFreezeMode.Left) }, changes.Select(c => (c.OldMode, c.NewMode)));
        Assert.Contains("City frozen on the right", said);
        Assert.Contains("City no longer frozen", said);
        Assert.Contains("City frozen on the left", said);
    }

    [Fact]
    public void AnItemThatWouldNotFit_IsDisabled()
    {
        var g = Grid(width: 300); // two thirds: 200
        Assert.True(Menu(g, g.Age)[0].IsEnabled);
        Assert.All(Menu(g, g.City), i => Assert.False(i.IsEnabled));
        Assert.True(Menu(g, g.Name).Single(i => i.Key == KumikoColumnMenuItems.Unfreeze).IsEnabled);
    }

    [Fact]
    public void ASelectionColumn_StaysFrozen()
    {
        Assert.False(new KumikoSelectionColumn().AllowFreezing);
        Assert.True(new KumikoColumn().AllowFreezing);
    }

    [Fact]
    public void TheSavedLayout_KeepsTheResult()
    {
        var g = Grid();
        Drag(g, 120, 290);
        var state = KumikoLayoutState.Capture(g.Source);
        string shown = Shown(g);

        var other = Grid();
        state.ApplyTo(other.Source);
        Assert.Equal(shown, Shown(other));
    }
}
