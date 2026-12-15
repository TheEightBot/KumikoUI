using KumikoUI.Core.Input;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Models;
using KumikoUI.Core.Rendering;
using KumikoUI.Core.Tests.Kernel;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Input;

/// <summary>
/// Content zoom (#412) through the grid engine, as the hosts drive it: pointers and sizes are in the control's units,
/// and everything the engine does with them is checked at several factors.
/// </summary>
public class GridZoomTests
{
    private const float Width = 400, Height = 400;
    private const KumikoPointerDeviceType Touch = KumikoPointerDeviceType.Touch;

    public sealed class Item
    {
        public string A { get; set; } = "";
        public string B { get; set; } = "";
        public string C { get; set; } = "";
        public string D { get; set; } = "";
        public string E { get; set; } = "";
    }

    /// <summary>Five 100-wide columns over 200 rows: A frozen left, E frozen right.</summary>
    private static (KumikoGridEngine Engine, FakeEngineHost Host) Create(bool gestures = true, float zoom = 1f, int rows = 200)
    {
        var source = new KumikoSource();
        source.SetColumns(new[] { "A", "B", "C", "D", "E" }.Select(n => new KumikoColumn
        {
            Header = "Head" + n, PropertyName = n, Width = 100,
            FreezeMode = n == "A" ? ColumnFreezeMode.Left : n == "E" ? ColumnFreezeMode.Right : ColumnFreezeMode.None,
        }).ToList());
        source.SetItems(Enumerable.Range(0, rows).Select(i => new Item
        {
            A = $"A{i}", B = $"B{i}", C = $"C{i}", D = $"D{i}", E = $"E{i}",
        }).ToList());
        var engine = new KumikoGridEngine(source);
        engine.Style.MaxFrozenColumnsWidthRatio = 1f; // both stay pinned in a narrow zoomed viewport
        engine.InputController.AllowZoomGestures = gestures;
        engine.InputController.ZoomFactor = zoom;
        var host = new FakeEngineHost(engine, Width, Height);
        host.Attach();
        host.Paint();
        return (engine, host);
    }

    private static KumikoPointerEventArgs Wheel(FakeEngineHost host, float x, float y, float notches,
        InputModifiers modifiers = InputModifiers.Control, KumikoScrollUnit unit = KumikoScrollUnit.Notches)
    {
        var e = new KumikoPointerEventArgs
        {
            Action = InputAction.Scroll, Button = PointerButton.None, X = x, Y = y, ScrollDeltaY = notches,
            ScrollUnit = unit, Modifiers = modifiers, TimestampMs = 5000,
        };
        host.Engine.HandlePointer(e);
        return e;
    }

    private static void Tap(FakeEngineHost host, float x, float y, KumikoPointerDeviceType device = KumikoPointerDeviceType.Mouse)
    {
        host.Pointer(InputAction.Pressed, x, y, 100, device);
        host.Pointer(InputAction.Released, x, y, 150, device);
    }

    /// <summary>The row content (in grid units below the header) drawn at a control position.</summary>
    private static float ContentYAt(KumikoGridEngine engine, float controlY) =>
        engine.Scroll.OffsetY + controlY / engine.InputController.ZoomFactor - engine.Style.HeaderHeight;

    private static float ContentXAt(KumikoGridEngine engine, float controlX) =>
        engine.Scroll.OffsetX + controlX / engine.InputController.ZoomFactor;

    // ── Frame ─────────────────────────────────────────────────────

    [Fact]
    public void ByDefault_NothingIsScaled_AndGesturesAreOff()
    {
        var (engine, host) = Create(gestures: false);

        var ctx = host.Paint();

        Assert.False(new KumikoInputController().AllowZoomGestures);
        Assert.Equal((1f, 0.5f, 3f), (engine.InputController.ZoomFactor, engine.InputController.MinZoom, engine.InputController.MaxZoom));
        Assert.DoesNotContain(ctx.Ops, o => o.Kind == DrawOpKind.Scale);
        Assert.Equal((Width, Height), (engine.Scroll.ViewportWidth, engine.Scroll.ViewportHeight));
        Assert.False(((IKumikoControlEngine)engine).AcceptsMultiplePointers);
    }

