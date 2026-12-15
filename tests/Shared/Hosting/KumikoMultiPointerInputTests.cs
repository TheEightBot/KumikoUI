using KumikoUI.Core.Input;

namespace KumikoUI.Hosting.Tests;

/// <summary>
/// Recorded pointer sequences through the translation every host uses for an engine that accepts multiple pointers
/// (#448), up to the gestures a <see cref="KumikoGestureRecognizer"/> raises. The sequences hold what the platforms
/// report, including a capture lost after every release (WinUI, Uno) and a cancel that names one finger (Android).
/// </summary>
public class KumikoMultiPointerInputTests
{
    private const KumikoPointerDeviceType Touch = KumikoPointerDeviceType.Touch;

    private sealed class ManualTimer : ILongPressTimer
    {
        private Action? _tick;
        public bool IsRunning => _tick != null;
        public void Start(TimeSpan interval, Action tick) => _tick = tick;
        public void Stop() => _tick = null;
        public void Elapse() { var t = _tick; _tick = null; t?.Invoke(); }
    }

    private sealed class Rig : IKumikoGestureHandler
    {
        private readonly KumikoMultiPointerInput _input;
        public KumikoGestureRecognizer Recognizer { get; }
        public ManualTimer Timer { get; } = new();
        public List<KumikoPointerEventArgs> Sent { get; } = new();
        public List<KumikoGesture> Gestures { get; } = new();
        public bool Dragging { get; set; }
        public KumikoMultiPointerInput Input => _input;

        public Rig()
        {
            Recognizer = new KumikoGestureRecognizer(this);
            _input = new KumikoMultiPointerInput(Timer, e =>
            {
                Sent.Add(e);
                if (Recognizer.Process(e)) e.Handled = true;
            }, () => Dragging);
        }

        public void OnGesture(in KumikoGesture gesture) => Gestures.Add(gesture);

        public bool Play(InputAction action, long id, float x, float y, long ms, KumikoPointerDeviceType device = Touch) =>
            _input.Dispatch(new KumikoPointerEventArgs
            {
                Action = action, PointerId = id, X = x, Y = y, TimestampMs = ms, DeviceType = device,
            }, canLongPress: device != KumikoPointerDeviceType.Mouse);

        public IEnumerable<(InputAction, long)> SentActions => Sent.Select(e => (e.Action, e.PointerId));
        public IEnumerable<KumikoGestureKind> Kinds => Gestures.Select(g => g.Kind);
    }

    [Fact]
    public void APinch_ReachesTheEngineAsTwoCompleteSequences_AndZooms()
    {
        var rig = new Rig();

        rig.Play(InputAction.Pressed, 11, 100, 100, 1000);
        rig.Play(InputAction.Pressed, 12, 200, 100, 1020);
        rig.Play(InputAction.Moved, 12, 250, 100, 1036);
        rig.Play(InputAction.Moved, 11, 50, 100, 1040);
        rig.Play(InputAction.Released, 12, 250, 100, 1300);
        rig.Play(InputAction.Released, 11, 50, 100, 1310);

        Assert.Equal(new[]
        {
            (InputAction.Pressed, 11L), (InputAction.Pressed, 12L), (InputAction.Moved, 12L), (InputAction.Moved, 11L),
            (InputAction.Released, 12L), (InputAction.Released, 11L),
        }, rig.SentActions);
        Assert.Equal(new[] { KumikoGestureKind.PinchStarted, KumikoGestureKind.Pinch, KumikoGestureKind.Pinch, KumikoGestureKind.Ended }, rig.Kinds);
        Assert.Equal(2f, rig.Gestures[1].Scale * rig.Gestures[2].Scale, 4);
        Assert.Equal(0, rig.Input.Count);
    }

    [Fact]
    public void ACaptureLostAfterARelease_DoesNotEndTheGestureOrTheFling()
    {
        var rig = new Rig();

        rig.Play(InputAction.Pressed, 1, 100, 300, 1000);
        rig.Play(InputAction.Pressed, 2, 200, 300, 1001);
        rig.Play(InputAction.Released, 2, 200, 300, 1010);
        Assert.False(rig.Play(InputAction.Cancelled, 2, 200, 300, 1010)); // PointerCaptureLost
        for (int i = 1; i <= 6; i++)
            rig.Play(InputAction.Moved, 1, 100, 300 - 30f * i, 1010 + 16L * i); // the finger left pans on
        rig.Play(InputAction.Released, 1, 100, 120, 1112);
        rig.Play(InputAction.Cancelled, 1, 100, 120, 1112); // PointerCaptureLost

        Assert.DoesNotContain(KumikoGestureKind.Cancelled, rig.Kinds);
        Assert.Equal(KumikoGestureKind.Fling, rig.Kinds.Last());
        Assert.True(rig.Recognizer.IsFlinging);
    }

