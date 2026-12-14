using KumikoUI.Core.Input;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Rendering;
using SkiaSharp;
using SkiaSharp.Views.Maui;
using SkiaSharp.Views.Maui.Controls;

namespace KumikoUI.Maui.Tests;

/// <summary>
/// A second drawn control on MAUI (#451): <see cref="KumikoDrawnView"/> hosts an engine written against the public
/// kernel types only, through the same host kit base control as the grid.
/// </summary>
public class KumikoDrawnViewTests
{
    /// <summary>A colored surface: the color of the last press's half, cycled by Space; nothing grid-specific.</summary>
    private sealed class SwatchEngine : IKumikoControlEngine
    {
        public static readonly KumikoColor Left = new(200, 40, 40), Right = new(40, 80, 200);
        private readonly KumikoPaint _fill = new() { Color = Left };
        private IKumikoEngineHost? _host;
        private float _width;

        public int Renders { get; private set; }
        public (float W, float H) LastSize { get; private set; }
        public List<KumikoPointerEventArgs> Pointers { get; } = new();
        public KumikoColor Color => _fill.Color;
        public IKumikoEngineHost? Host => _host;

        public KumikoColor BackgroundColor => KumikoColor.White;
        public bool IsEnabled { get; set; } = true;
        public bool ClaimsPresses { get; set; } = true;
        public bool AcceptsMultiplePointers { get; init; }
        public bool NeedsFrames => false;
        public ITextInputSession? ActiveTextInput => null;
        public KumikoCursor Cursor => KumikoCursor.Hand;
        public void Attach(IKumikoEngineHost host) => _host = host;
        public void Detach() => _host = null;
        public bool Tick(float frameIntervalMs) => false;

        public void Render(IDrawingContext context, float width, float height)
        {
            Renders++;
            _width = width;
            LastSize = (width, height);
            context.FillRect(new KumikoRect(0, 0, width, height), _fill);
        }

        public void HandlePointer(KumikoPointerEventArgs e)
        {
            Pointers.Add(e);
            if (e.Action != InputAction.Pressed) return;
            _fill.Color = e.X < _width / 2 ? Left : Right;
            e.Handled = ClaimsPresses;
            _host?.InvalidateFrame();
        }

        public void HandleKey(KumikoKeyEventArgs e) { }
    }

    private static (KumikoDrawnView View, SwatchEngine Engine, SKCanvasView Canvas) Create(bool multiPointer = false)
    {
        var engine = new SwatchEngine { AcceptsMultiplePointers = multiPointer };
        var view = new KumikoDrawnView(engine, KumikoRenderMode.Software);
        var canvas = Assert.IsType<SKCanvasView>(((Grid)view.Content).Children[0]);
        canvas.Layout(new Rect(0, 0, 300, 200)); // 300 x 200 DIPs
        return (view, engine, canvas);
    }

    private static SKSurface Paint(SKCanvasView canvas, int width = 600, int height = 400)
    {
        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        var surface = SKSurface.Create(info);
        ((ISKCanvasView)canvas).OnPaintSurface(new SKPaintSurfaceEventArgs(surface, info));
        return surface;
    }

    private static SKColor Pixel(SKSurface surface, int x, int y)
    {
        using var image = surface.Snapshot();
        using var bitmap = SKBitmap.FromImage(image);
        return bitmap.GetPixel(x, y);
    }

    [Fact]
    public void ThePaint_DrawsTheEngineAtTheLogicalSize()
    {
        var (_, engine, canvas) = Create();

        using var surface = Paint(canvas); // 2 device pixels per DIP

        Assert.Equal(1, engine.Renders);
        Assert.Equal((300f, 200f), engine.LastSize);
        Assert.Equal(new SKColor(200, 40, 40), Pixel(surface, 10, 10));
    }

    [Fact]
    public void ATouch_ReachesTheEngineInLogicalUnits_WithItsPointerId()
    {
        var (_, engine, canvas) = Create();
        using var first = Paint(canvas);

        ((ISKCanvasView)canvas).OnTouch(new SKTouchEventArgs(7, SKTouchAction.Pressed, SKMouseButton.Left,
            SKTouchDeviceType.Touch, new SKPoint(500, 100), true));
        using var second = Paint(canvas);

        var press = Assert.Single(engine.Pointers);
        Assert.Equal(InputAction.Pressed, press.Action);
        Assert.Equal((250f, 50f), (press.X, press.Y));
        Assert.Equal(7, press.PointerId);
        Assert.Equal(KumikoPointerDeviceType.Touch, press.DeviceType);
        Assert.Equal(new SKColor(40, 80, 200), Pixel(second, 10, 10));
    }