    [Theory]
    [InlineData(0.5f)]
    [InlineData(1.5f)]
    public void AFrame_IsScaledOnce_InAViewportOfTheSizeDividedByTheFactor(float zoom)
    {
        var (engine, host) = Create(zoom: zoom);

        var ctx = host.Paint();

        var scale = Assert.Single(ctx.Ops, o => o.Kind == DrawOpKind.Scale);
        Assert.Equal((zoom, zoom), (scale.ScaleX, scale.ScaleY));
        Assert.Equal(0, scale.Index); // before anything is drawn
        Assert.Equal((Width / zoom, Height / zoom), (engine.Scroll.ViewportWidth, engine.Scroll.ViewportHeight));
        Assert.Equal(0, ctx.SaveDepth);
        // The frozen right column ends at the viewport's right edge, in grid units
        Assert.Equal(Width / zoom, ctx.TextsEqual("HeadE").Single().Clip!.Value.Right, 1);
    }

    [Fact]
    public void AContextThatCannotScale_DrawsAtOne_AndPointersFollow()
    {
        var (engine, host) = Create(zoom: 2f);

        engine.Render(new NoOpDrawingContext(), Width, Height);

        Assert.Equal(Width, engine.Scroll.ViewportWidth);
        Tap(host, 50, engine.Style.HeaderHeight + engine.Style.RowHeight * 3.5f);
        Assert.Equal(3, engine.Selection.CurrentCell.Row);
    }

    [Fact]
    public void StarColumns_FitTheZoomedViewport()
    {
        var source = new KumikoSource();
        source.SetColumns(new[] { new KumikoColumn { Header = "A", PropertyName = "A", SizeMode = ColumnSizeMode.Star } });
        source.SetItems(Enumerable.Range(0, 50).Select(i => new Item { A = $"{i}" }).ToList());
        var engine = new KumikoGridEngine(source);
        engine.InputController.AllowZoomGestures = true;
        var host = new FakeEngineHost(engine, Width, Height);
        host.Attach();
        host.Paint();

        Wheel(host, 300, 200, 3);
        host.Paint();

        Assert.Equal(Width / engine.InputController.ZoomFactor, source.Columns[0].Width, 2);
        Assert.Equal(0, engine.Scroll.OffsetX);
    }

    // ── Factor and limits ─────────────────────────────────────────

    [Fact]
    public void TheFactor_IsLimited_AndRaisesZoomChangedOncePerChange()
    {
        var input = new KumikoInputController();
        int changes = 0;
        input.ZoomChanged += (_, _) => changes++;

        input.ZoomFactor = 2f;
        input.ZoomFactor = 2f;
        Assert.Equal(1, changes);

        input.ZoomFactor = 10f;
        Assert.Equal(3f, input.ZoomFactor);
        input.ZoomFactor = 0f;
        Assert.Equal(0.5f, input.ZoomFactor);
        input.ZoomFactor = float.NaN;
        Assert.Equal(1f, input.ZoomFactor);
        Assert.Equal(4, changes);
    }

    [Fact]
    public void Limits_ApplyWhenTheyChange_InAnyOrder()
    {
        var input = new KumikoInputController { ZoomFactor = 5f }; // as XAML may set it before MaxZoom
        Assert.Equal(3f, input.ZoomFactor);
        input.MaxZoom = 6f;
        Assert.Equal(5f, input.ZoomFactor);

        input.MaxZoom = 0.25f; // below MinZoom: the maximum wins
        Assert.Equal(0.25f, input.ZoomFactor);
        input.MinZoom = float.NaN;
        input.MaxZoom = float.PositiveInfinity;
        Assert.Equal((0.5f, 10f), (input.MinZoom, input.MaxZoom));
    }

    [Fact]
    public void SettingTheFactor_KeepsTheFirstRow_AndClampsAtTheEnd()
    {
        var (engine, host) = Create();
        engine.Scroll.ScrollTo(0, 1000);

        engine.InputController.ZoomFactor = 2f;
        Assert.Equal(1000, engine.Scroll.OffsetY);

        engine.Scroll.ScrollTo(0, float.MaxValue);
        engine.InputController.ZoomFactor = 0.5f;
        Assert.Equal(engine.Scroll.ContentHeight - Height / 0.5f, engine.Scroll.OffsetY, 2);
    }

    [Fact]
    public void TheKeyboardInset_StaysTheSameOnScreen()
    {
        var (engine, _) = Create();
        engine.Scroll.BottomInset = 100;

        engine.InputController.ZoomFactor = 2f;

        Assert.Equal(50, engine.Scroll.BottomInset);
    }

