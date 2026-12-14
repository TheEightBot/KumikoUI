using KumikoUI.Core.Input;
using KumikoUI.Core.Models;

namespace KumikoUI.Core.Tests.Input;

/// <summary>CellPointerEntered and CellPointerExited (#397): what the mouse or pen pointer hovers, and when it stops.</summary>
public class CellPointerEventsTests
{
    private sealed record Seen(string Kind, KumikoCellPointerEventArgs Args);

    private sealed class Recorder
    {
        public List<Seen> Events { get; } = new();
        public IEnumerable<string> Log => Events.Select(e => $"{e.Kind}:{e.Args.Region}:{e.Args.RowIndex}:{e.Args.ColumnIndex}");

        public Recorder(KumikoInputController input)
        {
            input.CellPointerEntered += (_, e) => Events.Add(new Seen("in", e));
            input.CellPointerExited += (_, e) => Events.Add(new Seen("out", e));
        }
    }

    private static (InputGrid Grid, Recorder Recorder) Create(Action<InputGrid>? configure = null, int rows = 8)
    {
        var grid = new InputGrid(rows: rows, configure: configure);
        return (grid, new Recorder(grid.Input));
    }

    // Name x 0-120, Age 120-200, City 200-300; rows 36 high below a 40 header
    private const float NameX = 60, AgeX = 160, CityX = 250;

    [Fact]
    public void MovingOntoACell_RaisesEnteredWithItsRowColumnAndItem()
    {
        var (g, r) = Create();

        g.Hover(AgeX, g.RowY(2));

        var e = Assert.Single(r.Events);
        Assert.Equal("in", e.Kind);
        Assert.Equal(HitRegion.Cell, e.Args.Region);
        Assert.Equal((2, 1), (e.Args.RowIndex, e.Args.ColumnIndex));
        Assert.Same(g.Age, e.Args.Column);
        Assert.Same(g.Items[2], e.Args.DataItem);
        Assert.Equal((AgeX, g.RowY(2)), (e.Args.X, e.Args.Y));
        Assert.Equal(KumikoPointerDeviceType.Mouse, e.Args.DeviceType);
    }

    [Fact]
    public void MovingToAnotherCell_RaisesExitedForTheOldOneThenEnteredForTheNew()
    {
        var (g, r) = Create();
        g.Hover(NameX, g.RowY(0));

        g.Hover(AgeX, g.RowY(0));
        g.Hover(AgeX, g.RowY(1));

        Assert.Equal(new[]
        {
            "in:Cell:0:0",
            "out:Cell:0:0", "in:Cell:0:1",
            "out:Cell:0:1", "in:Cell:1:1",
        }, r.Log);
        Assert.Same(g.Items[0], r.Events[1].Args.DataItem);
    }

    [Fact]
    public void MovingInsideOneCell_RaisesNothing()
    {
        var (g, r) = Create();
        g.Hover(NameX, g.RowY(0));
        r.Events.Clear();

        g.Hover(NameX + 5, g.RowY(0) + 3);
        g.Hover(NameX + 20, g.RowY(0) - 3);

        Assert.Empty(r.Events);
    }

    [Fact]
    public void Headers_AreTargetsToo_WithNoItemAndRowMinusOne()
    {
        var (g, r) = Create();

        g.Hover(AgeX - 20, InputGrid.HeaderY);
        g.Hover(AgeX + 5, InputGrid.HeaderY); // the same header, nearer its filter icon

        var e = Assert.Single(r.Events);
        Assert.Equal(HitRegion.HeaderCell, e.Args.Region);
        Assert.Equal(-1, e.Args.RowIndex);
        Assert.Equal(1, e.Args.ColumnIndex);
        Assert.Null(e.Args.DataItem);
    }

