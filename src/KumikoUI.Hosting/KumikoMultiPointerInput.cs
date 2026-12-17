using KumikoUI.Core.Input;

namespace KumikoUI.Hosting;

/// <summary>
/// Pointer translation for an engine that takes part in multi-pointer gestures
/// (<see cref="KumikoUI.Core.Kernel.IKumikoControlEngine.AcceptsMultiplePointers"/>, #448), compiled once into every host:
/// every pointer reaches the engine as a complete sequence (a press, its moves, and one release or cancel) with one
/// stable <see cref="KumikoPointerEventArgs.PointerId"/>. The host keeps its own single-pointer path for an engine that
/// does not opt in.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Click counts and the long press belong to a pointer pressed alone. A second pointer ends both: the press is
/// now part of a gesture.</item>
/// <item>A move, release or cancel of a pointer that is not down is dropped. WinUI and Uno raise
/// <c>PointerCaptureLost</c> after every release, which would otherwise cancel the fling the release started.</item>
/// <item>A cancel ends the gesture for every pointer, each with its own cancel. Android cancels a whole gesture and
/// names one pointer of it.</item>
/// <item>A press reports true whether or not the engine handled it: a recognizer does not know yet whether a press
/// starts a gesture, and iOS and Android stop reporting a touch whose press nobody claimed.</item>
/// </list>
/// </remarks>
internal sealed class KumikoMultiPointerInput
{
    /// <summary>How many pointers are followed; further ones are ignored until one of them goes up.</summary>
    internal const int MaxPointers = 10;

    /// <summary>
    /// How long a pointer may be silent before a new press treats it as lost (its release never arrived) and cancels it.
    /// Long, because a finger resting during a pinch can be silent too.
    /// </summary>
    internal const long LostPointerMs = 5000;

    private struct Pointer
    {
        public long Id;
        public float X, Y;
        public long LastMs;
        public KumikoPointerDeviceType DeviceType;
    }

    private readonly Pointer[] _pointers = new Pointer[MaxPointers];
    private readonly Action<KumikoPointerEventArgs> _send;
    private readonly Func<bool> _isDragging;
    private readonly KumikoLongPressTracker _longPress;
    private KumikoTapTracker _taps;
    private int _clickCount = 1;
    private int _count;

    /// <summary>Creates the translator.</summary>
    /// <param name="timer">The long-press timer.</param>
    /// <param name="send">Receives every event for the engine.</param>
    /// <param name="isDragging">
    /// Whether the control drags something, so the release after a long press drops it instead of canceling the press.
    /// </param>
    internal KumikoMultiPointerInput(ILongPressTimer timer, Action<KumikoPointerEventArgs> send, Func<bool> isDragging)
    {
        _send = send;
        _isDragging = isDragging;
        _longPress = new KumikoLongPressTracker(timer, OnLongPress);
    }

    /// <summary>The number of pointers down.</summary>
    internal int Count => _count;

    /// <summary>Whether <paramref name="pointerId"/> is down.</summary>
    /// <param name="pointerId">The pointer's id.</param>
    /// <returns>Whether its press arrived and it has not ended.</returns>
    internal bool IsDown(long pointerId) => IndexOf(pointerId) >= 0;

    /// <summary>
    /// Whether a press of <paramref name="pointerId"/> now would be the only pointer down, so the host applies what a
    /// press means for the control as a whole (keyboard focus). Pointers that count as lost are canceled first.
    /// </summary>
    /// <param name="pointerId">The pointer about to press.</param>
    /// <param name="deviceType">Its device.</param>
    /// <param name="nowMs">The press time, in milliseconds.</param>
    /// <returns>Whether no other pointer is down.</returns>
    internal bool IsFirstPress(long pointerId, KumikoPointerDeviceType deviceType, long nowMs)
    {
        CancelLostPointers(pointerId, deviceType, nowMs);
        return _count == 0 || (_count == 1 && _pointers[0].Id == pointerId);
    }

    /// <summary>Translates one platform event and sends what it means to the engine.</summary>
    /// <param name="e">The platform event in control coordinates; its click count is set here.</param>
    /// <param name="canLongPress">Whether holding this press is a long press on this host (a finger, a pen).</param>
    /// <returns>Whether the platform should treat the event as handled.</returns>
    internal bool Dispatch(KumikoPointerEventArgs e, bool canLongPress)
    {
        switch (e.Action)
        {
            case InputAction.Pressed: return Press(e, canLongPress);
            case InputAction.Moved: return Move(e);
            case InputAction.Released: return Release(e);
            case InputAction.Cancelled:
                if (!IsDown(e.PointerId)) return false;
                CancelAll();
                return true;
            default: // hover, exit and wheel have no press to belong to
                _send(e);
                return e.Handled;
        }
    }

