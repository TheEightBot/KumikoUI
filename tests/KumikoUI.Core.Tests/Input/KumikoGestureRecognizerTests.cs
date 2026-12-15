using KumikoUI.Core.Input;

namespace KumikoUI.Core.Tests.Input;

/// <summary>Recorded pointer sequences driven through <see cref="KumikoGestureRecognizer"/> (#448).</summary>
public class KumikoGestureRecognizerTests
{
    private sealed class Log : IKumikoGestureHandler
    {
        public List<KumikoGesture> Gestures { get; } = new();
        public IEnumerable<KumikoGestureKind> Kinds => Gestures.Select(g => g.Kind);
        public void OnGesture(in KumikoGesture gesture) => Gestures.Add(gesture);
        public KumikoGesture Last(KumikoGestureKind kind) => Gestures.Last(g => g.Kind == kind);
    }

    private static (KumikoGestureRecognizer R, Log Log) Create()
    {
        var log = new Log();
        return (new KumikoGestureRecognizer(log), log);
    }

    private static bool Feed(KumikoGestureRecognizer r, InputAction action, long id, float x, float y, long t,
        float wheel = 0, InputModifiers modifiers = InputModifiers.None, KumikoScrollUnit unit = KumikoScrollUnit.Notches) =>
        r.Process(new KumikoPointerEventArgs
        {
            Action = action, PointerId = id, X = x, Y = y, TimestampMs = t, ScrollDeltaY = wheel, Modifiers = modifiers,
            ScrollUnit = unit, DeviceType = KumikoPointerDeviceType.Touch,
        });

    [Fact]
    public void ATap_IsNotAGesture()
    {
        var (r, log) = Create();

        Assert.False(Feed(r, InputAction.Pressed, 1, 100, 100, 1000));
        Assert.False(Feed(r, InputAction.Moved, 1, 103, 102, 1016));
        Assert.False(Feed(r, InputAction.Released, 1, 103, 102, 1032));

        Assert.Empty(log.Gestures);
    }

    [Fact]
    public void OneFinger_PansPastTheSlop_ThenEndsWhenItRestsBeforeLifting()
    {
        var (r, log) = Create();

        Feed(r, InputAction.Pressed, 1, 100, 100, 1000);
        Feed(r, InputAction.Moved, 1, 100, 112, 1016); // past the 8 px slop: starts, and moves by what is past it
        Feed(r, InputAction.Moved, 1, 100, 132, 1032);
        Feed(r, InputAction.Moved, 1, 90, 142, 1048);
        Feed(r, InputAction.Released, 1, 90, 142, 2000); // rested: no fling

        Assert.Equal(new[] { KumikoGestureKind.PanStarted, KumikoGestureKind.Pan, KumikoGestureKind.Pan, KumikoGestureKind.Pan,
            KumikoGestureKind.Ended }, log.Kinds);
        Assert.Equal(4, log.Gestures[1].DeltaY, 3);
        Assert.Equal(20, log.Gestures[2].DeltaY);
        Assert.Equal((-10f, 10f), (log.Gestures[3].DeltaX, log.Gestures[3].DeltaY));
        Assert.False(r.IsFlinging);
    }

    [Fact]
    public void AFirstMoveFarPastTheSlop_PansByTheTravelLessTheSlop()
    {
        var (r, log) = Create();

        Feed(r, InputAction.Pressed, 1, 100, 100, 1000);
        Feed(r, InputAction.Moved, 1, 136, 148, 1016); // 60 px at once, on both axes
        Feed(r, InputAction.Moved, 1, 136, 178, 1032);

        Assert.Equal(new[] { KumikoGestureKind.PanStarted, KumikoGestureKind.Pan, KumikoGestureKind.Pan }, log.Kinds);
        Assert.Equal(0, log.Gestures[0].DeltaY);
        Assert.Equal(36f * 52 / 60, log.Gestures[1].DeltaX, 3);
        Assert.Equal(48f * 52 / 60, log.Gestures[1].DeltaY, 3);
        Assert.Equal((0f, 30f), (log.Gestures[2].DeltaX, log.Gestures[2].DeltaY));
    }