    [Fact]
    public void GroupHeaderRows_AreFullWidthTargets()
    {
        var (g, r) = Create(x => x.Source.AddGroupDescription(new GroupDescription("City")));

        g.Hover(NameX, g.Style.GroupPanelHeight + g.Style.HeaderHeight + g.Style.RowHeight / 2);

        var e = Assert.Single(r.Events);
        Assert.Equal(HitRegion.GroupHeaderRow, e.Args.Region);
        Assert.Equal(-1, e.Args.ColumnIndex);
        Assert.Null(e.Args.Column);
        Assert.Null(e.Args.DataItem);
    }

    [Fact]
    public void LeavingTheGrid_RaisesExited_AndOnlyOnce()
    {
        var (g, r) = Create();
        g.Hover(NameX, g.RowY(0));

        g.Pointer(InputAction.Exited, NameX, g.RowY(0), button: PointerButton.None);
        g.Pointer(InputAction.Exited, NameX, g.RowY(0), button: PointerButton.None);

        Assert.Equal(new[] { "in:Cell:0:0", "out:Cell:0:0" }, r.Log);
        Assert.Equal(HitRegion.None, g.Input.HoveredHit.Region);
    }

    [Fact]
    public void HoveringAgainAfterLeaving_RaisesEnteredAgain()
    {
        var (g, r) = Create();
        g.Hover(NameX, g.RowY(0));
        g.Pointer(InputAction.Exited, NameX, g.RowY(0), button: PointerButton.None);

        g.Hover(NameX, g.RowY(0));

        Assert.Equal(new[] { "in:Cell:0:0", "out:Cell:0:0", "in:Cell:0:0" }, r.Log);
    }

    [Fact]
    public void ThePointerBelowTheLastRow_IsOverNothing()
    {
        var (g, r) = Create(rows: 2);
        g.Hover(NameX, g.RowY(1));

        g.Hover(NameX, g.RowY(4));

        Assert.Equal(new[] { "in:Cell:1:0", "out:Cell:1:0" }, r.Log);
    }

    [Fact]
    public void APopup_TakesThePointer()
    {
        var (g, r) = Create();
        g.Hover(NameX, g.RowY(0));
        g.Input.ShowColumnChooser(g.Scroll, g.Selection, g.Style, g.Source);
        g.Render();

        g.Hover(150, 120); // inside the chooser

        Assert.Equal(new[] { "in:Cell:0:0", "out:Cell:0:0" }, r.Log);
    }

    [Fact]
    public void DisablingTheGrid_RaisesExited()
    {
        var (g, r) = Create();
        g.Hover(NameX, g.RowY(0));

        g.Input.IsEnabled = false;
        g.Hover(AgeX, g.RowY(0)); // a disabled grid ignores the pointer

        Assert.Equal(new[] { "in:Cell:0:0", "out:Cell:0:0" }, r.Log);
    }

    [Fact]
    public void APress_PausesTheTracking_AndTheReleaseResumesIt()
    {
        var (g, r) = Create();
        g.Hover(NameX, g.RowY(0));
        r.Events.Clear();

        g.Press(NameX, g.RowY(0));
        g.Move(AgeX, g.RowY(0)); // a drag across cells
        g.Move(CityX, g.RowY(1));
        Assert.Empty(r.Events);

        g.Release(CityX, g.RowY(1));

        Assert.Equal(new[] { "out:Cell:0:0", "in:Cell:1:2" }, r.Log);
    }

    [Fact]
    public void ResizingAColumn_RaisesNothingUntilItEnds()
    {
        var (g, r) = Create();
        float grip = g.Name.Width - 2;
        g.Hover(grip, InputGrid.HeaderY);
        r.Events.Clear();

        g.Press(grip, InputGrid.HeaderY);
        g.Move(grip + 20, InputGrid.HeaderY);

        Assert.Empty(r.Events);
    }

    [Fact]
    public void Touch_NeverHovers()
    {
        var (g, r) = Create();

        g.Pointer(InputAction.Hover, NameX, g.RowY(0), button: PointerButton.None, deviceType: KumikoPointerDeviceType.Touch);
        g.Pointer(InputAction.Pressed, NameX, g.RowY(1), deviceType: KumikoPointerDeviceType.Touch);
        g.Pointer(InputAction.Released, NameX, g.RowY(1), deviceType: KumikoPointerDeviceType.Touch);

        Assert.Empty(r.Events);
    }