    // ── Hit testing ───────────────────────────────────────────────

    [Theory]
    [InlineData(0.5f)]
    [InlineData(1f)]
    [InlineData(1.5f)]
    public void ATap_HitsTheCellDrawnUnderIt_InEveryPane(float zoom)
    {
        var (engine, host) = Create(zoom: zoom);
        engine.Scroll.ScrollTo(60, 360); // ten rows down, B partly out
        host.Paint();
        float rowY = (engine.Style.HeaderHeight + 1.5f * engine.Style.RowHeight) * zoom;

        Tap(host, 50 * zoom, rowY); // frozen left
        Assert.Equal(new CellPosition(11, 0), engine.Selection.CurrentCell);

        Tap(host, Width - 50 * zoom, rowY); // frozen right
        Assert.Equal(new CellPosition(11, 4), engine.Selection.CurrentCell);
        Tap(host, 110 * zoom, rowY); // scrolling: content x 170
        Assert.Equal(new CellPosition(11, 1), engine.Selection.CurrentCell);
    }

    [Fact]
    public void FrozenColumnsThatNoLongerFit_ScrollWithTheRest_AndAreHitThere()
    {
        var (engine, host) = Create(zoom: 3f); // 133 wide: less than the two frozen columns
        engine.Style.MaxFrozenColumnsWidthRatio = 0.6f;
        engine.Scroll.ScrollTo(60, 0);
        host.Paint();

        Tap(host, 50 * 3, (engine.Style.HeaderHeight + 10) * 3);

        Assert.Equal(new CellPosition(0, 1), engine.Selection.CurrentCell); // content x 110
    }

    [Fact]
    public void EventPositions_AreWhereThePointerWas()
    {
        var (engine, host) = Create(zoom: 2f);
        KumikoCellTappedEventArgs? cell = null;
        KumikoHeaderTappedEventArgs? header = null;
        KumikoContextRequestedEventArgs? context = null;
        engine.InputController.CellTapped += (_, e) => cell = e;
        engine.InputController.HeaderTapped += (_, e) => header = e;
        engine.InputController.ContextRequested += (_, e) => context = e;

        Tap(host, 101, 201);
        Tap(host, 91, 21);
        host.Pointer(InputAction.Pressed, 103, 203, 900, button: PointerButton.Secondary);
        host.Pointer(InputAction.Released, 103, 203, 950, button: PointerButton.Secondary);

        Assert.Equal((101f, 201f), (cell!.X, cell.Y));
        Assert.Equal((91f, 21f), (header!.X, header.Y));
        Assert.Equal((103f, 203f), (context!.X, context.Y));
    }

    [Fact]
    public void ScrollingByPixels_FollowsTheFingers_ByNotchesCountsRows()
    {
        var (engine, host) = Create(zoom: 2f);

        Wheel(host, 200, 200, -100, InputModifiers.None, KumikoScrollUnit.Pixels);
        Assert.Equal(50, engine.Scroll.OffsetY); // 100 px on screen

        engine.Scroll.ScrollTo(0, 0);
        Wheel(host, 200, 200, -1, InputModifiers.None);
        Assert.Equal(engine.Style.RowHeight * new ScrollSettings().WheelScrollMultiplier, engine.Scroll.OffsetY, 3);
    }

    [Fact]
    public void AFingerPan_MovesTheContentWithTheFinger()
    {
        var (engine, host) = Create(zoom: 2f);

        host.Pointer(InputAction.Pressed, 200, 300, 1000, Touch, 1);
        host.Pointer(InputAction.Moved, 200, 260, 1016, Touch, 1);
        float started = engine.Scroll.OffsetY;
        host.Pointer(InputAction.Moved, 200, 160, 1032, Touch, 1);

        Assert.Equal(50, engine.Scroll.OffsetY - started, 3);
    }

    // ── Ctrl and the wheel ────────────────────────────────────────

