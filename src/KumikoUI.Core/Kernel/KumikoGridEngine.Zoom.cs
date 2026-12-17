using KumikoUI.Core.Input;
using KumikoUI.Core.Layout;
using KumikoUI.Core.Rendering;

namespace KumikoUI.Core.Kernel;

// The grid's content zoom (#412) as a view transform: the frame is drawn through one Scale, in a viewport of the
// control's size divided by the factor, and pointers are divided by it on the way in. The renderer, the input controller
// and the caches work in unzoomed grid units and know nothing of it.
public sealed partial class KumikoGridEngine
{
    // Keeps the recognizer's callback off the engine's public surface
    private sealed class ZoomGestureHandler(KumikoGridEngine engine) : IKumikoGestureHandler
    {
        public void OnGesture(in KumikoGesture gesture) => engine.OnZoomGesture(in gesture);
    }

    private KumikoGestureRecognizer? _gestures; // created by the first zoom gesture
    private bool _canScale = true; // false once a frame was drawn on a context that cannot scale
    private bool _pinching;
    private bool _zoomingAboutPoint;
    private float _pinchZoom; // the pinch's factor before the limits, so overshooting a limit has to be undone first
    private float _layoutZoom = 1f; // the factor the scroll viewport was last set for
    private float _controlWidth, _controlHeight;

    /// <summary>The factor in effect: 1 on a drawing context that cannot scale.</summary>
    /// <summary>What a length in the grid's units is multiplied with to get the control's units.</summary>
    internal float ContentZoom => Zoom;

    private float Zoom => _canScale ? InputController.ZoomFactor : 1f;

    bool IKumikoControlEngine.AcceptsMultiplePointers => InputController.AllowZoomGestures;

    // ── Frame ─────────────────────────────────────────────────────

    /// <summary>Sizes the scroll viewport for the frame and scales the context. True when the caller must restore it.</summary>
    private bool BeginZoomedFrame(IDrawingContext context, float width, float height)
    {
        _controlWidth = width;
        _controlHeight = height;
        var scaler = context as IVectorDrawingContext;
        _canScale = scaler != null || InputController.ZoomFactor == 1f;
        SetScrollViewport();

        float zoom = Zoom;
        if (zoom == 1f || scaler == null) return false;
        context.Save();
        scaler.Scale(zoom, zoom);
        return true;
    }

    private void SetScrollViewport()
    {
        float zoom = Zoom;
        Scroll.ViewportWidth = _controlWidth / zoom;
        Scroll.ViewportHeight = _controlHeight / zoom;
        if (zoom.Equals(_layoutZoom)) return;
        Scroll.BottomInset *= _layoutZoom / zoom; // what an on-screen keyboard covers is fixed in control units
        _layoutZoom = zoom;
    }

    // The offsets stay, so the first visible row and column do; zooming out near the end of the content clamps them
    private void OnZoomChanged()
    {
        if (_controlWidth <= 0 || _controlHeight <= 0) return; // before the first frame, which sizes everything
        SetScrollViewport();
        if (_zoomingAboutPoint) return;
        KumikoScroller.RefreshContentExtents(Scroll, Source, _style);
        Scroll.ClampOffset();
    }

    // ── Pointers ──────────────────────────────────────────────────

    /// <summary>The event in grid units: itself at a zoom of 1.</summary>
    private KumikoPointerEventArgs ToGridUnits(KumikoPointerEventArgs e)
    {
        float zoom = Zoom;
        if (zoom == 1f) return e;
        bool pixels = e.ScrollUnit == KumikoScrollUnit.Pixels; // a trackpad's deltas; notches count rows
        return new KumikoPointerEventArgs
        {
            X = e.X / zoom, Y = e.Y / zoom, Action = e.Action, Button = e.Button, Modifiers = e.Modifiers,
            PointerId = e.PointerId, DeviceType = e.DeviceType, ClickCount = e.ClickCount, TimestampMs = e.TimestampMs,
            ScrollDeltaX = pixels ? e.ScrollDeltaX / zoom : e.ScrollDeltaX,
            ScrollDeltaY = pixels ? e.ScrollDeltaY / zoom : e.ScrollDeltaY,
            ScrollUnit = e.ScrollUnit, Handled = e.Handled,
        };
    }