    [Fact]
    public void ACancelOfOnePointer_CancelsThemAll_AndTheNextTouchStartsAfresh()
    {
        var rig = new Rig();

        rig.Play(InputAction.Pressed, 0, 100, 100, 1000);
        rig.Play(InputAction.Pressed, 1, 200, 100, 1010);
        Assert.True(rig.Play(InputAction.Cancelled, 0, 100, 100, 1020)); // ACTION_CANCEL names one pointer
        rig.Play(InputAction.Moved, 1, 210, 100, 1030); // nothing more comes of it

        Assert.Equal(0, rig.Input.Count);
        Assert.Equal(2, rig.Sent.Count(e => e.Action == InputAction.Cancelled));
        Assert.Single(rig.Kinds, KumikoGestureKind.Cancelled);
        Assert.Equal(InputAction.Cancelled, rig.Sent.Last().Action);

        Assert.True(rig.Input.IsFirstPress(0, Touch, 1500));
        rig.Play(InputAction.Pressed, 0, 100, 100, 1500);
        Assert.Equal(1, rig.Recognizer.PointerCount);
    }

    [Fact]
    public void APress_IsClaimedFromThePlatform_EvenWhenTheEngineLeavesIt()
    {
        var rig = new Rig();

        Assert.True(rig.Play(InputAction.Pressed, 1, 10, 10, 1000)); // not a gesture yet: iOS would drop the touch

        Assert.False(rig.Sent.Single().Handled);
        Assert.False(rig.Play(InputAction.Moved, 1, 12, 10, 1016)); // within the slop
    }

    [Fact]
    public void ASecondPointer_EndsTheLongPressOfTheFirst()
    {
        var rig = new Rig();

        rig.Play(InputAction.Pressed, 1, 100, 100, 1000);
        Assert.True(rig.Timer.IsRunning);
        rig.Play(InputAction.Pressed, 2, 200, 100, 1100);

        Assert.False(rig.Timer.IsRunning);
        Assert.False(rig.Input.NotifyHolding(100, 100));
        rig.Play(InputAction.Released, 1, 100, 100, 2000);
        Assert.Equal(InputAction.Released, rig.Sent.Last().Action); // not the cancel that ends a long press
    }

    [Fact]
    public void ALongPressThatFired_ThenBecomesAPinch_KeepsItsRelease()
    {
        var rig = new Rig();

        rig.Play(InputAction.Pressed, 1, 100, 100, 1000);
        rig.Timer.Elapse();
        rig.Play(InputAction.Pressed, 2, 200, 100, 1600);
        rig.Play(InputAction.Released, 1, 100, 100, 1700);

        Assert.DoesNotContain(InputAction.Cancelled, rig.Sent.Select(e => e.Action));
        Assert.DoesNotContain(KumikoGestureKind.Cancelled, rig.Kinds);
    }

    [Theory]
    [InlineData(false, InputAction.Cancelled)]
    [InlineData(true, InputAction.Released)] // a drag the long press started is dropped
    public void ALongPressOfOnePointer_FiresOnce_AndItsReleaseIsNoTap(bool dragging, InputAction expected)
    {
        var rig = new Rig { Dragging = dragging };

        rig.Play(InputAction.Pressed, 7, 100, 100, 1000);
        rig.Timer.Elapse();
        rig.Play(InputAction.Released, 7, 100, 100, 1600);

        Assert.Equal(new[] { (InputAction.Pressed, 7L), (InputAction.LongPress, 7L), (expected, 7L) }, rig.SentActions);
        Assert.Equal(Touch, rig.Sent[1].DeviceType);
    }