    [Theory]
    [InlineData(InputModifiers.Control)]
    [InlineData(InputModifiers.Meta)]
    [InlineData(InputModifiers.Control | InputModifiers.Meta)] // Command on Apple keyboards
    public void CtrlOrCommandWheel_ZoomsAStepAboutThePointer(InputModifiers modifiers)
    {
        var (engine, host) = Create();
        engine.Scroll.ScrollTo(50, 2000);
        float x = ContentXAt(engine, 250), y = ContentYAt(engine, 300);

        var e = Wheel(host, 250, 300, 1, modifiers);

        Assert.True(e.Handled);
        Assert.Equal(1.1f, engine.InputController.ZoomFactor, 4);
        Assert.Equal(y, ContentYAt(engine, 300), 2);
        Assert.Equal(x, ContentXAt(engine, 250), 2);
        host.Paint();
        Assert.Equal(y, ContentYAt(engine, 300), 2); // the frame keeps it

        Wheel(host, 250, 300, -1, modifiers);
        Assert.Equal(1f, engine.InputController.ZoomFactor, 4);
        Assert.Equal((50f, 2000f), (MathF.Round(engine.Scroll.OffsetX, 1), MathF.Round(engine.Scroll.OffsetY, 1)));
    }

    [Fact]
    public void CtrlWheel_AtALimit_IsStillHandled_AndDoesNotScroll()
    {
        var (engine, host) = Create(zoom: 3f);
        engine.Scroll.ScrollTo(0, 500);

        var e = Wheel(host, 200, 200, 2);

        Assert.True(e.Handled);
        Assert.Equal((3f, 500f), (engine.InputController.ZoomFactor, engine.Scroll.OffsetY));
    }

    [Fact]
    public void CtrlWheel_WithoutTheOption_ScrollsAsBefore()
    {
        var (engine, host) = Create(gestures: false);

        Wheel(host, 200, 200, -1);

        Assert.Equal(1f, engine.InputController.ZoomFactor);
        Assert.True(engine.Scroll.OffsetY > 0);
    }

    [Fact]
    public void ZoomingOverTheHeaderOrAFrozenPane_LeavesTheOtherAxisInPlace()
    {
        var (engine, host) = Create();
        engine.Scroll.ScrollTo(50, 2000);

        Wheel(host, 250, 10, 1); // the header does not scroll: the first row stays
        Assert.Equal(2000, engine.Scroll.OffsetY, 3);

        float before = engine.Scroll.OffsetX;
        Wheel(host, 20, 300, 1); // the frozen left pane
        Assert.Equal(before, engine.Scroll.OffsetX, 3);
    }

    [Fact]
    public void AfterAWheelZoom_TheHoverFollowsTheCellUnderThePointer()
    {
        var (engine, host) = Create();
        host.Pointer(InputAction.Hover, 298, engine.Style.HeaderHeight / 2, button: PointerButton.None);
        Assert.Equal(KumikoCursor.ResizeHorizontal, engine.Cursor); // on the edge of column C

        Wheel(host, 298, engine.Style.HeaderHeight / 2, -2); // the pointer is over the frozen column E now

        Assert.NotEqual(KumikoCursor.ResizeHorizontal, engine.Cursor);
    }

    // ── Pinch ─────────────────────────────────────────────────────

    [Fact]
    public void APinch_ZoomsByTheDistance_AndKeepsTheContentUnderTheFingers()
    {
        var (engine, host) = Create();
        engine.Scroll.ScrollTo(50, 2000);
        int changes = 0;
        engine.InputController.ZoomChanged += (_, _) => changes++;
        float y = ContentYAt(engine, 250), x = ContentXAt(engine, 200);

        host.Pointer(InputAction.Pressed, 150, 250, 1000, Touch, 1);
        host.Pointer(InputAction.Pressed, 250, 250, 1010, Touch, 2);
        Assert.Equal(0, changes);
        var move = host.Pointer(InputAction.Moved, 300, 250, 1026, Touch, 2);

        Assert.True(move.Handled);
        Assert.Equal(1, changes);
        Assert.Equal(1.5f, engine.InputController.ZoomFactor, 4);
        Assert.Equal(y, ContentYAt(engine, 250), 2);
        Assert.Equal(x, ContentXAt(engine, 225), 2); // the midpoint moved from 200 to 225 and took its content along
    }

