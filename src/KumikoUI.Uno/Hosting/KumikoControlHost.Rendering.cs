using System.Diagnostics;
using KumikoUI.SkiaSharp;
using KumikoUI.Uno.Rendering;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using SkiaSharp;

namespace KumikoUI.Uno;

/// <summary>
/// Rendering for a drawn control on Uno (#65, moved from <see cref="KumikoDataGrid"/> into the host kit by #452): the
/// drawing surface, the <c>CompositionTarget.Rendering</c> frame loop, the caret blink and DPI tracking.
/// </summary>
internal sealed partial class KumikoControlHost
{
    private static readonly long s_frameClockStart = Stopwatch.GetTimestamp();

    private readonly KumikoFrameScheduler _frames = new();
    private IKumikoSurface _surface = null!; // created by InitializeSurface from the constructor
    private KumikoSurfaceRenderer? _surfaceRenderer;
    private EventHandler<object>? _renderingHandler;
    private bool _frameLoopSubscribed;

    private XamlRoot? _observedXamlRoot;
    private double _rasterizationScale;

    private DispatcherTimer? _caretBlinkTimer;
    private long _caretBlinkStart;

    /// <summary>The surface the control draws on now: hardware or software, never <see cref="KumikoRenderMode.Auto"/>.</summary>
    public KumikoRenderMode ActiveRenderMode => _surface.Mode;

    /// <summary>The surface's element: the origin pointer positions are read against.</summary>
    public UIElement SurfaceElement => _surface.Element;

    // ── Surface lifecycle ─────────────────────────────────────────

    /// <summary>Creates the surface for <paramref name="mode"/>. Called once from the constructor.</summary>
    private void InitializeSurface(KumikoRenderMode mode)
    {
        _surfaceRenderer = RenderFrame;
        _renderingHandler = OnCompositionTargetRendering;
        ApplyRenderMode(mode);
    }

    /// <summary>Creates (or swaps to) the surface for <paramref name="requested"/> and redraws.</summary>
    public void ApplyRenderMode(KumikoRenderMode requested)
    {
        var mode = KumikoSurfaceFactory.Resolve(requested, KumikoSurfaceFactory.IsHardwareSupported);
        if (_surface is not null && _surface.Mode == mode) return;

        if (_surface is not null)
        {
            _surface.Detach();
            _root.Children.Remove(_surface.Element);
        }

        _surface = KumikoSurfaceFactory.Create(mode);
        // Index 0: below the keyboard proxy, which must stay on top in the z-order.
        _root.Children.Insert(0, _surface.Element);
        _surface.Attach(_surfaceRenderer!);
        _frames.DeferInvalidation = _surface.PaintsOnInvalidate;
        _owner.OnActiveRenderModeChanged();
        RequestRedraw();
    }

    /// <summary>Called from <c>OnLoaded</c>: resumes drawing, DPI tracking and any pending frame work.</summary>
    private void AttachSurface()
    {
        _surface.Attach(_surfaceRenderer!);
        AttachXamlRoot();
        if (_frames.Attach())
            SubscribeFrameLoop();
        // Re-render with the current DPI now that we are in the visual tree.
        RequestRedraw();
    }

    /// <summary>
    /// Called from <c>OnUnloaded</c>: stops the frame loop, the caret timer and DPI tracking and releases the
    /// surface's renderer callback, so nothing static (the frame callback) roots this control.
    /// </summary>
    private void DetachSurface()
    {
        if (_frames.Detach())
            UnsubscribeFrameLoop();
        StopCursorBlinkTimer();
        DetachXamlRoot();
        _surface.Detach();
    }

    // ── Drawing ───────────────────────────────────────────────────

    /// <summary>
    /// Draws one frame. Both surfaces hand over a canvas in logical units (DIPs) and their logical size, so the
    /// renderer is fed logical units as on MAUI.
    /// </summary>
    private void RenderFrame(SKCanvas canvas, float width, float height)
    {
        // Paint the background over what is below (never Clear: on the hardware surface the canvas is the window's).
        var bg = _engine.BackgroundColor;
        if (bg.A > 0)
            canvas.DrawColor(new SKColor(bg.R, bg.G, bg.B, bg.A), SKBlendMode.SrcOver);

        using var drawingContext = ResourceCache.CreateContext(canvas);
        // The engine asks for frames itself when the frame starts a transition (KumikoGridEngine.Render)
        _engine.Render(drawingContext, width, height);
        _owner.OnFrameRendered();
    }

    /// <summary>
    /// Requests a redraw of the whole control; requests coalesce into one paint per frame. UI thread only — see
    /// <see cref="InvalidateFrame"/> for any thread.
    /// </summary>
    public void RequestRedraw()
    {
        switch (_frames.RequestRedraw())
        {
            case KumikoRedrawAction.InvalidateNow:
                _surface.Invalidate();
                break;
            case KumikoRedrawAction.StartFrameLoop:
                SubscribeFrameLoop();
                break;
        }
    }

