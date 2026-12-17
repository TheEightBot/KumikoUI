using System.Diagnostics;
using KumikoUI.Core.Input;
using KumikoUI.Uno.Input;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;

namespace KumikoUI.Uno;

/// <summary>
/// Pointer input for a drawn control on Uno (UNO-04, moved from <see cref="KumikoDataGrid"/> into the host kit by #452):
/// the owner's routed pointer and holding events, adapted to Core's <see cref="KumikoPointerEventArgs"/> and sent to the
/// engine, every pointer with its id. A fling hands over to the frame loop in <c>KumikoControlHost.Rendering.cs</c>.
/// </summary>
/// <remarks>
/// <para>
/// Coordinates: <see cref="PointerPoint.Position"/> from <c>GetCurrentPoint(PointerOrigin)</c> is in logical
/// DIPs relative to the drawing surface — the same space and origin the renderer draws in — so hit-testing
/// aligns at every display scale with no extra conversion (unlike MAUI, which divides <c>SKTouch.Location</c>
/// by the canvas scale), and stays aligned if the surface is ever inset from the control (UNO-18).
/// </para>
/// <para>
/// Handlers are attached in <see cref="AttachPointerHandlers"/> (from <see cref="Attach"/>, on the owner's
/// <c>Loaded</c>) and fully removed in <see cref="DetachPointerHandlers"/> (from <see cref="Detach"/>); the frame loop
/// and the caret timer are stopped then too, so nothing roots the page across navigation.
/// </para>
/// </remarks>
internal sealed partial class KumikoControlHost
{
    // ── Double-tap detection (WinUI pointer args carry no click count) ──
    // WinUI's DoubleTapped routed event fires *after* the second press/release pair, which is too
    // late to stamp ClickCount on that release (and would mis-count a later third click). So we
    // detect it on Pressed via press timing + distance and carry it to the matching Released so
    // both report ClickCount=2 — exactly how the MAUI control does it in OnCanvasTouch.
    private KumikoTapTracker _tapTracker;
    private int _pendingClickCount = 1;

    // ── Pointer identity (UNO-19) ──
    // The pointer whose press is in progress, and when it was last heard from. Core ignores a second finger by
    // PointerId; the host also keeps it out of its own press bookkeeping (click count, keyboard focus). A press
    // after the pressed pointer has been silent for a second takes over, in case its release was lost (as Core).
    private uint? _pressedPointerId;
    private long _pressedPointerLastMs;
    private const long StalePointerMs = 1000;

    // ── Long press (UNO-13) ──
    // A 500 ms / 15 px timer started on a touch or pen press, as in the MAUI host. WinUI's Holding event is only a
    // fallback (touch only, and not raised on every head); the tracker fires once per press from whichever comes first
    // and swallows the release that ends it, so a long press on a Boolean cell toggles once and does not raise RowTapped.
    private KumikoLongPressTracker? _longPress;
    private KumikoPointerDeviceType _pressedDeviceType;

    private KumikoLongPressTracker LongPress => _longPress ??= new KumikoLongPressTracker(new DispatcherLongPressTimer(), OnLongPressFired);

    /// <summary>Subscribes the owner's pointer and holding events. Idempotent.</summary>
    private void AttachPointerHandlers()
    {
        var view = _owner.View;
        view.PointerPressed -= OnPointerPressed; view.PointerPressed += OnPointerPressed;
        view.PointerMoved -= OnPointerMoved; view.PointerMoved += OnPointerMoved;
        view.PointerReleased -= OnPointerReleased; view.PointerReleased += OnPointerReleased;
        view.PointerCanceled -= OnPointerCanceled; view.PointerCanceled += OnPointerCanceled;
        view.PointerCaptureLost -= OnPointerCaptureLost; view.PointerCaptureLost += OnPointerCaptureLost;
        view.PointerWheelChanged -= OnPointerWheelChanged; view.PointerWheelChanged += OnPointerWheelChanged;
        view.PointerExited -= OnPointerExited; view.PointerExited += OnPointerExited;

        // Holding (touch long-press) is a fallback for the long-press timer. Click count is derived from press
        // timing in OnPointerPressed, not the DoubleTapped routed event (which fires too late to stamp).
        view.Holding -= OnHolding; view.Holding += OnHolding;
        view.IsHoldingEnabled = true;
    }

    /// <summary>Removes what <see cref="AttachPointerHandlers"/> subscribed.</summary>
    private void DetachPointerHandlers()
    {
        var view = _owner.View;
        view.PointerPressed -= OnPointerPressed;
        view.PointerMoved -= OnPointerMoved;
        view.PointerReleased -= OnPointerReleased;
        view.PointerCanceled -= OnPointerCanceled;
        view.PointerCaptureLost -= OnPointerCaptureLost;
        view.PointerWheelChanged -= OnPointerWheelChanged;
        view.PointerExited -= OnPointerExited;
        view.Holding -= OnHolding;
        _longPress?.Reset();
    }