    [Fact]
    public void ADoubleTap_CountsOnPressAndRelease_ButNotAcrossTwoFingers()
    {
        var rig = new Rig();

        rig.Play(InputAction.Pressed, 1, 100, 100, 1000);
        rig.Play(InputAction.Released, 1, 100, 100, 1050);
        rig.Play(InputAction.Pressed, 2, 102, 100, 1200);
        rig.Play(InputAction.Released, 2, 102, 100, 1250);
        Assert.Equal(new[] { 1, 1, 2, 2 }, rig.Sent.Select(e => e.ClickCount));

        rig.Sent.Clear();
        rig.Play(InputAction.Pressed, 3, 100, 100, 5000);
        rig.Play(InputAction.Pressed, 4, 102, 100, 5050);
        rig.Play(InputAction.Released, 4, 102, 100, 5100);
        rig.Play(InputAction.Released, 3, 100, 100, 5110);
        rig.Play(InputAction.Pressed, 5, 100, 100, 5150);
        Assert.All(rig.Sent, e => Assert.Equal(1, e.ClickCount));
    }

    [Fact]
    public void APointerWhosePressNeverArrived_IsDropped()
    {
        var rig = new Rig();

        Assert.False(rig.Play(InputAction.Moved, 9, 10, 10, 1000));
        Assert.False(rig.Play(InputAction.Released, 9, 10, 10, 1010));

        Assert.Empty(rig.Sent);
    }

    [Fact]
    public void ALostRelease_IsCanceledByAMuchLaterPress_ARestingFingerIsNot()
    {
        var rig = new Rig();
        rig.Play(InputAction.Pressed, 1, 100, 100, 1000);

        rig.Play(InputAction.Pressed, 2, 200, 100, 1000 + KumikoMultiPointerInput.LostPointerMs); // a thumb at rest
        Assert.Equal(2, rig.Input.Count);

        rig.Play(InputAction.Pressed, 3, 50, 100, 20_000);
        Assert.Equal(1, rig.Input.Count);
        Assert.True(rig.Input.IsDown(3));
        Assert.Equal(2, rig.Sent.Count(e => e.Action == InputAction.Cancelled));
    }

    [Fact]
    public void AMousePress_IsAlwaysAlone()
    {
        var rig = new Rig();
        rig.Play(InputAction.Pressed, 1, 100, 100, 1000);

        rig.Play(InputAction.Pressed, 50, 200, 100, 1100, KumikoPointerDeviceType.Mouse);

        Assert.DoesNotContain(KumikoGestureKind.PinchStarted, rig.Kinds);
        Assert.Equal(1, rig.Input.Count);
    }

    [Fact]
    public void WheelHoverAndExit_PassThrough()
    {
        var rig = new Rig();

        bool handled = rig.Input.Dispatch(new KumikoPointerEventArgs
        {
            Action = InputAction.Scroll, ScrollDeltaY = 1, Modifiers = InputModifiers.Control, X = 10, Y = 20,
        }, canLongPress: false);
        Assert.False(rig.Play(InputAction.Hover, 1, 5, 5, 1000, KumikoPointerDeviceType.Mouse));

        Assert.True(handled);
        Assert.Equal(KumikoGestureKind.Zoom, Assert.Single(rig.Gestures).Kind);
        Assert.Equal(2, rig.Sent.Count);
    }

    [Fact]
    public void CancelAll_EndsEveryPointer()
    {
        var rig = new Rig();
        rig.Play(InputAction.Pressed, 1, 100, 100, 1000);
        rig.Play(InputAction.Pressed, 2, 200, 110, 1010);

        rig.Input.CancelAll(); // the control was disabled or unloaded

        Assert.Equal(0, rig.Input.Count);
        Assert.Equal(0, rig.Recognizer.PointerCount);
        Assert.Equal(new[] { 2L, 1L }, rig.Sent.Where(e => e.Action == InputAction.Cancelled).Select(e => e.PointerId));
    }

    [Fact]
    public void PointersBeyondTheLimit_AreIgnored()
    {
        var rig = new Rig();
        for (int i = 0; i < KumikoMultiPointerInput.MaxPointers; i++)
            rig.Play(InputAction.Pressed, i, 10f * i, 10, 1000L + i);

        Assert.False(rig.Play(InputAction.Pressed, 99, 10, 10, 1100));
        Assert.False(rig.Play(InputAction.Released, 99, 10, 10, 1110));
        Assert.Equal(KumikoMultiPointerInput.MaxPointers, rig.Sent.Count);
    }
}