    [Fact]
    public void ASecondFinger_IsForwardedWithItsOwnId()
    {
        var (_, engine, canvas) = Create();
        using var surface = Paint(canvas);

        ((ISKCanvasView)canvas).OnTouch(new SKTouchEventArgs(1, SKTouchAction.Pressed, SKMouseButton.Left,
            SKTouchDeviceType.Touch, new SKPoint(100, 100), true));
        ((ISKCanvasView)canvas).OnTouch(new SKTouchEventArgs(2, SKTouchAction.Pressed, SKMouseButton.Left,
            SKTouchDeviceType.Touch, new SKPoint(400, 100), true));

        Assert.Equal(new long[] { 1, 2 }, engine.Pointers.Select(p => p.PointerId));
    }

    private static bool Touch(SKCanvasView canvas, long id, SKTouchAction action, float x, float y)
    {
        var e = new SKTouchEventArgs(id, action, SKMouseButton.Left, SKTouchDeviceType.Touch, new SKPoint(x, y),
            action is SKTouchAction.Pressed or SKTouchAction.Moved);
        ((ISKCanvasView)canvas).OnTouch(e);
        return e.Handled;
    }

    [Fact]
    public void AnEngineThatAcceptsMultiplePointers_GetsAPinch_AsTwoCompleteSequences()
    {
        var (_, engine, canvas) = Create(multiPointer: true);
        using var surface = Paint(canvas); // 2 device pixels per DIP

        Touch(canvas, 1, SKTouchAction.Pressed, 200, 200);
        Touch(canvas, 2, SKTouchAction.Pressed, 400, 200);
        Touch(canvas, 2, SKTouchAction.Moved, 500, 200);
        Touch(canvas, 1, SKTouchAction.Released, 200, 200);
        Touch(canvas, 2, SKTouchAction.Moved, 500, 100);
        Touch(canvas, 2, SKTouchAction.Cancelled, 500, 100);

        Assert.Equal(new[]
        {
            (InputAction.Pressed, 1L, 100f, 100f), (InputAction.Pressed, 2L, 200f, 100f), (InputAction.Moved, 2L, 250f, 100f),
            (InputAction.Released, 1L, 100f, 100f), (InputAction.Moved, 2L, 250f, 50f), (InputAction.Cancelled, 2L, 250f, 50f),
        }, engine.Pointers.Select(p => (p.Action, p.PointerId, p.X, p.Y)));
    }

    [Fact]
    public void AnEngineThatAcceptsMultiplePointers_KeepsEveryTouch_EvenWhenItLeavesThePressUnhandled()
    {
        var (_, engine, canvas) = Create(multiPointer: true);
        using var surface = Paint(canvas);
        engine.ClaimsPresses = false;

        Assert.True(Touch(canvas, 1, SKTouchAction.Pressed, 200, 200));
        Assert.True(Touch(canvas, 2, SKTouchAction.Pressed, 400, 200));
    }

    [Fact]
    public void AnEngineThatDoesNotOptIn_DecidesItselfWhetherAPressIsHandled()
    {
        var (_, engine, canvas) = Create();
        using var surface = Paint(canvas);
        engine.ClaimsPresses = false;

        Assert.False(Touch(canvas, 1, SKTouchAction.Pressed, 200, 200));
    }

    [Fact]
    public void Disabling_TheView_CancelsThePointersDown()
    {
        var (view, engine, canvas) = Create(multiPointer: true);
        using var surface = Paint(canvas);
        Touch(canvas, 1, SKTouchAction.Pressed, 200, 200);
        Touch(canvas, 2, SKTouchAction.Pressed, 400, 200);

        view.IsEnabled = false;

        Assert.Equal(2, engine.Pointers.Count(p => p.Action == InputAction.Cancelled));
    }

    [Fact]
    public void TheView_IsTheEnginesHostOnlyWhileConnected()
    {
        var (view, engine, _) = Create();
        Assert.Null(engine.Host);

        view.Host.Attach();
        Assert.Same(view.Host, engine.Host);
        Assert.NotNull(view.Host.Clipboard);

        view.Host.Detach();
        Assert.Null(engine.Host);
    }

    [Fact]
    public void Disabling_TheView_DisablesTheEngine()
    {
        var (view, engine, _) = Create();

        view.IsEnabled = false;

        Assert.False(engine.IsEnabled);
    }
}