    [Fact]
    public void APinchPastALimit_HasToComeBackToIt()
    {
        var (engine, host) = Create();
        engine.InputController.MaxZoom = 2f;
        host.Pointer(InputAction.Pressed, 150, 250, 1000, Touch, 1);
        host.Pointer(InputAction.Pressed, 200, 250, 1010, Touch, 2);

        host.Pointer(InputAction.Moved, 300, 250, 1026, Touch, 2); // x3
        Assert.Equal(2f, engine.InputController.ZoomFactor);
        host.Pointer(InputAction.Moved, 275, 250, 1042, Touch, 2); // x2.5
        Assert.Equal(2f, engine.InputController.ZoomFactor);
        host.Pointer(InputAction.Moved, 225, 250, 1058, Touch, 2); // x1.5
        Assert.Equal(1.5f, engine.InputController.ZoomFactor, 4);

        host.Pointer(InputAction.Moved, 350, 250, 1074, Touch, 2);
        engine.InputController.MaxZoom = 3f; // does not jump to where the fingers overshot
        Assert.Equal(2f, engine.InputController.ZoomFactor);
    }

    [Fact]
    public void ASecondFinger_EndsAPan_WithoutAFlingOrATap()
    {
        var (engine, host) = Create();
        int taps = 0;
        engine.InputController.RowTapped += (_, _) => taps++;
        host.Pointer(InputAction.Pressed, 150, 300, 1000, Touch, 1);
        for (int i = 1; i <= 4; i++) host.Pointer(InputAction.Moved, 150, 300 - 30f * i, 1000 + 16L * i, Touch, 1);
        float panned = engine.Scroll.OffsetY;
        Assert.True(panned > 0);

        host.Pointer(InputAction.Pressed, 250, 180, 1070, Touch, 2);
        Assert.False(engine.InputController.IsInertialScrolling);

        // One finger is left: it moves the content without a jump, and lifting it neither taps nor flings
        host.Pointer(InputAction.Released, 250, 180, 1100, Touch, 2);
        Assert.Equal(panned, engine.Scroll.OffsetY, 2);
        for (int i = 1; i <= 4; i++) host.Pointer(InputAction.Moved, 150, 180 - 20f * i, 1100 + 16L * i, Touch, 1);
        Assert.Equal(panned + 80, engine.Scroll.OffsetY, 2);
        host.Pointer(InputAction.Released, 150, 100, 1170, Touch, 1);

        Assert.False(engine.NeedsFrames);
        Assert.Equal(0, taps);
        Assert.False(engine.Selection.CurrentCell.IsValid);

        Tap(host, 150, 100, Touch); // the next touch is an ordinary one
        Assert.Equal(1, taps);
    }

    [Fact]
    public void WithoutTheOption_ASecondFingerIsIgnored_AndThePanGoesOn()
    {
        var (engine, host) = Create(gestures: false);
        host.Pointer(InputAction.Pressed, 150, 300, 1000, Touch, 1);
        host.Pointer(InputAction.Moved, 150, 270, 1016, Touch, 1);
        var second = host.Pointer(InputAction.Pressed, 250, 300, 1020, Touch, 2);
        host.Pointer(InputAction.Moved, 300, 300, 1030, Touch, 2);
        float before = engine.Scroll.OffsetY;
        host.Pointer(InputAction.Moved, 150, 220, 1040, Touch, 1);

        Assert.True(second.Handled);
        Assert.Equal(1f, engine.InputController.ZoomFactor);
        Assert.Equal(50, engine.Scroll.OffsetY - before, 2);
    }

    [Fact]
    public void ASecondFinger_DuringARowOrColumnDrag_IsIgnored()
    {
        var (engine, host) = Create();
        float y = engine.Style.HeaderHeight / 2;
        host.Pointer(InputAction.Pressed, 150, y, 1000, Touch, 1);
        host.Pointer(InputAction.Moved, 190, y, 1016, Touch, 1);
        host.Pointer(InputAction.Moved, 220, y, 1032, Touch, 1);
        Assert.True(engine.InputController.DragColumnIndex >= 0);

        host.Pointer(InputAction.Pressed, 300, 200, 1040, Touch, 2);
        host.Pointer(InputAction.Moved, 350, 200, 1050, Touch, 2);

        Assert.True(engine.InputController.DragColumnIndex >= 0);
        Assert.Equal(1f, engine.InputController.ZoomFactor);
        host.Pointer(InputAction.Released, 220, y, 1060, Touch, 1); // the drop still works
        Assert.Equal(-1, engine.InputController.DragColumnIndex);
    }

    [Fact]
    public void DisablingTheGrid_EndsThePinch()
    {
        var (engine, host) = Create();
        host.Pointer(InputAction.Pressed, 150, 250, 1000, Touch, 1);
        host.Pointer(InputAction.Pressed, 250, 250, 1010, Touch, 2);

        engine.IsEnabled = false;
        host.Pointer(InputAction.Moved, 350, 250, 1026, Touch, 2);
        Assert.Equal(1f, engine.InputController.ZoomFactor);

        engine.IsEnabled = true;
        host.Pointer(InputAction.Moved, 390, 250, 1042, Touch, 2);
        Assert.Equal(1f, engine.InputController.ZoomFactor);
    }