    /// <summary>
    /// Takes the events of a zoom gesture before the grid sees them. A single finger is only watched: the grid follows
    /// it as always until a second one makes the pair a pinch, which takes every finger until the last one lifts.
    /// </summary>
    private bool TryHandleZoomGesture(KumikoPointerEventArgs e)
    {
        // Turning the gestures off lets a pinch in progress finish; disabling the grid ends it
        if (!IsEnabled || (!_pinching && !InputController.AllowZoomGestures))
        {
            _pinching = false;
            if (_gestures is { PointerCount: > 0 }) _gestures.Reset();
            return false;
        }
        if (!float.IsFinite(e.X) || !float.IsFinite(e.Y)) return false;
        var gestures = _gestures ??= new KumikoGestureRecognizer(new ZoomGestureHandler(this));

        if (e.Action == InputAction.Scroll)
        {
            if ((e.Modifiers & (InputModifiers.Control | InputModifiers.Meta)) == 0 || InputController.IsDragBlockingZoom)
                return false;
            if (!gestures.Process(e)) return false;
            e.Handled = true; // at a limit too: the wheel does not turn into scrolling there
            FollowHoverAfterZoom(e);
            return true;
        }

        if (e.DeviceType != KumikoPointerDeviceType.Touch) return false;
        if (e.Action == InputAction.LongPress) return _pinching;
        if (e.Action is not (InputAction.Pressed or InputAction.Moved or InputAction.Released or InputAction.Cancelled))
            return false;

        bool taken = _pinching;
        gestures.Process(e);
        taken |= _pinching;
        if (gestures.PointerCount == 0)
        {
            _pinching = false;
            gestures.StopFling(); // the grid flings with its own scroller, and a pinch ends where the fingers leave it
        }
        if (taken) e.Handled = true;
        return taken;
    }

    // Other cells are under a still mouse now: its hover highlight and cursor follow, as they do when the wheel scrolls
    private void FollowHoverAfterZoom(KumikoPointerEventArgs e)
    {
        if (e.DeviceType == KumikoPointerDeviceType.Touch || InputController.IsPressInProgress) return;
        float zoom = Zoom;
        InputController.HandlePointer(new KumikoPointerEventArgs
        {
            X = e.X / zoom, Y = e.Y / zoom, Action = InputAction.Hover, Button = PointerButton.None,
            Modifiers = e.Modifiers, PointerId = e.PointerId, DeviceType = e.DeviceType, TimestampMs = e.TimestampMs,
        }, Scroll, Selection, _style, Source);
    }

    private void OnZoomGesture(in KumikoGesture gesture)
    {
        switch (gesture.Kind)
        {
            case KumikoGestureKind.PinchStarted:
                if (_pinching) return; // a finger replaced another one during the pinch
                if (InputController.IsDragBlockingZoom) return; // the second finger is ignored, as without zoom
                InputController.CancelPressForZoom(Scroll, Selection, _style, Source);
                _pinchZoom = InputController.ZoomFactor;
                _pinching = true;
                break;
            case KumikoGestureKind.Pinch when _pinching:
                _pinchZoom *= gesture.Scale;
                ZoomAbout(_pinchZoom, gesture.FocalX, gesture.FocalY, gesture.DeltaX, gesture.DeltaY);
                break;
            case KumikoGestureKind.Zoom:
                InputController.StopFlingForZoom();
                ZoomAbout(InputController.ZoomFactor * gesture.Scale, gesture.FocalX, gesture.FocalY, 0, 0);
                break;
            case KumikoGestureKind.Pan when _pinching: // one finger of the two is left
                ScrollTo(Scroll.OffsetX - gesture.DeltaX / Zoom, Scroll.OffsetY - gesture.DeltaY / Zoom);
                break;
        }
    }

    /// <summary>
    /// Zooms so the content that was under the focal point before it moved by the delta is under it now. Positions are
    /// in control units. Over the header or a frozen pane, which do not scroll, the rows or columns next to it stay put.
    /// </summary>
    private void ZoomAbout(float zoom, float focalX, float focalY, float deltaX, float deltaY)
    {
        float oldZoom = Zoom, oldX = Scroll.OffsetX, oldY = Scroll.OffsetY;
        _zoomingAboutPoint = true;
        // Limited here, so raising a limit later does not jump to where a pinch overshot it
        InputController.ZoomFactor = Math.Clamp(zoom, Math.Min(InputController.MinZoom, InputController.MaxZoom), InputController.MaxZoom);
        _zoomingAboutPoint = false;
        float newZoom = Zoom;

        var (paneLeft, paneWidth) = Renderer.ScrollingPane;
        float anchorX = (focalX - deltaX) / oldZoom, anchorY = (focalY - deltaY) / oldZoom;
        bool overColumns = anchorX >= paneLeft && anchorX < paneLeft + paneWidth;
        bool overRows = anchorY >= Renderer.RowViewport.ScrollingRowsTop;

        KumikoScroller.RefreshContentExtents(Scroll, Source, _style);
        ScrollTo(
            oldX + (overColumns ? anchorX - focalX / newZoom : -deltaX / newZoom),
            oldY + (overRows ? anchorY - focalY / newZoom : -deltaY / newZoom));
    }

    private void ScrollTo(float x, float y)
    {
        Scroll.ScrollTo(x, y);
        _host?.InvalidateFrame();
    }
}