    [Fact]
    public void ReleasingWhileMoving_Flings_AndTickCoastsInTheSameDirectionUntilItStops()
    {
        var (r, log) = Create();
        Feed(r, InputAction.Pressed, 1, 100, 300, 1000);
        for (int i = 1; i <= 6; i++) Feed(r, InputAction.Moved, 1, 100, 300f - 30f * i, 1000L + 16L * i);

        Assert.True(Feed(r, InputAction.Released, 1, 100, 120, 1100));

        var fling = log.Last(KumikoGestureKind.Fling);
        Assert.True(fling.VelocityY < -500, $"velocity {fling.VelocityY}");
        Assert.True(r.IsFlinging);
        int frames = 0;
        float travelled = 0;
        while (r.Tick(16) && frames < 2000) frames++;
        foreach (var g in log.Gestures.SkipWhile(g => g.Kind != KumikoGestureKind.Fling).Where(g => g.Kind == KumikoGestureKind.Pan))
            travelled += g.DeltaY;
        Assert.True(travelled < -50, $"travelled {travelled}");
        Assert.Equal(KumikoGestureKind.Ended, log.Gestures[^1].Kind);
        Assert.InRange(frames, 2, 1999);
    }

    [Fact]
    public void APressCatchesAFling()
    {
        var (r, log) = Create();
        Feed(r, InputAction.Pressed, 1, 100, 300, 1000);
        for (int i = 1; i <= 6; i++) Feed(r, InputAction.Moved, 1, 100, 300f - 30f * i, 1000L + 16L * i);
        Feed(r, InputAction.Released, 1, 100, 120, 1100);

        Feed(r, InputAction.Pressed, 2, 100, 200, 1200);

        Assert.False(r.IsFlinging);
        Assert.Equal(KumikoGestureKind.Ended, log.Gestures[^1].Kind);
    }

    [Fact]
    public void TwoFingers_PinchAboutTheirMidpoint_AndPanTogether()
    {
        var (r, log) = Create();
        Feed(r, InputAction.Pressed, 1, 100, 200, 1000);
        Assert.True(Feed(r, InputAction.Pressed, 2, 200, 200, 1010));

        var started = log.Last(KumikoGestureKind.PinchStarted);
        Assert.Equal((150f, 200f), (started.FocalX, started.FocalY));
        Assert.Equal(2, started.PointerCount);

        Feed(r, InputAction.Moved, 2, 300, 200, 1026); // spread: 100 → 200 apart, midpoint 150 → 200
        var spread = log.Last(KumikoGestureKind.Pinch);
        Assert.Equal(2f, spread.Scale, 4);
        Assert.Equal((200f, 200f), (spread.FocalX, spread.FocalY));
        Assert.Equal(50f, spread.DeltaX, 4);

        Feed(r, InputAction.Moved, 1, 100, 240, 1042); // two-finger pan down: first finger
        Feed(r, InputAction.Moved, 2, 300, 240, 1058); // second finger: same distance again, midpoint down 40
        var steps = log.Gestures.TakeLast(2).ToList();
        Assert.All(steps, g => Assert.Equal(KumikoGestureKind.Pinch, g.Kind));
        Assert.Equal(1f, steps[0].Scale * steps[1].Scale, 4); // the distance is back where it was
        Assert.Equal(40f, steps[0].DeltaY + steps[1].DeltaY, 4);

        Feed(r, InputAction.Moved, 2, 150, 240, 1074); // pinch in: 200 → 50 apart
        Assert.Equal(0.25f, log.Last(KumikoGestureKind.Pinch).Scale, 4);
    }

    [Fact]
    public void LiftingOneOfTwoFingers_PansOnWithTheOtherWithoutAJump()
    {
        var (r, log) = Create();
        Feed(r, InputAction.Pressed, 1, 100, 200, 1000);
        Feed(r, InputAction.Pressed, 2, 200, 200, 1010);
        Feed(r, InputAction.Moved, 2, 250, 200, 1026);

        Feed(r, InputAction.Released, 1, 100, 200, 1042);
        Feed(r, InputAction.Moved, 2, 250, 230, 1058);

        var pan = log.Gestures[^1];
        Assert.Equal(KumikoGestureKind.Pan, pan.Kind);
        Assert.Equal((0f, 30f), (pan.DeltaX, pan.DeltaY));
        Assert.Equal(1, pan.PointerCount);
    }

    [Fact]
    public void AThirdFinger_TakesNoPart_UntilItReplacesALiftedOne()
    {
        var (r, log) = Create();
        Feed(r, InputAction.Pressed, 1, 100, 200, 1000);
        Feed(r, InputAction.Pressed, 2, 200, 200, 1010);
        Feed(r, InputAction.Pressed, 3, 400, 400, 1020);
        int before = log.Gestures.Count;

        Feed(r, InputAction.Moved, 3, 500, 500, 1036);
        Assert.Equal(before, log.Gestures.Count);
        Assert.Equal(3, r.PointerCount);

        Feed(r, InputAction.Released, 1, 100, 200, 1052); // finger 3 now pairs with finger 2
        var restarted = log.Last(KumikoGestureKind.PinchStarted);
        Assert.Equal((350f, 350f), (restarted.FocalX, restarted.FocalY));
    }