    [Fact]
    public void ATouchAfterAMouse_EndsTheHover()
    {
        var (g, r) = Create();
        g.Hover(NameX, g.RowY(0));

        g.Pointer(InputAction.Hover, AgeX, g.RowY(1), button: PointerButton.None, deviceType: KumikoPointerDeviceType.Touch);

        Assert.Equal(new[] { "in:Cell:0:0", "out:Cell:0:0" }, r.Log);
    }

    [Fact]
    public void APen_Hovers()
    {
        var (g, r) = Create();

        g.Pointer(InputAction.Hover, NameX, g.RowY(0), button: PointerButton.None, deviceType: KumikoPointerDeviceType.Pen);

        Assert.Equal(KumikoPointerDeviceType.Pen, Assert.Single(r.Events).Args.DeviceType);
    }

    [Fact]
    public void AWheelScroll_ChangesWhatIsUnderAStillPointer()
    {
        var (g, r) = Create(rows: 30);
        g.Hover(NameX, g.RowY(1));
        r.Events.Clear();

        g.Pointer(InputAction.Scroll, NameX, g.RowY(1), button: PointerButton.None, scrollDy: -1);

        Assert.True(g.Scroll.OffsetY > 0);
        Assert.Single(r.Events, e => e.Kind == "out");
        Assert.NotSame(g.Items[1], r.Events.Last().Args.DataItem);
    }

    [Fact]
    public void ARebuildThatMovesItems_CountsAsAChangeAtTheNextMove()
    {
        var (g, r) = Create();
        g.Hover(NameX, g.RowY(0));
        r.Events.Clear();

        g.Source.SetItems(g.Items.AsEnumerable().Reverse().ToList()); // another item is now in row 0
        g.Render();
        g.Hover(NameX + 4, g.RowY(0));

        Assert.Equal(new[] { "out:Cell:0:0", "in:Cell:0:0" }, r.Log);
        Assert.Same(g.Items[^1], r.Events[1].Args.DataItem);
    }

    [Fact]
    public void HoveredHit_FollowsTheTarget()
    {
        var (g, _) = Create();
        Assert.Equal(HitRegion.None, g.Input.HoveredHit.Region);

        g.Hover(AgeX, g.RowY(3));

        var hit = g.Input.HoveredHit;
        Assert.Equal(HitRegion.Cell, hit.Region);
        Assert.Equal((3, 1), (hit.RowIndex, hit.ColumnIndex));
        Assert.Same(g.Age, hit.Column);
    }

    [Fact]
    public void WithNoHandlers_NothingIsRaisedOrBroken()
    {
        var g = new InputGrid(rows: 4);

        g.Hover(NameX, g.RowY(0));
        g.Hover(AgeX, g.RowY(1));
        g.Pointer(InputAction.Exited, AgeX, g.RowY(1), button: PointerButton.None);

        Assert.Equal(HitRegion.None, g.Input.HoveredHit.Region);
    }

    [Fact]
    public void HoverMovesInsideOneCell_AllocateNothing()
    {
        var (g, _) = Create();
        g.Hover(NameX, g.RowY(0));
        var moves = Enumerable.Range(0, 20).Select(i => new KumikoPointerEventArgs
        {
            X = NameX + i % 5, Y = g.RowY(0) + i % 3, Action = InputAction.Hover, Button = PointerButton.None,
        }).ToArray();
        foreach (var e in moves) g.Input.HandlePointer(e, g.Scroll, g.Selection, g.Style, g.Source); // warm up

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int round = 0; round < 50; round++)
            foreach (var e in moves) g.Input.HandlePointer(e, g.Scroll, g.Selection, g.Style, g.Source);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
    }
}