    // ── Frame loop (CompositionTarget.Rendering) ──────────────────

    /// <summary>
    /// Starts stepping the inertial scroller, edge autoscroll, the editor's animation and Core's transitions once per
    /// frame (a fling began on release or cancel, a row drag holds the pointer at an edge, a group slides open).
    /// </summary>
    public void StartInertialScroll()
    {
        if (_frames.StartAnimation())
            SubscribeFrameLoop();
    }

    private void SubscribeFrameLoop()
    {
        if (_frameLoopSubscribed) return;
        _frameLoopSubscribed = true;
        CompositionTarget.Rendering += _renderingHandler;
    }

    private void UnsubscribeFrameLoop()
    {
        if (!_frameLoopSubscribed) return;
        _frameLoopSubscribed = false;
        CompositionTarget.Rendering -= _renderingHandler;
    }

    /// <summary>
    /// One frame: advance the fling by the time since the previous frame, paint a deferred redraw once, and stop the
    /// loop when nothing is left to do. Allocation-free.
    /// </summary>
    private void OnCompositionTargetRendering(object? sender, object e)
    {
        if (!_frameLoopSubscribed) return;

        TimeSpan now = e is RenderingEventArgs args
            ? args.RenderingTime
            : Stopwatch.GetElapsedTime(s_frameClockStart);
        float frameMs = _frames.BeginFrame(now);

        // The engine steps its time-based work (a fling, edge autoscroll, an editor's animation, transitions) and asks
        // for a redraw itself when something moved; the loop stops once nothing moves.
        if (_frames.IsAnimating && !_engine.Tick(frameMs))
            _frames.StopAnimation();

        if (_frames.TakePendingRedraw())
            _surface.Invalidate();

        if (_frames.EndFrame())
            UnsubscribeFrameLoop();
    }

    // ── Caret blink ───────────────────────────────────────────────

    /// <summary>
    /// Starts redrawing at the caret's blink transitions while an editor or a filter popup's search box has focus.
    /// The blink restarts with the editor's focus, so the schedule restarts too.
    /// </summary>
    public void StartCursorBlinkTimer()
    {
        if (_caretBlinkTimer is null)
        {
            _caretBlinkTimer = new DispatcherTimer();
            _caretBlinkTimer.Tick += OnCaretBlinkTick;
        }

        _caretBlinkTimer.Stop();
        _caretBlinkStart = Stopwatch.GetTimestamp();
        _caretBlinkTimer.Interval = TimeSpan.FromMilliseconds(KumikoCaretBlink.DelayToNextTransition(0));
        _caretBlinkTimer.Start();
    }

    public void StopCursorBlinkTimer() => _caretBlinkTimer?.Stop();

    private void OnCaretBlinkTick(object? sender, object e)
    {
        if (!_owner.CaretShouldBlink)
        {
            StopCursorBlinkTimer();
            return;
        }

        RequestRedraw();

        // Re-arm for just after the next transition, measured from the blink's start so drift does not build
        // up. Stop/Start so the new interval applies to this very wait on every platform.
        var timer = _caretBlinkTimer!;
        long elapsedMs = (long)Stopwatch.GetElapsedTime(_caretBlinkStart).TotalMilliseconds;
        timer.Stop();
        timer.Interval = TimeSpan.FromMilliseconds(KumikoCaretBlink.DelayToNextTransition(elapsedMs));
        timer.Start();
    }

    // ── DPI ───────────────────────────────────────────────────────

    private void AttachXamlRoot()
    {
        var root = _owner.View.XamlRoot;
        if (ReferenceEquals(root, _observedXamlRoot)) return;
        DetachXamlRoot();
        if (root is null) return;

        _observedXamlRoot = root;
        _rasterizationScale = root.RasterizationScale;
        root.Changed += OnXamlRootChanged;
    }

    private void DetachXamlRoot()
    {
        if (_observedXamlRoot is null) return;
        _observedXamlRoot.Changed -= OnXamlRootChanged;
        _observedXamlRoot = null;
    }

    /// <summary>
    /// The window moved to a display with another scale (or the scale setting changed): redraw at the new
    /// resolution. Size and visibility changes also raise <c>Changed</c>; the surfaces redraw on their own resize.
    /// </summary>
    private void OnXamlRootChanged(XamlRoot sender, XamlRootChangedEventArgs args)
    {
        double scale = sender.RasterizationScale;
        if (!KumikoSurfaceMetrics.ScaleChanged(_rasterizationScale, scale)) return;
        _rasterizationScale = scale;
        RequestRedraw();
    }
}