    [Fact]
    public void Wheel_PansByNotchesOrPixels()
    {
        var (r, log) = Create();

        Assert.True(Feed(r, InputAction.Scroll, 0, 50, 60, 1000, wheel: -2));
        Assert.True(Feed(r, InputAction.Scroll, 0, 50, 60, 1016, wheel: 30, unit: KumikoScrollUnit.Pixels));

        Assert.Equal(-96f, log.Gestures[0].DeltaY); // 2 notches of 48 px
        Assert.Equal(30f, log.Gestures[1].DeltaY);
        Assert.All(log.Gestures, g => Assert.Equal(KumikoGestureKind.Pan, g.Kind));
    }

    [Theory]
    [InlineData(InputModifiers.Control)]
    [InlineData(InputModifiers.Meta)]
    public void CtrlOrCommandWheel_ZoomsAboutThePointer(InputModifiers modifier)
    {
        var (r, log) = Create();

        Feed(r, InputAction.Scroll, 0, 120, 80, 1000, wheel: 1, modifiers: modifier);
        Feed(r, InputAction.Scroll, 0, 120, 80, 1016, wheel: -2, modifiers: modifier);

        var zoomIn = log.Gestures[0];
        Assert.Equal(KumikoGestureKind.Zoom, zoomIn.Kind);
        Assert.Equal((120f, 80f), (zoomIn.FocalX, zoomIn.FocalY));
        Assert.Equal(1.1f, zoomIn.Scale, 4);
        Assert.Equal(1f / (1.1f * 1.1f), log.Gestures[1].Scale, 4);
    }

    [Fact]
    public void Cancel_EndsTheGesture_AndForgetsThePointers()
    {
        var (r, log) = Create();
        Feed(r, InputAction.Pressed, 1, 100, 100, 1000);
        Feed(r, InputAction.Pressed, 2, 200, 100, 1010);

        Assert.True(Feed(r, InputAction.Cancelled, 1, 100, 100, 1020));

        Assert.Equal(KumikoGestureKind.Cancelled, log.Gestures[^1].Kind);
        Assert.Equal(0, r.PointerCount);
        Assert.False(r.IsActive);
    }

    [Fact]
    public void ACancelOfAPointerThatIsUp_DoesNotStopTheFling()
    {
        var (r, log) = Create();
        Feed(r, InputAction.Pressed, 1, 100, 300, 1000);
        for (int i = 1; i <= 6; i++) Feed(r, InputAction.Moved, 1, 100, 300 - 30f * i, 1000 + 16L * i);
        Feed(r, InputAction.Released, 1, 100, 120, 1100);

        Assert.False(Feed(r, InputAction.Cancelled, 1, 100, 120, 1100)); // the capture the release gave up

        Assert.True(r.IsFlinging);
        Assert.DoesNotContain(KumikoGestureKind.Cancelled, log.Kinds);
    }

    [Fact]
    public void HoverMovesAndUnknownPointers_AreIgnored()
    {
        var (r, log) = Create();

        Assert.False(Feed(r, InputAction.Hover, 0, 10, 10, 1000));
        Assert.False(Feed(r, InputAction.Moved, 7, 10, 10, 1000));
        Assert.False(Feed(r, InputAction.Released, 7, 10, 10, 1000));

        Assert.Empty(log.Gestures);
    }

    [Fact]
    public void ProcessingAndTicking_AllocateNothing()
    {
        var handler = new CountingHandler();
        var r = new KumikoGestureRecognizer(handler);
        var press1 = new KumikoPointerEventArgs { Action = InputAction.Pressed, PointerId = 1, X = 100, Y = 100, TimestampMs = 1 };
        var press2 = new KumikoPointerEventArgs { Action = InputAction.Pressed, PointerId = 2, X = 200, Y = 100, TimestampMs = 2 };
        var move = new KumikoPointerEventArgs { Action = InputAction.Moved, PointerId = 2, X = 260, Y = 140, TimestampMs = 3 };
        var lift1 = new KumikoPointerEventArgs { Action = InputAction.Released, PointerId = 1, X = 100, Y = 100, TimestampMs = 4 };
        var lift2 = new KumikoPointerEventArgs { Action = InputAction.Released, PointerId = 2, X = 260, Y = 140, TimestampMs = 5 };
        void Round() { r.Process(press1); r.Process(press2); r.Process(move); r.Process(lift1); r.Process(lift2); r.Tick(16); r.Reset(); }
        for (int i = 0; i < 10; i++) Round();

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) Round();

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(handler.Count > 0);
    }

    private sealed class CountingHandler : IKumikoGestureHandler
    {
        public int Count;
        public void OnGesture(in KumikoGesture gesture) => Count++;
    }
}