    /// <summary>A platform long-press event (WinUI's <c>Holding</c>), the fallback for the timer.</summary>
    /// <param name="x">The position's x.</param>
    /// <param name="y">The position's y.</param>
    /// <returns>Whether it fired the long press.</returns>
    internal bool NotifyHolding(float x, float y) => _count == 1 && _longPress.NotifyHolding(_pointers[0].Id, x, y);

    /// <summary>Cancels every pointer that is down (the control is disabled or torn down, or the platform took over).</summary>
    internal void CancelAll()
    {
        _longPress.Reset();
        _clickCount = 1;
        while (_count > 0)
        {
            var pointer = _pointers[_count - 1];
            _count--;
            _send(new KumikoPointerEventArgs
            {
                X = pointer.X, Y = pointer.Y, Action = InputAction.Cancelled, PointerId = pointer.Id,
                DeviceType = pointer.DeviceType, TimestampMs = pointer.LastMs,
            });
        }
    }

    private bool Press(KumikoPointerEventArgs e, bool canLongPress)
    {
        CancelLostPointers(e.PointerId, e.DeviceType, e.TimestampMs);
        int i = IndexOf(e.PointerId);
        if (i < 0)
        {
            if (_count == MaxPointers) return false;
            i = _count++;
        }
        _pointers[i] = new Pointer { Id = e.PointerId, X = e.X, Y = e.Y, LastMs = e.TimestampMs, DeviceType = e.DeviceType };

        if (_count == 1)
        {
            _clickCount = _taps.RegisterPress(e.TimestampMs, e.X, e.Y);
            if (canLongPress) _longPress.Press(e.PointerId, e.X, e.Y);
            else _longPress.Reset();
        }
        else
        {
            _clickCount = 1;
            _taps = default; // two fingers are not the first half of a double tap
            _longPress.Reset();
        }

        _send(_clickCount == e.ClickCount ? e : With(e, InputAction.Pressed, _clickCount));
        return true;
    }

    private bool Move(KumikoPointerEventArgs e)
    {
        int i = IndexOf(e.PointerId);
        if (i < 0) return false;
        ref var pointer = ref _pointers[i];
        pointer.X = e.X;
        pointer.Y = e.Y;
        pointer.LastMs = e.TimestampMs;
        _longPress.Move(e.PointerId, e.X, e.Y);
        _send(e);
        return e.Handled;
    }

    private bool Release(KumikoPointerEventArgs e)
    {
        int i = IndexOf(e.PointerId);
        if (i < 0) return false;
        bool last = _count == 1;
        for (int j = i; j < _count - 1; j++) _pointers[j] = _pointers[j + 1];
        _count--;

        int clickCount = last ? _clickCount : 1;
        if (last) _clickCount = 1;

        // The release that ends a long press is not a tap: the engine is told the press was canceled, as on the
        // single-pointer path. A drag the long press started is dropped by the release as usual.
        bool endsLongPress = last && _longPress.ConsumeRelease() && !_isDragging();
        var sent = endsLongPress ? With(e, InputAction.Cancelled, 1)
            : clickCount == e.ClickCount ? e
            : With(e, InputAction.Released, clickCount);
        _send(sent);
        return endsLongPress || sent.Handled;
    }

    private void OnLongPress(long pointerId, float x, float y)
    {
        int i = IndexOf(pointerId);
        if (i < 0) return;
        _send(new KumikoPointerEventArgs
        {
            X = x, Y = y, Action = InputAction.LongPress, PointerId = pointerId, DeviceType = _pointers[i].DeviceType,
            TimestampMs = _pointers[i].LastMs + KumikoLongPressTracker.ThresholdMs,
        });
    }

    // A pointer whose release never arrived would make every later press a second one. A mouse or pen presses alone, so
    // its press ends whatever was down; a finger may join fingers that were heard from recently.
    private void CancelLostPointers(long pointerId, KumikoPointerDeviceType deviceType, long nowMs)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_pointers[i].Id == pointerId) continue;
            if (deviceType == KumikoPointerDeviceType.Touch && _pointers[i].DeviceType == KumikoPointerDeviceType.Touch &&
                nowMs - _pointers[i].LastMs <= LostPointerMs)
                continue;
            CancelAll();
            return;
        }
    }

    private int IndexOf(long id)
    {
        for (int i = 0; i < _count; i++)
            if (_pointers[i].Id == id) return i;
        return -1;
    }

    private static KumikoPointerEventArgs With(KumikoPointerEventArgs e, InputAction action, int clickCount) => new()
    {
        X = e.X, Y = e.Y, Action = action, Button = e.Button, Modifiers = e.Modifiers, PointerId = e.PointerId,
        DeviceType = e.DeviceType, TimestampMs = e.TimestampMs, ClickCount = clickCount,
    };
}