    // ── Pointer event handlers ───────────────────────────────────

    private void OnPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        // A disabled grid takes no input: no capture, no focus, nothing for Core.
        if (!_engine.IsEnabled) return;

        var point = e.GetCurrentPoint(PointerOrigin);

        // A mouse press that names no button is not a click (Uno's X11 host raises a wheel notch this way, F11): no
        // capture, no click count, no focus change and nothing for Core, so no gesture starts.
        if (IsUnnamedMousePress(e, point, InputAction.Pressed)) return;
        if (TryPressMultiPointer(e, point)) return;

        // A second finger while one is down: Core ignores it (and marks it handled); it must not touch the click
        // count or the focus of the press in progress.
        long nowMs = ToMillis(point.Timestamp);
        if (_pressedPointerId is { } pressed && pressed != e.Pointer.PointerId &&
            nowMs - _pressedPointerLastMs <= StalePointerMs)
        {
            DispatchPointer(e, point, InputAction.Pressed);
            return;
        }
        _pressedPointerId = e.Pointer.PointerId;
        _pressedPointerLastMs = nowMs;

        // Capture so drags (resize / reorder / pan / selection) keep tracking outside our bounds.
        _owner.View.CapturePointer(e.Pointer);
        bool touch = e.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Touch;
        _owner.OnPointerPressing(touch); // before the engine sees the press: an edit it starts may read it

        // Double-tap heuristic: detect on Pressed (time + distance from the previous tap) and carry
        // the count to the matching Released so both report ClickCount=2 (mirrors MAUI's OnCanvasTouch).
        int clickCount = _tapTracker.RegisterPress(nowMs, (float)point.Position.X, (float)point.Position.Y);
        _pendingClickCount = clickCount;