    // ── Editors, popups, scroll bars ──────────────────────────────

    [Theory]
    [InlineData(0.5f)]
    [InlineData(2f)]
    public void AnEditor_SitsOnItsCell_TakesTaps_AndSurvivesAZoom(float zoom)
    {
        var (engine, host) = Create(zoom: zoom);
        engine.Selection.CurrentCell = new CellPosition(2, 0);
        host.Key(KumikoKey.F2);
        host.Paint();
        var expected = new KumikoRect(0, engine.Style.HeaderHeight + 2 * engine.Style.RowHeight, 100, engine.Style.RowHeight);
        Assert.Equal(expected, engine.EditSession.ActiveEditor!.Bounds);

        Tap(host, 30 * zoom, (expected.Y + 10) * zoom); // inside the editor: it keeps editing
        Assert.True(engine.EditSession.IsEditing);

        Wheel(host, 50 * zoom, 10 * zoom, 1);
        host.Paint();
        Assert.True(engine.EditSession.IsEditing);
        Assert.Equal(expected.Y, engine.EditSession.ActiveEditor!.Bounds.Y, 2); // zoomed about the header: the same row

        Tap(host, 30 * engine.InputController.ZoomFactor, (expected.Y + 3.5f * engine.Style.RowHeight) * engine.InputController.ZoomFactor);
        Assert.False(engine.EditSession.IsEditing); // a tap on another row commits
        Assert.Equal(5, engine.Selection.CurrentCell.Row);
    }

    [Theory]
    [InlineData(0.75f)]
    [InlineData(1.25f)]
    public void AMenu_OpensAtThePointer_InsideTheZoomedViewport_AndTakesTheTap(float zoom)
    {
        var (engine, host) = Create(zoom: zoom);
        engine.InputController.IsColumnMenuEnabled = true;
        float x = 30 * zoom, y = engine.Style.HeaderHeight / 2 * zoom;

        host.Pointer(InputAction.Pressed, x, y, 1000, button: PointerButton.Secondary);
        host.Pointer(InputAction.Released, x, y, 1050, button: PointerButton.Secondary);
        host.Paint();

        var popup = engine.InputController.ActivePopup;
        Assert.NotNull(popup);
        Assert.Equal(30, popup.Bounds.X, 1);
        Assert.True(popup.Bounds.Right <= Width / zoom + 0.5f);

        Tap(host, Width - 5, Height - 5); // outside: closes it and reaches nothing below
        Assert.Null(engine.InputController.ActivePopup);
        Assert.False(engine.Selection.CurrentCell.IsValid);
    }

    [Theory]
    [InlineData(0.5f)]
    [InlineData(2f)]
    public void TheScrollBarThumb_DragsUnderTheMouse(float zoom)
    {
        var (engine, host) = Create(zoom: zoom);
        engine.Style.VerticalScrollBarVisibility = KumikoScrollBarVisibility.Always;
        host.Paint();
        var bar = ScrollBarGeometry.Compute(engine.Scroll, engine.Style, engine.Source.Columns, engine.Source).Vertical;
        float x = Width - 3 * zoom, y = (bar.ThumbStart + bar.ThumbLength / 2) * zoom;

        host.Pointer(InputAction.Pressed, x, y, 1000);
        host.Pointer(InputAction.Moved, x, Height * 2, 1016);
        Assert.Equal(engine.Scroll.MaxOffsetY, engine.Scroll.OffsetY, 1);
        host.Pointer(InputAction.Released, x, Height * 2, 1032);
        Assert.False(engine.Selection.CurrentCell.IsValid);
    }

    [Fact]
    public void CtrlWheel_DuringAThumbDrag_DoesNotZoom()
    {
        var (engine, host) = Create();
        engine.Style.VerticalScrollBarVisibility = KumikoScrollBarVisibility.Always;
        host.Paint();
        host.Pointer(InputAction.Pressed, Width - 3, engine.Style.HeaderHeight + 5, 1000);

        Wheel(host, 200, 200, 1);

        Assert.Equal(1f, engine.InputController.ZoomFactor);
    }
}
