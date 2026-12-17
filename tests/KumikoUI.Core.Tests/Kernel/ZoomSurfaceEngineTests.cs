using KumikoUI.Core.Input;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Tests.Kernel;

/// <summary>
/// A control that opts in to multi-pointer gestures (#448): a zoomable, pannable surface on the fake host. The host
/// forwards every pointer with its id; the control feeds them to a <see cref="KumikoGestureRecognizer"/>.
/// </summary>
public class ZoomSurfaceEngineTests
{
    private sealed class ZoomSurfaceEngine : IKumikoControlEngine, IKumikoGestureHandler
    {
        private readonly KumikoGestureRecognizer _gestures;
        private IKumikoEngineHost? _host;

        public ZoomSurfaceEngine() => _gestures = new KumikoGestureRecognizer(this);

        public float Zoom { get; private set; } = 1f;
        public float OffsetX { get; private set; }
        public float OffsetY { get; private set; }

        public KumikoColor BackgroundColor => KumikoColor.White;
        public bool IsEnabled { get; set; } = true;
        public bool AcceptsMultiplePointers => true;
        public bool NeedsFrames => _gestures.IsFlinging;
        public ITextInputSession? ActiveTextInput => null;
        public KumikoCursor Cursor => KumikoCursor.Default;
        public void Attach(IKumikoEngineHost host) => _host = host;
        public void Detach() => _host = null;
        public void Render(IDrawingContext context, float width, float height) { }
        public void HandleKey(KumikoKeyEventArgs e) { }
        public bool Tick(float frameIntervalMs) => _gestures.Tick(frameIntervalMs);

        public void HandlePointer(KumikoPointerEventArgs e)
        {
            if (_gestures.Process(e)) e.Handled = true;
            if (_gestures.IsFlinging) _host?.RequestFrames();
        }

        public void OnGesture(in KumikoGesture g)
        {
            switch (g.Kind)
            {
                case KumikoGestureKind.Pan:
                case KumikoGestureKind.Pinch:
                case KumikoGestureKind.Zoom:
                    // The content point under the previous focal point (focal - delta) ends under the new one, scaled
                    float zoom = Zoom * g.Scale;
                    OffsetX = g.FocalX - (g.FocalX - g.DeltaX - OffsetX) * g.Scale;
                    OffsetY = g.FocalY - (g.FocalY - g.DeltaY - OffsetY) * g.Scale;
                    Zoom = zoom;
                    _host?.InvalidateFrame();
                    break;
            }
        }
    }

    [Fact]
    public void APinch_ZoomsAboutItsFocalPoint()
    {
        var engine = new ZoomSurfaceEngine();
        var host = new FakeEngineHost(engine);
        host.Attach();

        host.Pointer(InputAction.Pressed, 100, 100, 1000, KumikoPointerDeviceType.Touch, pointerId: 1);
        host.Pointer(InputAction.Pressed, 200, 100, 1010, KumikoPointerDeviceType.Touch, pointerId: 2);
        var spread = host.Pointer(InputAction.Moved, 250, 100, 1026, KumikoPointerDeviceType.Touch, pointerId: 2);

        Assert.True(spread.Handled);
        Assert.Equal(1.5f, engine.Zoom, 4);
        // The content point that was under the first focal point (150) moved with the midpoint (175)
        Assert.Equal(175f, 150f * engine.Zoom + engine.OffsetX, 3);
    }

    [Fact]
    public void ATwoFingerFling_CoastsThroughTheHostsFrames()
    {
        var engine = new ZoomSurfaceEngine();
        var host = new FakeEngineHost(engine);
        host.Attach();
        var touch = KumikoPointerDeviceType.Touch;

        host.Pointer(InputAction.Pressed, 100, 300, 1000, touch, pointerId: 1);
        host.Pointer(InputAction.Pressed, 200, 300, 1001, touch, pointerId: 2);
        for (int i = 1; i <= 6; i++)
        {
            host.Pointer(InputAction.Moved, 100, 300f - 30f * i, 1000L + 16L * i, touch, pointerId: 1);
            host.Pointer(InputAction.Moved, 200, 300f - 30f * i, 1001L + 16L * i, touch, pointerId: 2);
        }
        host.Pointer(InputAction.Released, 100, 120, 1100, touch, pointerId: 1);
        float atRelease = engine.OffsetY;
        host.Pointer(InputAction.Released, 200, 120, 1101, touch, pointerId: 2);

        Assert.True(host.FramesRunning);
        Assert.InRange(host.RunFrames(), 2, 999);
        Assert.True(engine.OffsetY < atRelease);
        Assert.Equal(1f, engine.Zoom, 4);
    }

    [Fact]
    public void TheGrid_IgnoresASecondPointer_AsBefore()
    {
        var source = new KumikoUI.Core.Models.KumikoSource();
        source.SetColumns(new[] { new KumikoUI.Core.Models.KumikoColumn { Header = "N", PropertyName = "Length", Width = 100 } });
        source.SetItems(Enumerable.Range(0, 100).Select(i => new string('x', i % 9)).ToList());
        var engine = new KumikoGridEngine(source);
        var host = new FakeEngineHost(engine);
        host.Attach();
        host.Paint();
        var touch = KumikoPointerDeviceType.Touch;

        host.Pointer(InputAction.Pressed, 50, 200, 1000, touch, pointerId: 1);
        host.Pointer(InputAction.Pressed, 80, 200, 1005, touch, pointerId: 2);
        host.Pointer(InputAction.Moved, 80, 50, 1021, touch, pointerId: 2); // the second finger drags: ignored
        Assert.Equal(0, engine.Scroll.OffsetY);

        host.Pointer(InputAction.Moved, 50, 150, 1037, touch, pointerId: 1);
        host.Pointer(InputAction.Moved, 50, 100, 1053, touch, pointerId: 1);
        Assert.True(engine.Scroll.OffsetY > 0); // the first finger pans
    }
}