        DispatchPointer(e, point, InputAction.Pressed, clickCount);
        _pressedDeviceType = PointerMapping.ToDeviceType(e.Pointer.PointerDeviceType);
        if (_pressedDeviceType != KumikoPointerDeviceType.Mouse) // a mouse long-presses with the right button instead
            LongPress.Press(e.Pointer.PointerId, (float)point.Position.X, (float)point.Position.Y);
        // The owner decides what a press means for the keyboard, after the engine handled it so it wins over a focus
        // change made meanwhile (the grid focuses its hidden text-input proxy for a mouse or pen, never for touch).
        _owner.OnPointerPressed(touch);
    }

    private static bool IsUnnamedMousePress(PointerRoutedEventArgs e, PointerPoint point, InputAction action)
    {
        var props = point.Properties;
        return PointerMapping.IsUnnamedMouseButtonEvent(action, PointerMapping.ToDeviceType(e.Pointer.PointerDeviceType),
            props.PointerUpdateKind, props.IsLeftButtonPressed, props.IsRightButtonPressed, props.IsMiddleButtonPressed);
    }

    private void OnPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        // WinUI/Uno raises PointerMoved on every hover, even with no button pressed (desktop and WASM
        // heads). Plain hover goes to Core as InputAction.Hover, which only updates the cursor and the
        // hover feedback of popups and editors; it never pans. A move in contact is a drag — and, for
        // a mouse, only the LEFT button drags/scrolls (a right/middle drag must not pan). Touch/pen
        // contact reports IsInContact without a named mouse button, so the right/middle guard leaves
        // mobile scrolling unaffected.
        var point = e.GetCurrentPoint(PointerOrigin);
        if (!point.IsInContact)
        {
            DispatchPointer(e, point, InputAction.Hover);
            return;
        }
        var props = point.Properties;
        if (props.IsRightButtonPressed || props.IsMiddleButtonPressed) return;
        if (TryDispatchMultiPointer(e, point, InputAction.Moved)) return;
        if (_pressedPointerId == e.Pointer.PointerId)
        {
            _pressedPointerLastMs = ToMillis(point.Timestamp);
            _longPress?.Move(e.Pointer.PointerId, (float)point.Position.X, (float)point.Position.Y);
        }
        DispatchPointer(e, point, InputAction.Moved);
    }

    private void OnPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(PointerOrigin);
        if (TryDispatchMultiPointer(e, point, InputAction.Released))
        {
            _owner.View.ReleasePointerCapture(e.Pointer); // its PointerCaptureLost names a pointer that is up: dropped
            return;
        }

        // The release of an ignored press (see OnPointerPressed) is ignored too. A pointer whose press is in progress
        // always gets its release, so a gesture never stays half-started.
        if (_pressedPointerId != e.Pointer.PointerId && IsUnnamedMousePress(e, point, InputAction.Released)) return;

        if (_pressedPointerId != e.Pointer.PointerId)
        {
            // Another finger lifting: Core ignores it by id. Not the end of the press in progress.
            DispatchPointer(e, point, InputAction.Released);
            _owner.View.ReleasePointerCapture(e.Pointer);
            return;
        }
        _pressedPointerId = null;

        // Carry the click count from the preceding Pressed so a double-click commits on the up.
        int clickCount = _pendingClickCount;
        _pendingClickCount = 1;

        // The release that ends a long press is not a tap: Core is told the press was canceled, which ends it without
        // acting on it. A row drag the long press started is dropped by the release as usual.
        bool endsLongPress = _longPress?.ConsumeRelease() ?? false;
        if (endsLongPress && !_owner.IsDragging)
            DispatchPointer(e, point, InputAction.Cancelled);
        else
            DispatchPointer(e, point, InputAction.Released, clickCount);
        // Releasing the capture raises PointerCaptureLost, which reaches Core as a Cancelled with no press in
        // progress: Core ignores it.
        _owner.View.ReleasePointerCapture(e.Pointer);
    }

    private void OnPointerCanceled(object sender, PointerRoutedEventArgs e)
    {
        if (TryDispatchMultiPointer(e, e.GetCurrentPoint(PointerOrigin), InputAction.Cancelled)) return;
        if (_pressedPointerId == e.Pointer.PointerId)
        {
            _pressedPointerId = null;
            _longPress?.Reset();
        }
        DispatchPointer(e, e.GetCurrentPoint(PointerOrigin), InputAction.Cancelled);
    }

    private void OnPointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        // Losing capture mid-drag is equivalent to a cancel — preserve scroll momentum (Core's
        // HandlePointerCancelled starts a fling if we were panning).
        if (TryDispatchMultiPointer(e, e.GetCurrentPoint(PointerOrigin), InputAction.Cancelled)) return;
        if (_pressedPointerId == e.Pointer.PointerId)
        {
            _pressedPointerId = null;
            _longPress?.Reset();
        }
        DispatchPointer(e, e.GetCurrentPoint(PointerOrigin), InputAction.Cancelled);
    }

    private void OnPointerExited(object sender, PointerRoutedEventArgs e)
    {
        // Core resets the cursor to the default unless a column resize drag is in progress; it does not
        // cancel an active drag (capture keeps drags alive past the bounds, and PointerCaptureLost
        // handles real loss).
        DispatchPointer(e, e.GetCurrentPoint(PointerOrigin), InputAction.Exited);
    }

    // ── Cursor ──
    // InputSystemCursor instances are cached: the engine reports a cursor only on a change, but a cursor object per
    // change would still be churn. Created lazily on the UI thread, where cursors are set. UIElement.ProtectedCursor is
    // protected, so the owner applies the cursor to itself.
    private InputCursor? _resizeCursor, _resizeVerticalCursor, _handCursor, _arrowCursor;

    /// <summary>The platform cursor for <paramref name="cursor"/>, cached.</summary>
    private InputCursor ToInputCursor(KumikoCursor cursor) => cursor switch
    {
        KumikoCursor.ResizeHorizontal => _resizeCursor ??= InputSystemCursor.Create(InputSystemCursorShape.SizeWestEast),
        KumikoCursor.ResizeVertical => _resizeVerticalCursor ??= InputSystemCursor.Create(InputSystemCursorShape.SizeNorthSouth),
        KumikoCursor.Hand => _handCursor ??= InputSystemCursor.Create(InputSystemCursorShape.Hand),
        _ => _arrowCursor ??= InputSystemCursor.Create(InputSystemCursorShape.Arrow),
    };

    private void OnPointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        // Core handles the wheel only when the grid moved: at the end of its content (or while disabled) the event
        // stays unhandled and bubbles on, so a page around the grid scrolls (UNO-14).
        var point = e.GetCurrentPoint(PointerOrigin);
        DispatchPointer(e, point, InputAction.Scroll);
    }

    /// <summary>
    /// Builds a <see cref="KumikoPointerEventArgs"/> from a WinUI pointer point and forwards it to
    /// the Core input controller. Mirrors MAUI's <c>OnCanvasTouch</c>, differing only in the source
    /// type and the (already-logical) coordinate space.
    /// </summary>
    private void DispatchPointer(PointerRoutedEventArgs e, PointerPoint point, InputAction action, int clickCount = 1)
    {
        var evt = ToCorePointer(e, point, action, clickCount);
        _engine.HandlePointer(evt);
        e.Handled = evt.Handled;
        KeepBrowserZoom(evt);
    }

    /// <summary>The Core event of a WinUI pointer point.</summary>
    private static KumikoPointerEventArgs ToCorePointer(PointerRoutedEventArgs e, PointerPoint point, InputAction action, int clickCount)
    {
        var props = point.Properties;

        // Wheel: 120ths of a notch on Windows/X11, pixels on macOS and in the browser, one axis per event, the
        // horizontal sign normalized per head (PointerMapping). Shift+wheel is turned horizontal by Core.
        var (scrollX, scrollY, scrollUnit) = action == InputAction.Scroll
            ? PointerMapping.ToScrollDelta(props.MouseWheelDelta, props.IsHorizontalMouseWheel,
                PointerMapping.WheelDeltaIsPixels, PointerMapping.HorizontalWheelPositiveIsLeft)
            : (0f, 0f, KumikoScrollUnit.Notches);

        return new KumikoPointerEventArgs
        {
            X = (float)point.Position.X,
            Y = (float)point.Position.Y,
            Action = action,
            // On a release no button is pressed any more: the update kind names the one that went up (UNO-19).
            Button = PointerMapping.ToPointerButton(action, props.PointerUpdateKind,
                props.IsRightButtonPressed, props.IsMiddleButtonPressed),
            PointerId = e.Pointer.PointerId,
            DeviceType = PointerMapping.ToDeviceType(e.Pointer.PointerDeviceType),
            ScrollDeltaX = scrollX,
            ScrollDeltaY = scrollY,
            ScrollUnit = scrollUnit,
            Modifiers = InputMapping.ToInputModifiers(e.KeyModifiers),
            TimestampMs = ToMillis(point.Timestamp), // WinUI timestamp is microseconds
            ClickCount = clickCount,
        };
    }

    /// <summary>
    /// The fallback for touch long-press: WinUI's <c>Holding</c> event (on <see cref="HoldingState.Started"/> only).
    /// It fires the long press only when the timer has not, so a hold never long-presses twice; mouse and pen use
    /// their own paths (right-click reads from <see cref="PointerButton.Secondary"/>).
    /// </summary>
    private void OnHolding(object sender, HoldingRoutedEventArgs e)
    {
        if (e.PointerDeviceType != PointerDeviceType.Touch) return;
        if (e.HoldingState != HoldingState.Started) return;
        if (_multiPointer is { Count: > 0 })
        {
            var held = e.GetPosition(PointerOrigin);
            e.Handled = _multiPointer.NotifyHolding((float)held.X, (float)held.Y);
            return;
        }
        if (_pressedPointerId is not { } pointerId) return; // the press already ended (or was disabled)

        var pos = e.GetPosition(PointerOrigin);
        e.Handled = LongPress.NotifyHolding(pointerId, (float)pos.X, (float)pos.Y);
    }

    /// <summary>
    /// A long press fired (timer or <c>Holding</c>): Touch long-press → <see cref="InputAction.LongPress"/> (starts a row
    /// drag with <c>AllowRowDragDrop</c> or on a drag handle; the LongPress edit trigger).
    /// </summary>
    private void OnLongPressFired(long pointerId, float x, float y)
    {
        if (_pressedPointerId != pointerId) return; // the press already ended
        var evt = new KumikoPointerEventArgs
        {
            X = x,
            Y = y,
            Action = InputAction.LongPress,
            Button = PointerButton.Primary,
            PointerId = pointerId,
            DeviceType = _pressedDeviceType,
            TimestampMs = ToMillis(GetCurrentTimestampMicros()),
            ClickCount = 1,
        };
        _engine.HandlePointer(evt);
    }

    // ── Helpers ──────────────────────────────────────────────────

    /// <summary>
    /// The element pointer positions are measured against: the drawing surface, whose top-left corner is the
    /// renderer's origin.
    /// </summary>
    private UIElement PointerOrigin => _surface.Element;

    /// <summary>WinUI pointer timestamps are in microseconds; Core wants milliseconds.</summary>
    private static long ToMillis(ulong timestampMicroseconds) => PointerGestures.ToMillis(timestampMicroseconds);

    /// <summary>
    /// Current high-resolution timestamp in microseconds, matching <see cref="PointerPoint.Timestamp"/>'s
    /// unit, for the <c>Holding</c> gesture event which does not expose a pointer timestamp.
    /// </summary>
    private static ulong GetCurrentTimestampMicros() =>
        (ulong)(Stopwatch.GetTimestamp() * 1_000_000L / Stopwatch.Frequency);
}
